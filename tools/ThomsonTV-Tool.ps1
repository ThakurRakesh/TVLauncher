<#
  ThomsonTV-Tool.ps1  —  backup, debloat, set launcher and restore an Android TV over ADB.
  Copyright (c) 2026 Rakesh Kumar <rakkarajput@gmail.com>. All rights reserved.

  Needs: Android platform-tools (adb.exe) on PATH, TV and PC on the same Wi-Fi.
  On the TV: Settings > Device Preferences > About > press "Build" 7 times,
             then Developer options > USB debugging ON (and Network/ADB debugging if listed).

  Usage (PowerShell, run from the folder this file is in):
    .\ThomsonTV-Tool.ps1 -Action connect  -Tv 192.168.1.50
    .\ThomsonTV-Tool.ps1 -Action backup                      # ALWAYS first
    .\ThomsonTV-Tool.ps1 -Action list                        # writes candidates.txt
    .\ThomsonTV-Tool.ps1 -Action pick                        # show ALL apps, tick the ones to remove, confirm, clean
    .\ThomsonTV-Tool.ps1 -Action keep-only                   # writes bloat.txt = everything except Google sign-in, Play Store and core TV parts
    .\ThomsonTV-Tool.ps1 -Action debloat  -List bloat.txt    # remove what you put in bloat.txt
    .\ThomsonTV-Tool.ps1 -Action set-launcher -Launcher com.rakesh.tvlauncher
    .\ThomsonTV-Tool.ps1 -Action stock-launcher              # Google TV home back as default (keeps the cleanup)
    .\ThomsonTV-Tool.ps1 -Action restore                     # undo everything (latest backup)
    .\ThomsonTV-Tool.ps1 -Action restore -RestoreSettings    # also put changed settings back
#>
param(
  [Parameter(Mandatory)][ValidateSet('connect','backup','list','keep-only','pick','debloat','set-launcher','stock-launcher','restore')]
  [string]$Action,
  [string]$Tv,
  [string]$List = 'bloat.txt',
  [string]$Launcher,
  [string]$BackupDir,
  [switch]$RestoreSettings,
  [switch]$WhatIf
)

$ErrorActionPreference = 'Stop'
$Root = Join-Path $PSScriptRoot 'tv-backups'

# Packages that must never be removed: removing these can leave the TV without picture, input or settings.
$Protected = @(
  '^android$','^com\.android\.(systemui|settings|providers\..*|packageinstaller|permissioncontroller|shell|inputdevices|externalstorage|bluetooth|phone|server\..*|networkstack.*|wifi.*|tv\.settings|tv\.provider)$',
  '^com\.google\.android\.(gms|gsf|tvlauncher|tv\.remote\.service|katniss|tungsten\.setupwraith)$',
  'tvinput','tvsettings','inputmethod','keyboard','\.tuner','\.hdmi','\.cec','remote','bluetooth',
  '^com\.(mediatek|mstar|realtek|amlogic|droidlogic)\.(tv|tvinput|tvcenter|systemui|settings).*',
  # Realtek (Thomson/SPPL) core: picture menu, power, remote keys, HDMI/tuner, display, setup, keyboard
  '^com\.realtek\.(dtv|hw\.configprovider|keyintercept|menu|power|display\.monitor|media\.notification|rtkvirtualkeyboard|setupwizard.*)$',
  '^com\.google\.android\.(tv\.frameworkpackagestubs|sss\.authbridge|overlay\.modules\..*)$'
)

function Adb {
  $eap = $ErrorActionPreference; $ErrorActionPreference = 'Continue'   # adb writes progress to stderr; don't treat it as an error
  $out = & adb.exe @args 2>&1 | ForEach-Object { "$_" }
  $ErrorActionPreference = $eap
  if ($LASTEXITCODE -ne 0) { throw "adb $($args -join ' ') failed: $out" }
  return $out
}
function Sh([string]$cmd) { (Adb shell $cmd) -join "`n" }
function Test-Protected([string]$p) { foreach ($r in $Protected) { if ($p -match $r) { return $true } }; $false }
function Get-Packages([string]$flags) { (Sh "pm list packages $flags") -split "`n" | ForEach-Object { ($_ -replace '^package:','').Trim() } | Where-Object { $_ } }
function Get-HomePackage { $r = Sh 'cmd package resolve-activity --brief -a android.intent.action.MAIN -c android.intent.category.HOME'; (($r -split "`n")[-1] -split '/')[0].Trim() }
function Get-LatestBackup {
  if ($BackupDir) { return (Resolve-Path $BackupDir).Path }
  $d = Get-ChildItem $Root -Directory -ErrorAction SilentlyContinue | Sort-Object Name | Select-Object -Last 1
  if (-not $d) { throw 'No backup found. Run -Action backup first.' }
  $d.FullName
}
function Save-Apk([string]$pkg, [string]$dest) {
  New-Item -ItemType Directory -Force -Path $dest | Out-Null
  foreach ($line in (Sh "pm path $pkg") -split "`n") {
    $remote = ($line -replace '^package:','').Trim()
    if ($remote) { Adb pull $remote (Join-Path $dest (Split-Path $remote -Leaf)) | Out-Null }
  }
}
function Assert-Device {
  $devs = (Adb devices) | Select-Object -Skip 1 | Where-Object { $_ -match '\tdevice$' }
  if (-not $devs) { throw 'No TV connected. Run -Action connect -Tv <TV-IP> and press Allow on the TV.' }
}

