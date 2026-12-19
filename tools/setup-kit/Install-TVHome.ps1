# TV Home setup kit - Copyright (c) 2026 Rakesh Kumar <rakkarajput@gmail.com>. All rights reserved.
# Installs TV Home on an Android TV over Wi-Fi and makes it the Home screen. Asks before changing anything.
param([switch]$Restore)
$ErrorActionPreference = "Continue"
$kit = $PSScriptRoot
$pkg = "com.rakesh.tvlauncher"
$homeAct = "$pkg/crc64e8776107ef01c159.MainActivity"
$saved = Join-Path $kit "original-home.txt"

function Find-Adb {
    $local = Join-Path $kit "platform-tools\adb.exe"
    if (Test-Path $local) { return $local }
    $onPath = Get-Command adb.exe -ErrorAction SilentlyContinue
    if ($onPath) { return $onPath.Source }
    Write-Host "Downloading Google's free Android platform-tools (about 7 MB)..."
    $zip = Join-Path $env:TEMP "platform-tools.zip"
    Invoke-WebRequest "https://dl.google.com/android/repository/platform-tools-latest-windows.zip" -OutFile $zip -UseBasicParsing
    Expand-Archive $zip -DestinationPath $kit -Force
    Remove-Item $zip
    return $local
}

$adb = Find-Adb
Write-Host ""
Write-Host "On the TV: Settings > Device Preferences > About > press OK on 'Build' 7 times,"
Write-Host "then Developer options > turn on USB debugging and Network debugging (if shown)."
Write-Host "The TV's IP address is in Settings > Network & Internet > your Wi-Fi."
$ip = Read-Host "TV IP address (for example 192.168.1.37)"
$dev = if ($ip -match ":") { $ip } else { "${ip}:5555" }
& $adb connect $dev | Out-Host
Write-Host "If the TV asks 'Allow USB debugging?', choose Always allow, then press Enter here."
Read-Host | Out-Null
& $adb connect $dev | Out-Null
$state = (& $adb -s $dev get-state 2>&1) -join ""
if ($state -notmatch "device") { Write-Host "Couldn't connect to $dev ($state). Check the IP and that debugging is on, then run again."; exit 1 }

function Current-Home {
    $r = & $adb -s $dev shell cmd package resolve-activity --brief -a android.intent.action.MAIN -c android.intent.category.HOME 2>&1
    return ($r | Select-Object -Last 1).Trim()
}

if ($Restore) {
    $orig = if (Test-Path $saved) { (Get-Content $saved -Raw).Trim() } else { "" }
    foreach ($p in @($orig.Split('/')[0], "com.google.android.tvlauncher", "com.google.android.apps.tv.launcherx", "com.google.android.leanbacklauncher") | Where-Object { $_ } | Select-Object -Unique) {
        & $adb -s $dev shell pm enable $p 2>&1 | Out-Null
    }
    if ($orig) { & $adb -s $dev shell cmd package set-home-activity $orig 2>&1 | Out-Host }
    & $adb -s $dev shell input keyevent KEYCODE_HOME | Out-Null
    Write-Host "Home screen is now: $(Current-Home). TV Home is still installed (uninstall it from Settings > Apps if you like)."
    exit 0
}

$apk = Get-ChildItem $kit -Filter "TVHome*.apk" | Select-Object -First 1
if (-not $apk) { Write-Host "TVHome.apk is missing from this folder."; exit 1 }
Write-Host "Installing $($apk.Name)..."
& $adb -s $dev install -r $apk.FullName | Out-Host

$before = Current-Home
if ($before -like "$pkg/*") { Write-Host "TV Home is already the Home screen." }
else {
    if (-not (Test-Path $saved)) { Set-Content $saved $before }
    & $adb -s $dev shell cmd package set-home-activity $homeAct 2>&1 | Out-Null
    if ((Current-Home) -notlike "$pkg/*") {
        $stock = $before.Split('/')[0]
        $ans = Read-Host "This TV keeps its own Home screen ($stock). Turn it off so TV Home opens when you press Home? Restore-GoogleHome.cmd turns it back on. (y/n)"
        if ($ans -match "^[yY]") { & $adb -s $dev shell pm disable-user --user 0 $stock | Out-Host }
        else { Write-Host "Left unchanged. TV Home is installed; open it from the apps list." }
    }
}
& $adb -s $dev shell am start -n $homeAct | Out-Null
Write-Host "Done. Home screen: $(Current-Home)"
