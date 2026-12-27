# TV Home: setup guide

How to install TV Home on an Android TV, make it the Home screen, share it, build it from source, and
undo everything. Works on Android TV 8.0 or newer (32-bit and 64-bit).

```mermaid
flowchart LR
  A[Turn on debugging on the TV] --> B{Have a Windows PC?}
  B -- Yes --> C[Setup kit: Install-TVHome.cmd]
  B -- No --> D[Copy APK by USB or Downloader app]
  C --> E[TV Home is the Home screen]
  D --> F[Open TV Home, follow the welcome prompt] --> E
```

## 1. Pick the right file

All files are in [`downloads/`](downloads/).

| File | Use it when |
|---|---|
| `TVHome-universal.apk` (16 MB) | You don't know the TV's chip, or you're sharing it. Works everywhere. |
| `TVHome-arm32.apk` (8 MB) | The TV is 32-bit (`adb shell getprop ro.product.cpu.abi` says `armeabi-v7a`). |
| `TVHome-Setup-Kit.zip` | You have a Windows PC on the same Wi-Fi. Easiest way. |

## 2. Turn on debugging on the TV (needed for the PC methods)

1. **Settings › Device Preferences › About**, then press OK on **Build** 7 times until it says you're a developer.
2. **Settings › Device Preferences › Developer options**: turn on **USB debugging**, and **Network debugging** if the TV lists it.
3. Note the TV's IP address: **Settings › Network & Internet › (your Wi-Fi)**.

## 3a. Install with the setup kit (Windows, recommended)

1. Unzip `TVHome-Setup-Kit.zip` anywhere.
2. Double-click **`Install-TVHome.cmd`**.
3. Type the TV's IP address (for example `192.168.1.37`).
4. On the TV, choose **Always allow** when it asks *Allow USB debugging?*, then press Enter on the PC.

The kit then:

- downloads Google's free platform-tools (adb) into the kit folder if adb isn't already installed;
- installs TV Home;
- tries to make it the Home screen with `cmd package set-home-activity`;
- if the TV keeps its own Home app, **asks** before turning that app off, and saves its name in `original-home.txt`.

To go back: double-click **`Restore-GoogleHome.cmd`**. It turns the original Home app back on and makes it the default.
TV Home stays installed, and you can uninstall it from **Settings › Apps**.

## 3b. Install without a PC

1. Copy the APK to the TV with a USB stick and a file manager, or download it with the **Downloader** app.
2. Open the file and press **Install**. Allow **Install unknown apps** for that app if the TV asks.
3. Open **TV Home**. On first launch it offers **Make it my Home screen**:
   - if the TV has a Home-app setting, it opens it, and you pick TV Home;
   - if it doesn't (many Android TVs), use the setup kit from a PC once, or leave TV Home as an app you open from the apps list.

## 3c. Share from a TV that already has TV Home

1. On that TV: **Customize › Share TV Home**. It shows an address such as `http://192.168.1.37:8765`.
2. On the other TV (same Wi-Fi): open the address in the **Downloader** app or a browser and download `TVHome.apk`.
3. Install it and open TV Home, as in 3b.

Sharing works only while that window is open, and only on your home network.

## 4. First things to set in Customize

Press **Customize** in the top-right of Home. Every change shows in the live preview.

| Setting | Default | Notes |
|---|---|---|
| Home layout | Glass hero | or Classic rows |
| Theme / Live wallpaper | Night Peaks / Auto | 13 themes |
| Animations | Smooth | Premium = 60 fps (heavier on 1 GB TVs) |
| Screen resolution | The TV's own | Bar from 720p to 8K; the TV switches to the closest mode it supports |
| Picture quality | High | Ultra = 60 fps and wide colour where available |
| Clock | Digital, 02:05:00 | Analog or both, 4 dials, seconds effects, 6 date formats |
| Weather location | Auto (from the connection) | or type a city |

To rearrange tiles, hold **OK** (or press **Menu**) on a tile, move it with ◀ ▶, and press **OK** to drop it.
The **+ Show / hide** tile at the end of each row picks what's shown.

## 5. Clean up and back up the TV (optional, advanced)

[`tools/ThomsonTV-Tool.ps1`](tools/ThomsonTV-Tool.ps1) backs up the TV, removes the apps you choose and can
undo everything. It never removes an app without asking, and it protects core TV, input and sign-in parts.

