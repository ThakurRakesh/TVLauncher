# TV Home: changes and fixes

```mermaid
flowchart LR
  Remote[Remote D-pad] --> Main[MainActivity: Home rows]
  Main --> Ambient[AmbientView: live wallpaper]
  Main --> Tiles[Tile / Pill widgets]
  Main --> Settings[HomeSettingsActivity]
  Settings --> Prefs[(HomePrefs: theme, wallpaper, motion, order, hidden)]
  Main --> Prefs
  Main -->|StartActivity, 150 ms fade| Apps[Installed apps & TV inputs]
```



## 1.4.1: copyright notice (2026-12-29)

First launch shows a copyright notice over Home with Accept and Exit (D-pad reachable, Back stays, shown once per notice
version). Exit hands the choice of Home screen to the system. New xUnit project `tests/TVHome.Tests`; the APK check now
expects version 1.4.1 (code 5). Details: [changes/2026-12-29-v1.4.1-copyright.md](changes/2026-12-29-v1.4.1-copyright.md).

## Docker build (2026-12-27)

Build both APKs with only Docker: `docker build --target apk --output type=local,dest=out .` or
`docker compose run --rm build`. Every build runs `tests/apk-check.sh` (26 checks). Details:
[changes/2026-12-27-docker.md](changes/2026-12-27-docker.md).

## 1.4 (2026-12-19)

Screens 720p → 8K and any aspect ratio; resolution bar; picture quality; analog clock with 4 dials;
02:05:00 time format and seconds effects; font colour; solid animated menu buttons; tidier header;
long descriptions under the preview; Share TV Home over Wi-Fi; PC setup kit; 32-bit APK at 8.2 MB.
Details, code, diagram and test results: [changes/2026-12-19-v1.4.md](changes/2026-12-19-v1.4.md).
Setup guide added: [SETUP.md](../SETUP.md).

## 1.2 (2026-12-19) — built and installed on the TV

| Change | Code | Impact |
|---|---|---|
| **Glass hero** layout (Customize › Home layout): big thin clock with seconds, Last opened card (OK reopens it), inputs row with live Connected / Nothing connected status, compact app icons with "N of M shown" | `MainActivity.BuildHeroHeader`, `LastOpenedCard`, `Tile(compact)` | TV-style home like modern custom launchers |
| 4 scenic themes + wallpapers drawn in code: Night Peaks (Milky Way over mountains), Alpine (clouds, snow-lit ridges), Purple Dusk (sunset), Aurora Lake (aurora mirrored in a lake) | `AmbientView.DrawRidges/DrawAurora/Cloud` | Ridges are pre-built paths (midpoint displacement), only slid each frame |
| Measured: Home settings screen median frame 11 ms (budget 16.6 ms) | — | Smooth on 1 GB RAM |

OrbiQ on the same day: v3.9.2 from master installed; opens in ~4 s (v3.9 took 90+ s with no AOT), uses ~130 MB (was 180–265 MB). Its "closed unexpectedly" screen was a false alarm: exits were LOW_MEMORY while in the background and EXIT_SELF status 0 (normal close).

## 1.1 (2026-12-19) — included in 1.2

| Change | Code | Impact |
|---|---|---|
| Removed "Stock home" and "Settings" header buttons; added **Customize** | `MainActivity.BuildHeader` | Stock home could not open once Google's launcher was switched off |
| New **Home settings** screen with Back and Home buttons: theme, wallpaper, animation level, default launcher, reset layout, about | `HomeSettingsActivity.cs`, `SettingRow` | Settings in one place |
| **Default launcher** setting: opens Android's Home chooser where the TV has one; otherwise shows the current default and the PC command to switch | `HomeSettingsActivity.DefaultLauncher` | Android doesn't let one app switch another launcher on or off |
| Faster app opening: wallpaper stops first, 150 ms fade, wallpaper GPU memory freed on `OnStop` / `OnTrimMemory` | `MainActivity.Launch`, `Resources/anim` | Less waiting and fewer background apps killed on 1 GB RAM |
| 4 new themes (Aurora, Ocean, Sunset, Monsoon) and 4 new wallpapers (Aurora ribbons, Ocean waves, Monsoon rain with soft lightning, Fireflies) | `TvTheme.cs`, `AmbientView.cs` | More looks; all batched, no per-frame allocation |
| Animation level Off / Smooth / Premium; parallax on focus; breathing glow (Premium); focused row title highlight | `AmbientView.SetMotion`, `Tile.Breathe`, `MainActivity.OnFocusMoved` | Off is fastest; Premium is the richest |
| Script: `-Action stock-launcher` brings back Google TV home without reinstalling removed apps | `ThomsonTV-Tool.ps1` | `restore` also reinstalled Netflix etc. |

## 1.0 (2026-12-15)

| Change / fix | Impact |
|---|---|
| First build: themed rows, live wallpaper, focus glow and sweep, clock with seconds, re-arrange, show/hide, Screen Cast help | New default launcher |
| Fix: wallpaper crash, `LinearGradient(int,int)` bound to the colour-long overload | Use the `int[]` overload |
| Fix: 84% janky frames (18 ms median) from ~250 drawing calls per frame | Batched points, cached paths, 30 fps drift: 1% janky, 6 ms |
| Fix: Rangoli drawn behind the clock | Moved to the bottom-right corner |

## 1.3 — 2026-12-19
- Default look: Glass hero + Night Peaks; Apps row shows YouTube, JioHotstar, OrbiQ, Live TV, Media Player, File Manager+, Play Store (others via + Show/hide).
- Carousel rows with ‹ › arrows; tiles scroll only inside the row and never get cut in half (snap to the left edge).
- Each row animates its own way: inputs slide in and lift, apps pop in and zoom, cast & settings flip down and tilt.
- Weather panel replaces "Last opened": animated icon, temperature, place, 3-day forecast (Open-Meteo, no key; location from freeipapi.com → ipinfo.io → geojs.io, or a city set in Customize; cached 30 min, works offline from cache).
- Customize: font (11 styles incl. bundled Neon, Retro neon, Script, Strong, Future, Bold round — SIL OFL fonts), font colour (9), text size, tile height, text effect (incl. Neon glow), icon bounce, focus spotlight, menu buttons (Solid + animated by default, Solid, Glass), weather location, live preview.
- Performance: scenic wallpapers pre-rendered to bitmaps; tiles skip offscreen layers. Night Peaks navigation jank 94% → ~30%, GPU 5 ms median.
- Tested on the Thomson TV: no crashes; YouTube and OrbiQ v4.0.2 open and HOME returns to TV Home.