# Always kept (Locked): only the Google parts needed for sign-in and the Play Store, Google's Android system
# modules (updated through Play, the OS breaks without them), Android's own OS parts (android.*, com.android.*),
# the current launcher, and the protected core TV parts. Every other app is "Suggested" for removal.
$GoogleCore = '^com\.google\.android\.(gms(\..*)?|gsf(\..*)?|webview|tungsten\.setupwraith|setupwizard|partnersetup|onetimeinitializer|configupdater|backuptransport|syncadapters\..*|packageinstaller|permissioncontroller|modulemetadata|ext\..*|networkstack.*|captiveportallogin|resolv|tzdata.*|media.*|ipsec|wifi.*|tethering.*|adservices.*|sdkext|conscrypt|art|os\.statsd|neuralnetworks|documentsui|tv\.remote\.service|katniss|tvlauncher|apps\.tv\.launcherx)$'
function Test-Keep([string]$p, [string]$homePkg) {
  $p -match $GoogleCore -or $p -eq 'com.android.vending' -or $p -match '^(android|com\.android)(\.|$)' -or $p -eq $homePkg -or (Test-Protected $p)
}
function Remove-Packages([string[]]$pkgs) {
  $dir = Get-LatestBackup
  if (-not (Test-Path (Join-Path $dir 'packages-all.txt'))) { throw 'Backup incomplete. Run -Action backup again.' }
  $removedLog = Join-Path $dir 'removed.txt'
  $homePkg = Get-HomePackage
  $installed = Get-Packages ''
  $i = 0
  foreach ($p in $pkgs) {
    $i++; Write-Progress -Activity 'Cleaning apps' -Status "$i of $($pkgs.Count): $p" -PercentComplete (100 * $i / [Math]::Max(1, $pkgs.Count))
    if ($installed -notcontains $p) { Write-Host "skip (not installed): $p"; continue }
    if (Test-Keep $p $homePkg) { Write-Warning "refused (locked): $p"; continue }
    if ($WhatIf) { Write-Host "would remove: $p"; continue }
    Save-Apk $p (Join-Path $dir "apk\$p")           # second safety net if install-existing fails later
    $r = try { Sh "pm uninstall -k --user 0 $p" } catch { "$_" }
    if ($r -match 'Success') { Add-Content $removedLog $p; Write-Host "removed: $p" } else { Write-Warning "failed: $p -> $r" }
  }
  Write-Progress -Activity 'Cleaning apps' -Completed
  Write-Host 'Done. Nothing is deleted from the system partition; -Action restore brings it all back.'
}

