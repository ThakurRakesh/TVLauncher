# Renders TV Home at several screen sizes by overriding the TV's display size, then restores it.
$a = "C:\TVTools\platform-tools\adb.exe"; $d = "192.168.1.37:5555"; $ErrorActionPreference = "Continue"
$out = "C:\TVTools\Launcher\test\screens"; New-Item -ItemType Directory -Force $out | Out-Null
function A { & $a -s $d @args 2>&1 }
$act = "com.rakesh.tvlauncher/crc64e8776107ef01c159.MainActivity"
$cases = @(
  @("720p",       "1280x720",  "213"),
  @("1080p",      "1920x1080", "320"),
  @("2K-QHD",     "2560x1440", "240"),
  @("4K",         "3840x2160", "640"),
  @("ultrawide",  "2560x1080", "320"),
  @("4x3",        "1024x768",  "160")
)
try {
  foreach ($c in $cases) {
    A shell wm size $c[1] | Out-Null; A shell wm density $c[2] | Out-Null
    Start-Sleep 4
    A shell am force-stop com.rakesh.tvlauncher | Out-Null
    A shell am start -W -n $act | Out-Null
    Start-Sleep 6
    A shell screencap -p /sdcard/s.png | Out-Null
    A pull /sdcard/s.png "$out\$($c[0]).png" | Out-Null
    "$($c[0]) $($c[1]) @$($c[2]): $((A shell wm size) -join ' ')"
  }
}
finally {
  A shell wm size reset | Out-Null; A shell wm density reset | Out-Null
  Start-Sleep 3
  A shell am force-stop com.rakesh.tvlauncher | Out-Null
  A shell am start -n $act | Out-Null
  "restored: $((A shell wm size) -join ' ') / $((A shell wm density) -join ' ')"
  "crashes:"; A logcat -d -b crash | Select-Object -Last 15
}