```powershell
.\ThomsonTV-Tool.ps1 -Action connect -Tv 192.168.1.37
.\ThomsonTV-Tool.ps1 -Action backup                 # always first
.\ThomsonTV-Tool.ps1 -Action pick                   # shows every app; tick what to remove, confirm
.\ThomsonTV-Tool.ps1 -Action set-launcher -Launcher com.rakesh.tvlauncher
.\ThomsonTV-Tool.ps1 -Action stock-launcher         # back to Google TV home, keeps the cleanup
.\ThomsonTV-Tool.ps1 -Action restore                # undo everything from the latest backup
```

Removed apps are only hidden for the current user (`pm uninstall -k --user 0`), so `restore` or a factory
reset brings them back.

## 6. Build from source

Needs the .NET 11 SDK with the Android workload, the Android SDK and a JDK.

```powershell
dotnet workload install android
cd src
dotnet build -c Release `
  -p:AndroidSdkDirectory="C:\Program Files (x86)\Android\android-sdk" `
  -p:JavaSdkDirectory="C:\Program Files\Android\openjdk\jdk-21.0.8"
# 32-bit only:  add  -p:RuntimeIdentifiers=android-arm
adb install -r bin\Release\net11.0-android\com.rakesh.tvlauncher-Signed.apk
```

Updates must be signed with the same key as the installed copy. A build signed on another PC has to be
installed after uninstalling the old one, which resets TV Home's settings.

### Build with Docker

Docker Desktop is enough; the image brings its own .NET 11 SDK, Android workload, Android SDK and JDK 21.

```powershell
docker build --target apk --output type=local,dest=out .
# or
docker compose run --rm build
```

Both APKs land in `out\` (`TVHome-universal.apk`, `TVHome-arm32.apk`). The build stops if any APK check in
`tests/apk-check.sh` fails. The first build downloads about 3 GB and takes several minutes; later builds
reuse the cached toolchain.

**Signing.** A Docker build makes its own signing key, so Android refuses it as an update to a copy you
built on your PC. To use your PC's key, pass it as a build secret (it is not stored in the image):

```powershell
docker build --target apk --output type=local,dest=out `
  --secret id=keystore,src="$env:LOCALAPPDATA\Xamarin\Mono for Android\debug.keystore" .
```

**Behind a company proxy** that inspects HTTPS, also pass its certificate: `--secret id=ca,src=proxy-ca.crt`,
plus `--build-arg HTTPS_PROXY=http://proxy:port`.

## 7. Test on a real TV

```powershell
.\tests\test-full.ps1      # Home navigation and frame timing, Customize, clock, resolution bar,
                           # apps open and Home returns, crash log, screenshots in test\final
.\tests\test-screens.ps1   # renders Home at 720p, 1080p, 2K, 4K, 21:9 and 4:3, then restores the TV
```

The tests open Customize with
`adb shell am start -n com.rakesh.tvlauncher/crc64e8776107ef01c159.MainActivity --ez open_customize true`,
so they never depend on where things are on screen. Edit the TV address at the top of each script.

## 8. Troubleshooting

| Problem | Fix |
|---|---|
| `adb` is not recognized | Run the setup kit once (it downloads adb), or add platform-tools to PATH. |
| `unauthorized` or connection refused | Accept the debugging prompt on the TV; make sure USB/Network debugging is on; check the IP. |
| Weather unavailable | Some providers block one location service; TV Home tries three. Or set a city in Customize › Weather location. |
| Home button still opens the old launcher | Run `Install-TVHome.cmd` again and answer **y**, or `ThomsonTV-Tool.ps1 -Action set-launcher`. |
| Animation stutters on a 1 GB TV | Customize › Animations **Smooth**, Picture quality **High** or **Standard**, resolution at the TV's own step. |
| Something looks wrong after many changes | Customize › **Reset look & layout**. |
| Want the stock home back | `Restore-GoogleHome.cmd`, or `ThomsonTV-Tool.ps1 -Action stock-launcher`. |

## License

Proprietary. Copyright (c) 2026 Rakesh Kumar <rakkarajput@gmail.com>. All rights reserved. See [LICENSE](LICENSE).
