# API usage

TV Home has no server of its own. It talks to these:

## Weather (free, no key)

| Call | Used for |
|---|---|
| `GET https://freeipapi.com/api/json` → `latitude`, `longitude`, `cityName` | Location from the internet connection (1st choice) |
| `GET https://ipinfo.io/json` → `loc` ("lat,lon"), `city` | Fallback |
| `GET https://get.geojs.io/v1/ip/geo.json` → `latitude`, `longitude`, `city` | Second fallback (some Indian ISPs block the others) |
| `GET https://geocoding-api.open-meteo.com/v1/search?count=1&name=<city>` | When a city is set in Customize › Weather location |
| `GET https://api.open-meteo.com/v1/forecast?latitude=..&longitude=..&current=temperature_2m,weather_code,is_day&daily=weather_code,temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=4` | Current weather + next 3 days |

Weather codes are WMO codes, mapped in `WeatherService.ToSky`. The last answer is cached for
30 minutes and shown when offline. Timeout 10 s.

## Share server (on the TV, only while Customize › Share TV Home is open)

| Request | Response |
|---|---|
| `GET http://<tv-ip>:8765/` | HTML page with a download button and steps |
| `GET http://<tv-ip>:8765/TVHome.apk` | The installed APK (`application/vnd.android.package-archive`) |

## Intents

| Intent | Effect |
|---|---|
| `adb shell am start -n com.rakesh.tvlauncher/crc64e8776107ef01c159.MainActivity --ez open_customize true` | Opens Customize (used by the tests) |
| `android.settings.HOME_SETTINGS` / `MANAGE_DEFAULT_APPS_SETTINGS` | Opened by "Default launcher" where the TV has them |

## PC setup kit

`Install-TVHome.ps1 [-Restore]`: ADB connect, install `TVHome*.apk`, `cmd package set-home-activity`,
and only after a yes, `pm disable-user` on the old Home app (saved to `original-home.txt` for Restore).
