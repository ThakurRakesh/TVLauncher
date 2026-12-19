# TV Home full test (run with the Reset dialog already confirmed, or from Home).
# Opens Customize through an intent (no screen taps); every key step is checked by a screenshot.
$a = "C:\TVTools\platform-tools\adb.exe"; $d = "192.168.1.37:5555"; $ErrorActionPreference = "Continue"
$out = "C:\TVTools\Launcher\test\final"; New-Item -ItemType Directory -Force $out | Out-Null
$pkg = "com.rakesh.tvlauncher"; $act = "$pkg/crc64e8776107ef01c159.MainActivity"
function A { & $a -s $d @args 2>&1 }
function Key($k, $n = 1) { for ($i = 0; $i -lt $n; $i++) { A shell input keyevent $k | Out-Null; Start-Sleep -Milliseconds 350 } }
function Shot($name) { A shell screencap -p /sdcard/t.png | Out-Null; A pull /sdcard/t.png "$out\$name.png" | Out-Null; "shot $name" }
function Top { $t = (A shell "dumpsys activity activities | grep -m1 mResumedActivity") -join ""; (($t -split 'u0 ')[1] -split ' ')[0] }
function Customize { A shell am start -n $act --ez open_customize true | Out-Null; Start-Sleep 4; "customize: $(Top)" }
function Gfx($label) { "$label :: " + ((A shell dumpsys gfxinfo $pkg | Select-String "Total frames|Janky|50th percentile|90th percentile") -join " ; " -replace '\s+',' ') }
# Customize rows (Down presses from Back): 1 layout, 2 theme, 3 wallpaper, 4 animations, 5 resolution bar,
# 6 quality, 7 clock, 8 dial, 9 hands, 10 time, 11 seconds, 12 seconds effect, 13 date, ... 25 reset
A logcat -c | Out-Null
Key 4; Start-Sleep 5; "home: $(Top)"; Shot "01-home"
A shell dumpsys gfxinfo $pkg reset | Out-Null; Start-Sleep 6; Gfx "idle 6 s"
A shell dumpsys gfxinfo $pkg reset | Out-Null
Key 20 1; Key 22 6; Shot "02-carousel-right"; Key 21 6; Key 20 1; Key 22 4; Key 20 1; Key 22 3; Start-Sleep 1
Gfx "navigation"
Key 19 6
Customize; Shot "03-customize-defaults"
Key 20 5; Start-Sleep 1; Shot "04-resolution-bar"
Key 22 2; Start-Sleep 1; Shot "05-res-4k"; Key 21 2; Start-Sleep 1
Key 20 2; Key 23 2; Start-Sleep 2; Shot "07-clock-analog-digital"
Key 4; Start-Sleep 5; "home: $(Top)"; Shot "08-home-analog"
Customize; Key 20 7; Key 23 1; Start-Sleep 1; Shot "08b-clock-digital"; Key 4; Start-Sleep 5; Shot "09-home-digital"
foreach ($p in "com.google.android.youtube.tv", "com.companyname.zqvideoplayer") {
  A shell monkey -p $p -c android.intent.category.LEANBACK_LAUNCHER 1 | Out-Null
  Start-Sleep 12; "$p -> $(Top)"
  Key 3; Start-Sleep 4; "HOME -> $(Top)"
}
Shot "10-home-return"
"--- memory ---"; A shell dumpsys meminfo $pkg | Select-String "TOTAL PSS" | Select-Object -First 1
"--- crashes ---"; A logcat -d -b crash | Select-Object -Last 15
A logcat -d -s TvHome:W | Select-Object -Last 8
