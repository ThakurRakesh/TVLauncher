# TV Home

An animated Home screen (launcher) for Android TV, written in C# with .NET 11 for Android (no MAUI).
Built and tested on a Thomson 32" Android TV (Android 11, 1 GB RAM, 32-bit Realtek chip), and it
scales to any TV from 720p to 8K.

![Home screen: Night Peaks theme, weather, carousel rows](docs/images/home.png)

![Analog + digital clock](docs/images/home-analog-clock.png)

<!-- repo-overview:start -->
## Overview

| | |
|---|---|
| **Repository** | [TVLauncher](https://github.com/ThakurRakesh/TVLauncher) |
| **What it does** | Animated home screen for Android TV, built for low-memory TVs. |
| **Purpose** | Replace a slow, ad-filled TV home screen with a fast and clean one. |
| **Stack** | C#, .NET 11 for Android, xUnit |

**Highlights**

- Digital and analog clocks with effects
- Animated weather with a 3-day forecast
- Runs on a 1 GB RAM TV
- Scales from 720p to 8K
<!-- repo-overview:end -->

## What's new

- **1.4.1 (2026-12-29):** a **Copyright** notice over Home on first launch, with **Accept** and **Exit**. It shows once (again only if the notice changes); the remote's D-pad moves between the notice, Accept and Exit, and Back stays on it. Accept saves with a spinner and then shows the welcome prompt; Exit opens the list of Home apps (or the Home settings) so the TV is never left without a Home screen. Unit tests in `tests/TVHome.Tests`. [Change notes](docs/changes/2026-12-29-v1.4.1-copyright.md)

## Install

| File | For |
|---|---|
| [downloads/TVHome-universal.apk](downloads/TVHome-universal.apk) (16 MB) | Any Android TV 8.0+, 32- or 64-bit. Use this one to share. |
| [downloads/TVHome-arm32.apk](downloads/TVHome-arm32.apk) (8 MB) | 32-bit TVs only (like the Thomson): half the size. |
| [downloads/TVHome-Setup-Kit.zip](downloads/TVHome-Setup-Kit.zip) | One-click install from a Windows PC. |

**With a PC:** unzip the setup kit, turn on *Developer options › USB debugging* on the TV, double-click
`Install-TVHome.cmd` and type the TV's IP address. It installs TV Home and makes it the Home screen,
asking before it turns anything off. `Restore-GoogleHome.cmd` switches back.

**Without a PC:** copy the APK to the TV (USB stick or the Downloader app), install, and open TV Home; it
offers to become the Home screen. From a TV that already has it: *Customize › Share TV Home* shows a
web address (`http://<tv-ip>:8765`) that other TVs on the same Wi-Fi can download it from.

## Features

- **Glass hero header:** digital clock (02:05:00, 24-hour or 2:05:00), optional **analog clock** with
  Numbers, Roman, Minimal or Neon dial, smooth-sweep or tick-with-bounce second hand, and a seconds
  effect (Jump, Flip, Slide up, Pulse, Fade). Six date formats.
- **Weather** with an animated icon and 3-day forecast (Open-Meteo, no account). Location from the
  internet connection or a city you type; cached for 30 minutes and shown offline.
- **Carousel rows** (TV & inputs, Apps, Cast & settings) with ‹ › arrows; tiles scroll only inside the
  row. Each row animates its own way: inputs slide and lift, apps pop and zoom, cast flips and tilts.
  Hold OK to move a tile; **+** shows or hides tiles.
- **13 themes and live wallpapers** (Night Peaks, Alpine, Purple Dusk, Aurora Lake, Rangoli, Monsoon…).
- **Customize** with a live preview: layout, theme, wallpaper, animations, **screen resolution bar
  (720p → 8K)**, picture quality, clock, fonts (11, including a neon style), font colour, text size,
  tile height, text effects (Neon glow), icon bounce, menu-button style (solid + animated by default),
  focus spotlight, weather location, default launcher, share, reset. Long descriptions show under the
  preview.

![Customize](docs/images/customize.png)

![Resolution bar](docs/images/resolution-bar.png)

## Every screen size

The layout is designed at 960 × 540 dp and the density is set so it fills the real screen exactly, so
720p, 1080p, 2K, 4K, 8K, ultra-wide and 4:3 screens all get the same layout, drawn at their own pixels.
Tested on the TV by overriding its display size:

| 1080p | 2K | 21:9 ultra-wide | 4:3 |
|---|---|---|---|
| ![](docs/images/screens/1080p.png) | ![](docs/images/screens/2K-QHD.png) | ![](docs/images/screens/ultrawide.png) | ![](docs/images/screens/4x3.png) |

The **Screen resolution** bar picks a step from 720p to 8K. The TV switches to the closest display mode
it supports; steps above the panel draw wallpapers at that detail and scale them down. On TVs with
little memory the drawing detail is held at what the RAM allows, so the launcher can't run out of memory.

## Speed (measured on the 1 GB TV with `dumpsys gfxinfo`)

| | Janky frames | Median frame |
|---|---|---|
| Idle | 0 % | 9 ms |
| Scrolling the rows | 28 % | 11 ms |

Wallpaper scenes are pre-rendered once; tiles skip offscreen layers; nothing is allocated per frame.

## Build

```powershell
cd src
dotnet build -c Release -p:AndroidSdkDirectory="C:\Program Files (x86)\Android\android-sdk" -p:JavaSdkDirectory="C:\Program Files\Android\openjdk\jdk-21.0.8"
# 32-bit only (smaller):  add  -p:RuntimeIdentifiers=android-arm
```

**With Docker** (no Android SDK on your PC needed; the image installs .NET 11, the Android workload,
the Android SDK and JDK 21):

```bash
docker build --target apk --output type=local,dest=out .   # builds both APKs, runs the APK checks, copies them to ./out
docker compose run --rm build                              # same, through compose
```

Every Docker build runs `tests/apk-check.sh` on both APKs (package, version, minSdk, Home and Android TV
launcher entries, permissions, fonts, 32/64-bit code, size limits, signature) and fails if any check fails.
To sign with your own key so the APK updates the copy already on the TV, add
`--secret id=keystore,src="<path to debug.keystore>"` (see [SETUP.md](SETUP.md#6-build-from-source)).

Tests on a real TV: `tests/test-full.ps1` (navigation, jank, Customize, clock, resolution bar, apps
open and return Home, crash log) and `tests/test-screens.ps1` (screen sizes).

Setup, sharing, cleanup and troubleshooting: **[SETUP.md](SETUP.md)**

More: [project summary](docs/PROJECT-SUMMARY.md) · [API usage](docs/API.md) · [changelog](docs/CHANGELOG.md) · [v1.4 change notes](docs/changes/2026-12-19-v1.4.md)

## Security

- Stores only look-and-layout choices (theme, order, clock style…) in the app's private storage. It
  holds no accounts, passwords or personal data, so there is nothing to encrypt; no superadmin login
  is built in because a TV Home screen has nothing to protect behind one.
- Network: only the weather lookups (HTTPS) and the optional Share server, which runs on the home
  network only while the Share window is open and serves nothing but this APK.
- **Binary protection:** the APK is signed, so Android refuses an update signed with a different key;
  Release builds are fully trimmed, with debugger, tracing and stack-trace support removed.
- Every screen catches unexpected errors and logs them (tag `TvHome`) instead of crashing.

## License

Proprietary. Copyright (c) 2026 Rakesh Kumar <rakkarajput@gmail.com>. All rights reserved. No rights
are granted to anyone else without written permission. Third-party components keep their own licenses
(fonts: SIL Open Font License). See [LICENSE](LICENSE).


## Developer Docs

Read [developer/README.md](developer/README.md) for the workflow, coding standards, OOP, SOLID, DSA, memory management, security, design patterns, architecture, and the workflow for each feature. All files use ASD-STE100 Simplified Technical English.