switch ($Action) {

  'connect' {
    if (-not $Tv) { throw 'Give the TV IP: -Tv 192.168.1.50 (TV Settings > Network > About)' }
    $target = if ($Tv -match ':') { $Tv } else { "$($Tv):5555" }
    Adb connect $target | Write-Host
    Write-Host 'If the TV shows "Allow USB debugging?", tick Always allow and press OK.'
  }

  'backup' {
    Assert-Device
    $dir = Join-Path $Root (Get-Date -Format 'yyyyMMdd-HHmmss')
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
    Sh 'getprop' | Set-Content (Join-Path $dir 'device-props.txt')
    Get-Packages ''        | Set-Content (Join-Path $dir 'packages-all.txt')
    Get-Packages '-s'      | Set-Content (Join-Path $dir 'packages-system.txt')
    Get-Packages '-d'      | Set-Content (Join-Path $dir 'packages-disabled.txt')
    Sh 'pm list packages -f' | Set-Content (Join-Path $dir 'packages-paths.txt')
    foreach ($ns in 'global','secure','system') { Sh "settings list $ns" | Set-Content (Join-Path $dir "settings-$ns.txt") }
    $homePkg = Get-HomePackage
    Set-Content (Join-Path $dir 'home-launcher.txt') $homePkg
    Save-Apk $homePkg (Join-Path $dir "apk\$homePkg")
    New-Item -ItemType File -Force -Path (Join-Path $dir 'removed.txt') | Out-Null
    # integrity manifest so a damaged backup is noticed before restore
    Get-ChildItem $dir -Recurse -File | Where-Object Name -ne 'manifest.sha256' |
      ForEach-Object { "{0}  {1}" -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash, $_.FullName.Substring($dir.Length + 1) } |
      Set-Content (Join-Path $dir 'manifest.sha256')
    Write-Host "Backup saved: $dir  (launcher: $homePkg)"
  }

  'list' {
    Assert-Device
    $homePkg = Get-HomePackage
    $rows = Get-Packages '' | Sort-Object | ForEach-Object {
      $tag = if ($_ -eq $homePkg) { 'KEEP (current launcher)' } elseif (Test-Protected $_) { 'KEEP (system)' } else { 'review' }
      "{0,-26} {1}" -f $tag, $_ }
    $rows | Set-Content (Join-Path $PSScriptRoot 'candidates.txt')
    Write-Host "Wrote candidates.txt. Copy the package names you want gone into $List, one per line."
  }

  'keep-only' {
    Assert-Device
    $homePkg = Get-HomePackage
    $all = Get-Packages '' | Sort-Object
    $remove = $all | Where-Object { -not (Test-Keep $_ $homePkg) }
    $header = @('# keep-only plan: these will be REMOVED (for user 0 only, restorable).',
                '# Delete a line or put # in front of it to keep that app. Then run -Action debloat.')
    ($header + $remove) | Set-Content (Join-Path $PSScriptRoot $List)
    ($all | Where-Object { Test-Keep $_ $homePkg }) | Set-Content (Join-Path $PSScriptRoot 'kept.txt')
    Write-Host "$($remove.Count) apps to remove are in $List; $(($all.Count) - $remove.Count) kept apps are in kept.txt. Review both before debloat."
  }

  'debloat' {
    Assert-Device
    $pkgs = @(Get-Content (Join-Path $PSScriptRoot $List) | ForEach-Object { $_.Trim() } | Where-Object { $_ -and -not $_.StartsWith('#') })
    Remove-Packages $pkgs
  }

  'pick' {
    Assert-Device
    $dir = Get-LatestBackup                            # no backup = no cleaning
    $homePkg = Get-HomePackage
    $system = Get-Packages '-s'
    $rows = Get-Packages '' | Sort-Object | ForEach-Object {
      $locked = Test-Keep $_ $homePkg
      [pscustomobject]@{
        Status  = if ($locked) { 'Locked (needed)' } else { 'Suggested' }
        Kind    = if ($system -contains $_) { 'Preinstalled' } else { 'Installed by you' }
        Package = $_
      }
    }
    # Step 1: show every app on the TV.
    $rows | Format-Table -AutoSize | Out-Host
    Write-Host "$($rows.Count) apps on the TV: $(@($rows | Where-Object Status -eq 'Suggested').Count) suggested, $(@($rows | Where-Object Status -ne 'Suggested').Count) locked."
    # Step 2: let the user pick. Grid window on Windows PowerShell; numbered list everywhere else.
    $picked = @()
    if (Get-Command Out-GridView -ErrorAction SilentlyContinue) {
      $picked = @($rows | Out-GridView -Title 'Select apps to remove (Ctrl+click for many, then OK). Locked apps are ignored.' -PassThru)
    } else {
      $n = 0; $num = @{}
      foreach ($r in $rows) { $n++; $num[$n] = $r; Write-Host ("{0,4}  {1,-16} {2}" -f $n, $r.Status, $r.Package) }
      $ans = Read-Host 'Numbers to remove (e.g. 3,7,10-14), S = all suggested, Enter = cancel'
      if ($ans -match '^\s*[sS]\s*$') { $picked = @($rows | Where-Object Status -eq 'Suggested') }
      elseif ($ans) {
        foreach ($part in $ans -split ',') {
          if ($part -match '^\s*(\d+)\s*-\s*(\d+)\s*$') { $Matches[1]..$Matches[2] | ForEach-Object { if ($num[[int]$_]) { $picked += $num[[int]$_] } } }
          elseif ($part -match '^\s*(\d+)\s*$' -and $num[[int]$Matches[1]]) { $picked += $num[[int]$Matches[1]] }
        }
      }
    }
    $lockedPicked = @($picked | Where-Object Status -ne 'Suggested')
    if ($lockedPicked) { Write-Warning "Ignored $($lockedPicked.Count) locked app(s): $($lockedPicked.Package -join ', ')" }
    $pkgs = @($picked | Where-Object Status -eq 'Suggested' | Select-Object -ExpandProperty Package -Unique)
    if (-not $pkgs) { Write-Host 'Nothing selected. No changes made.'; break }
    # Step 3: confirm, then clean.
    $pkgs | ForEach-Object { Write-Host "  will remove: $_" }
    (@('# picked ' + (Get-Date -Format s)) + $pkgs) | Set-Content (Join-Path $dir 'picked.txt')
    if ((Read-Host "Remove these $($pkgs.Count) apps? Type YES to continue") -ne 'YES') { Write-Host 'Cancelled. No changes made.'; break }
    Remove-Packages $pkgs
  }

  'set-launcher' {
    Assert-Device
    if (-not $Launcher) { throw 'Give your launcher package: -Launcher com.rakesh.tvlauncher' }
    if ((Get-Packages '') -notcontains $Launcher) { throw "$Launcher is not installed. Install its APK first: adb install yourlauncher.apk" }
    $dir = Get-LatestBackup
    $stock = (Get-Content (Join-Path $dir 'home-launcher.txt')).Trim()
    if ($stock -and $stock -ne $Launcher) {
      Sh "pm disable-user --user 0 $stock" | Write-Host
      Add-Content (Join-Path $dir 'disabled.txt') $stock
    }
    Sh 'input keyevent KEYCODE_HOME' | Out-Null
    Write-Host "Home is now $Launcher. Stock launcher $stock is disabled (not removed)."
  }

  'stock-launcher' {
    Assert-Device
    $dir = Get-LatestBackup
    $stock = (Get-Content (Join-Path $dir 'home-launcher.txt')).Trim()
    Sh "pm enable --user 0 $stock" | Write-Host
    $dis = Join-Path $dir 'disabled.txt'
    if (Test-Path $dis) { (Get-Content $dis) | Where-Object { $_ -and $_ -ne $stock } | Set-Content $dis }
    Sh 'input keyevent KEYCODE_HOME' | Out-Null
    Write-Host "$stock is enabled again. Press Home on the remote and pick it if the TV asks. Removed apps stay removed."
  }

  'restore' {
    Assert-Device
    $dir = Get-LatestBackup
    $man = Join-Path $dir 'manifest.sha256'
    if (Test-Path $man) {
      $bad = Get-Content $man | Where-Object { $_ } | ForEach-Object {
        $h, $f = $_ -split '  ', 2; $fp = Join-Path $dir $f
        if ((Test-Path $fp) -and (Get-FileHash $fp -Algorithm SHA256).Hash -ne $h -and $f -notin 'removed.txt','disabled.txt') { $f } }
      if ($bad) { Write-Warning "Backup files changed since backup: $($bad -join ', ')" }
    }
    foreach ($p in Get-Content (Join-Path $dir 'removed.txt') -ErrorAction SilentlyContinue | Where-Object { $_ }) {
      $r = try { Sh "cmd package install-existing --user 0 $p" } catch { "$_" }
      if ($r -notmatch 'installed') {
        $apks = Get-ChildItem (Join-Path $dir "apk\$p") -Filter *.apk -ErrorAction SilentlyContinue
        if ($apks) { Adb install-multiple -r @($apks.FullName) | Write-Host } else { Write-Warning "could not restore $p" ; continue }
      }
      Write-Host "restored: $p"
    }
    foreach ($p in Get-Content (Join-Path $dir 'disabled.txt') -ErrorAction SilentlyContinue | Where-Object { $_ }) {
      Sh "pm enable --user 0 $p" | Write-Host
    }
    $stock = (Get-Content (Join-Path $dir 'home-launcher.txt')).Trim()
    if ($stock) { Sh "pm enable --user 0 $stock" | Out-Null }
    if ($RestoreSettings) {
      foreach ($ns in 'global','secure','system') {
        $now = @{}; foreach ($l in (Sh "settings list $ns") -split "`n") { if ($l -match '^([^=]+)=(.*)$') { $now[$Matches[1]] = $Matches[2] } }
        foreach ($l in Get-Content (Join-Path $dir "settings-$ns.txt")) {
          if ($l -match '^([^=]+)=(.*)$' -and $now[$Matches[1]] -ne $Matches[2]) {
            $k = $Matches[1]; $v = $Matches[2]
            try { Sh "settings put $ns $k '$($v -replace "'", "'\''")'" | Out-Null; Write-Host "setting $ns/$k restored" } catch { Write-Warning "skip $ns/$k" }
          }
        }
      }
    }
    Sh 'input keyevent KEYCODE_HOME' | Out-Null
    Write-Host "Restore finished from $dir. If anything still looks wrong, reboot the TV: adb reboot"
  }
}
