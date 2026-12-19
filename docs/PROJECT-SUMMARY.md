# TV Home: project summary

**What:** a Home screen (launcher) for Android TV in C# / .NET 11 for Android, plus a PC kit that
backs up, cleans and sets up the TV over ADB.

**Vision:** a smart-TV home that feels premium on cheap hardware: animated, personal, quick to reach
your apps and inputs, with nothing you didn't ask for.

**Who it's for:** owners of budget Android TVs (1–2 GB RAM) who find the stock launcher slow and
cluttered with ads, and people who want to set up a nicer TV for family, sharing one APK.

**Parts**

| Part | Files |
|---|---|
| Home screen, rows, header, actions | `src/MainActivity.cs` |
| Customize screen + live preview | `src/HomeSettingsActivity.cs` |
| Live wallpapers | `src/AmbientView.cs` |
| Themes, look settings, fonts | `src/TvTheme.cs` |
| Tiles, buttons, rows, screen fit | `src/Widgets.cs` |
| Analog/digital clock settings | `src/Clock.cs` |
| Resolution steps + bar | `src/Display.cs` |
| Weather service, icon, card | `src/Weather.cs` |
| Share over Wi-Fi | `src/ShareServer.cs` |
| PC tools | `tools/ThomsonTV-Tool.ps1`, `tools/setup-kit/` |
| TV tests | `tests/` |

```mermaid
flowchart LR
  Remote[Remote D-pad] --> Main[MainActivity]
  Main --> Header[Clock · Weather · Menu]
  Main --> Rows[Carousel rows]
  Main --> Ambient[AmbientView wallpaper]
  Main --> Custom[HomeSettingsActivity]
  Custom --> Prefs[(Private prefs)]
  Main --> Prefs
  Header -->|HTTPS| Meteo[Open-Meteo + IP location]
  Custom --> Share[ShareServer :8765] -->|TVHome.apk| OtherTV[Other TV / phone]
  PC[Setup kit / ThomsonTV-Tool] -->|ADB| TV[(Android TV)]
```
