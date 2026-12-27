#!/usr/bin/env bash
# APK checks run inside Docker after every build: guard against packages that would not install or
# would not start as a Home screen. Exits non-zero on the first failure.
# Copyright (c) 2026 Rakesh Kumar <rakkarajput@gmail.com>. All rights reserved.
set -uo pipefail
OUT="${1:-/out}"
BT=$(ls -d "$ANDROID_HOME"/build-tools/* | sort -V | tail -1)
AAPT2="$BT/aapt2"; APKSIGNER="$BT/apksigner"
fail=0; pass=0
check() { if eval "$2" >/dev/null 2>&1; then echo "PASS  $1"; pass=$((pass+1)); else echo "FAIL  $1"; fail=$((fail+1)); fi; }

for apk in "$OUT/TVHome-universal.apk" "$OUT/TVHome-arm32.apk"; do
  name=$(basename "$apk"); echo "== $name"
  badging=$("$AAPT2" dump badging "$apk" 2>/dev/null)
  manifest=$("$AAPT2" dump xmltree --file AndroidManifest.xml "$apk" 2>/dev/null)
  files=$(unzip -Z1 "$apk")
  check "package is com.rakesh.tvlauncher"        'grep -q "package: name='"'"'com.rakesh.tvlauncher'"'"'" <<<"$badging"'
  check "version 1.4 (code 4)"                    'grep -q "versionCode='"'"'4'"'"'.*versionName='"'"'1.4'"'"'" <<<"$badging"'
  check "minSdk 26 (Android 8.0)"                 'grep -q "minSdkVersion:'"'"'26'"'"'" <<<"$badging"'
  check "INTERNET permission (weather, sharing)"  'grep -q "uses-permission: name='"'"'android.permission.INTERNET'"'"'" <<<"$badging"'
  check "HOME category (can be the Home screen)"  'grep -q "android.intent.category.HOME" <<<"$manifest"'
  check "LEANBACK_LAUNCHER (shows on Android TV)" 'grep -q "android.intent.category.LEANBACK_LAUNCHER" <<<"$manifest"'
  check "Customize activity present"              'grep -q "HomeSettingsActivity" <<<"$manifest"'
  check "TV banner and icon"                      'grep -q "res/drawable/banner.png" <<<"$files" && grep -q "res/drawable/icon.png" <<<"$files"'
  check "bundled fonts + OFL licence"             '[ "$(grep -c "^assets/fonts/.*\.ttf$" <<<"$files")" -eq 6 ] && grep -q "assets/fonts/OFL.txt" <<<"$files"'
  check "32-bit native code (armeabi-v7a)"        'grep -q "^lib/armeabi-v7a/" <<<"$files"'
  if [[ $name == *universal* ]]; then
    check "64-bit native code (arm64-v8a)"        'grep -q "^lib/arm64-v8a/" <<<"$files"'
    check "size under 20 MB"                      '[ $(stat -c %s "$apk") -lt 20971520 ]'
  else
    check "no 64-bit code in the 32-bit APK"      '! grep -q "^lib/arm64-v8a/" <<<"$files"'
    check "size under 10 MB"                      '[ $(stat -c %s "$apk") -lt 10485760 ]'
  fi
  check "signed (apksigner verify)"               '"$APKSIGNER" verify "$apk"'
done
echo "== $pass passed, $fail failed"
exit $fail
