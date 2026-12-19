// Copyright (c) 2026 Rakesh Kumar <rakkarajput@gmail.com>. All rights reserved.
using System.Globalization;
using System.Text.Json;
using Android.Content;
using Android.Graphics;
using Android.OS;
using Android.Views;
using Android.Widget;
using Orientation = Android.Widget.Orientation;
using Path = Android.Graphics.Path;

namespace RakeshTvLauncher;

public enum Sky { Clear, PartlyCloudy, Cloudy, Fog, Rain, Snow, Thunder }

public sealed record WeatherDay(DateTime Date, Sky Sky, int Max, int Min);
public sealed record WeatherNow(string Place, int Temp, Sky Sky, bool IsDay, string Text, WeatherDay[] Days, DateTime Fetched);

/// <summary>
/// Weather from Open-Meteo (free, no account or key). Location comes from the internet connection
/// (ipwho.is) unless a city is set in Customize. The last forecast is cached for 30 minutes and kept for offline use.
/// </summary>
static class WeatherService
{
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

    public static string? City(Context c) => HomePrefs.Get(c).GetString("weather_city", null);

    public static void SetCity(Context c, string? city)
    {
        var e = HomePrefs.Get(c).Edit()!;
        if (string.IsNullOrWhiteSpace(city)) e.Remove("weather_city"); else e.PutString("weather_city", city.Trim());
        e.Remove("weather_json")!.Remove("weather_at")!.Apply();
    }

    public static WeatherNow? Cached(Context c)
    {
        var json = HomePrefs.Get(c).GetString("weather_json", null);
        if (json == null) return null;
        try { return Parse(json, HomePrefs.Get(c).GetString("weather_place", "") ?? "", DateTime.FromBinary(HomePrefs.Get(c).GetLong("weather_at", 0))); }
        catch { return null; }
    }

    public static async Task<WeatherNow?> GetAsync(Context c, bool force)
    {
        var cached = Cached(c);
        if (!force && cached != null && DateTime.Now - cached.Fetched < TimeSpan.FromMinutes(30)) return cached;
        try
        {
            double lat, lon; string place;
            var city = City(c);
            if (city != null)
            {
                using var geo = JsonDocument.Parse(await Http.GetStringAsync(
                    "https://geocoding-api.open-meteo.com/v1/search?count=1&name=" + Uri.EscapeDataString(city)));
                var r = geo.RootElement.GetProperty("results")[0];
                lat = r.GetProperty("latitude").GetDouble(); lon = r.GetProperty("longitude").GetDouble();
                place = r.GetProperty("name").GetString() ?? city;
            }
            else (lat, lon, place) = await Locate();
            string url = string.Format(CultureInfo.InvariantCulture,
                "https://api.open-meteo.com/v1/forecast?latitude={0:0.###}&longitude={1:0.###}&current=temperature_2m,weather_code,is_day" +
                "&daily=weather_code,temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=4", lat, lon);
            var json = await Http.GetStringAsync(url);
            var now = DateTime.Now;
            var w = Parse(json, place, now);
            HomePrefs.Get(c).Edit()!.PutString("weather_json", json)!.PutString("weather_place", place)!.PutLong("weather_at", now.ToBinary())!.Apply();
            return w;
        }
        catch (Exception ex)
        {
            Android.Util.Log.Warn("TvHome", "weather: " + ex.Message);
            return cached;   // offline: show the last forecast
        }
    }

    /// <summary>Location from the internet connection. Several free services are tried in turn,
    /// because some internet providers block one or another.</summary>
    static async Task<(double, double, string)> Locate()
    {
        try
        {
            using var j = JsonDocument.Parse(await Http.GetStringAsync("https://freeipapi.com/api/json"));
            var r = j.RootElement;
            return (r.GetProperty("latitude").GetDouble(), r.GetProperty("longitude").GetDouble(),
                    r.TryGetProperty("cityName", out var c) ? c.GetString() ?? "" : "");
        }
        catch (Exception ex) { Android.Util.Log.Warn("TvHome", "freeipapi: " + ex.Message); }
        try
        {
            using var j = JsonDocument.Parse(await Http.GetStringAsync("https://ipinfo.io/json"));
            var loc = j.RootElement.GetProperty("loc").GetString()!.Split(',');
            return (double.Parse(loc[0], CultureInfo.InvariantCulture), double.Parse(loc[1], CultureInfo.InvariantCulture),
                    j.RootElement.TryGetProperty("city", out var c) ? c.GetString() ?? "" : "");
        }
        catch (Exception ex) { Android.Util.Log.Warn("TvHome", "ipinfo: " + ex.Message); }
        using var g = JsonDocument.Parse(await Http.GetStringAsync("https://get.geojs.io/v1/ip/geo.json"));
        var gr = g.RootElement;
        return (double.Parse(gr.GetProperty("latitude").GetString()!, CultureInfo.InvariantCulture),
                double.Parse(gr.GetProperty("longitude").GetString()!, CultureInfo.InvariantCulture),
                gr.TryGetProperty("city", out var gc) ? gc.GetString() ?? "" : "");
    }

    static WeatherNow Parse(string json, string place, DateTime fetched)
    {
        using var d = JsonDocument.Parse(json);
        var cur = d.RootElement.GetProperty("current");
        int code = cur.GetProperty("weather_code").GetInt32();
        bool day = cur.GetProperty("is_day").GetInt32() == 1;
        var daily = d.RootElement.GetProperty("daily");
        var times = daily.GetProperty("time"); var codes = daily.GetProperty("weather_code");
        var max = daily.GetProperty("temperature_2m_max"); var min = daily.GetProperty("temperature_2m_min");
        var days = new List<WeatherDay>();
        for (int i = 1; i < times.GetArrayLength() && days.Count < 3; i++)      // the next 3 days
            days.Add(new WeatherDay(DateTime.Parse(times[i].GetString()!, CultureInfo.InvariantCulture), ToSky(codes[i].GetInt32()),
                                    (int)Math.Round(max[i].GetDouble()), (int)Math.Round(min[i].GetDouble())));
        return new WeatherNow(place, (int)Math.Round(cur.GetProperty("temperature_2m").GetDouble()), ToSky(code), day, Describe(code), days.ToArray(), fetched);
    }

    /// <summary>WMO weather codes as used by Open-Meteo.</summary>
    public static Sky ToSky(int code) => code switch
    {
        0 => Sky.Clear, 1 or 2 => Sky.PartlyCloudy, 3 => Sky.Cloudy, 45 or 48 => Sky.Fog,
        >= 71 and <= 77 or 85 or 86 => Sky.Snow, >= 95 => Sky.Thunder, >= 51 => Sky.Rain, _ => Sky.Cloudy,
    };

    static string Describe(int code) => code switch
    {
        0 => "Clear", 1 => "Mostly clear", 2 => "Partly cloudy", 3 => "Cloudy", 45 or 48 => "Fog",
        >= 51 and <= 57 => "Drizzle", >= 61 and <= 67 => "Rain", >= 71 and <= 77 => "Snow", >= 80 and <= 82 => "Showers",
        85 or 86 => "Snow showers", >= 95 => "Thunderstorm", _ => "—",
    };
}

/// <summary>Animated weather icon: the sun's rays turn, clouds drift, rain and snow fall, lightning flashes.
/// Small forecast icons are drawn once (Animate = false). ~25 fps, nothing allocated per frame.</summary>
public sealed class WeatherIcon : View
{
    Sky _sky = Sky.Clear;
    bool _day = true, _running;
    readonly bool _animate;
    readonly long _t0 = SystemClock.UptimeMillis();
    readonly Paint _p = new(PaintFlags.AntiAlias);
    readonly Path _cloud = new(), _bolt = new();
    int _built;

    public WeatherIcon(Context c, bool animate) : base(c) { _animate = animate; _p.StrokeCap = Paint.Cap.Round; }

    public void Set(Sky sky, bool day) { _sky = sky; _day = day; Invalidate(); }
    public void Start() { _running = true; Invalidate(); }
    public void Stop() => _running = false;

    void Build(float s)
    {
        _cloud.Reset();
        _cloud.AddCircle(s * 0.38f, s * 0.58f, s * 0.17f, Path.Direction.Cw!);
        _cloud.AddCircle(s * 0.56f, s * 0.5f, s * 0.22f, Path.Direction.Cw!);
        _cloud.AddCircle(s * 0.74f, s * 0.6f, s * 0.15f, Path.Direction.Cw!);
        _cloud.AddRoundRect(new RectF(s * 0.22f, s * 0.58f, s * 0.88f, s * 0.75f), s * 0.08f, s * 0.08f, Path.Direction.Cw!);
        _bolt.Reset();
        _bolt.MoveTo(s * 0.56f, s * 0.7f); _bolt.LineTo(s * 0.46f, s * 0.86f); _bolt.LineTo(s * 0.55f, s * 0.86f); _bolt.LineTo(s * 0.48f, s);
        _bolt.LineTo(s * 0.66f, s * 0.8f); _bolt.LineTo(s * 0.57f, s * 0.8f); _bolt.Close();
        _built = (int)s;
    }

    protected override void OnDraw(Canvas c)
    {
        float s = Math.Min(Width, Height);
        if (s <= 0) return;
        if (_built != (int)s) Build(s);
        float t = _animate ? (SystemClock.UptimeMillis() - _t0) / 1000f : 0f;
        _p.SetStyle(Paint.Style.Fill!);
        bool showSun = _sky is Sky.Clear or Sky.PartlyCloudy;
        if (showSun)
        {
            float cx = _sky == Sky.Clear ? s * 0.5f : s * 0.38f, cy = _sky == Sky.Clear ? s * 0.5f : s * 0.38f, r = s * (_sky == Sky.Clear ? 0.2f : 0.16f);
            if (_day)
            {
                _p.Color = new Color(unchecked((int)0xFFFFC94D));
                c.DrawCircle(cx, cy, r, _p);
                _p.SetStyle(Paint.Style.Stroke!); _p.StrokeWidth = s * 0.045f;
                c.Save(); c.Rotate(t * 25f, cx, cy);
                for (int i = 0; i < 8; i++)
                {
                    c.Rotate(45f, cx, cy);
                    float pulse = 1f + 0.08f * MathF.Sin(t * 3f + i);
                    c.DrawLine(cx, cy - r * 1.45f, cx, cy - r * 1.45f - s * 0.09f * pulse, _p);
                }
                c.Restore();
                _p.SetStyle(Paint.Style.Fill!);
            }
            else
            {
                _p.Color = new Color(unchecked((int)0xFFE8EEF8));
                c.DrawCircle(cx, cy, r, _p);
                _p.Color = new Color(unchecked((int)0x55000000));
                c.DrawCircle(cx + r * 0.45f, cy - r * 0.3f, r * 0.85f, _p);                 // crescent shading
            }
        }
        if (_sky != Sky.Clear)
        {
            float drift = _animate ? MathF.Sin(t * 0.8f) * s * 0.04f : 0f;
            c.Save(); c.Translate(drift, 0);
            _p.Color = new Color(_sky is Sky.Rain or Sky.Thunder ? unchecked((int)0xFFB8C4D4) : unchecked((int)0xFFF2F6FA));
            c.DrawPath(_cloud, _p);
            c.Restore();
        }
        switch (_sky)
        {
            case Sky.Rain:
                _p.SetStyle(Paint.Style.Stroke!); _p.StrokeWidth = s * 0.035f; _p.Color = new Color(unchecked((int)0xFF6EC6FF));
                for (int i = 0; i < 4; i++)
                {
                    float ph = (t * 1.6f + i * 0.27f) % 1f, x = s * (0.34f + i * 0.13f), y = s * (0.78f + ph * 0.2f);
                    _p.Alpha = (int)(255 * (1 - ph));
                    c.DrawLine(x, y, x - s * 0.03f, y + s * 0.07f, _p);
                }
                _p.Alpha = 255; _p.SetStyle(Paint.Style.Fill!);
                break;
            case Sky.Snow:
                _p.Color = new Color(unchecked((int)0xFFFFFFFF));
                for (int i = 0; i < 4; i++)
                {
                    float ph = (t * 0.6f + i * 0.25f) % 1f, x = s * (0.34f + i * 0.13f) + MathF.Sin(t * 2f + i) * s * 0.02f;
                    _p.Alpha = (int)(255 * (1 - ph));
                    c.DrawCircle(x, s * (0.8f + ph * 0.18f), s * 0.03f, _p);
                }
                _p.Alpha = 255;
                break;
            case Sky.Thunder:
                float flash = _animate ? (MathF.Sin(t * 2.2f) > 0.85f ? 1f : 0.35f) : 1f;
                _p.Color = new Color(TvTheme.WithAlpha(unchecked((int)0xFFFFD54F), (int)(255 * flash)));
                c.DrawPath(_bolt, _p);
                break;
            case Sky.Fog:
                _p.SetStyle(Paint.Style.Stroke!); _p.StrokeWidth = s * 0.045f; _p.Color = new Color(unchecked((int)0xCCE0E6EE));
                for (int i = 0; i < 3; i++)
                {
                    float off = _animate ? MathF.Sin(t * 0.9f + i * 1.5f) * s * 0.06f : 0f, y = s * (0.8f + i * 0.08f);
                    c.DrawLine(s * 0.25f + off, y, s * 0.8f + off, y, _p);
                }
                _p.SetStyle(Paint.Style.Fill!);
                break;
        }
        if (_animate && _running) PostInvalidateDelayed(40);
    }
}

/// <summary>Glass hero weather panel: animated icon, temperature, condition and place, then a 3-day forecast.
/// Press OK to refresh.</summary>
public sealed class WeatherCard : LinearLayout
{
    readonly Android.Graphics.Drawables.GradientDrawable _bg = new();
    readonly WeatherIcon _icon;
    readonly TextView _temp, _text, _place;
    readonly LinearLayout _days;
    readonly List<(TextView Day, WeatherIcon Icon, TextView Range)> _cols = new();
    TvTheme? _theme;
    int _accent;
    /// <summary>Space kept free on the right for the menu buttons; forecast days are dropped until the card fits.</summary>
    public int ReserveEnd { get; set; }

    public WeatherCard(Context c) : base(c)
    {
        Orientation = Orientation.Horizontal;
        SetGravity(GravityFlags.CenterVertical);
        Focusable = true; FocusableInTouchMode = true; Clickable = true;
        SetPadding(Ui.Dp(c, 16), Ui.Dp(c, 10), Ui.Dp(c, 18), Ui.Dp(c, 10));
        _bg.SetCornerRadius(Ui.Dp(c, 18));
        Background = _bg;

        _icon = new WeatherIcon(c, true);
        AddView(_icon, new LayoutParams(Ui.Dp(c, 62), Ui.Dp(c, 62)));
        var mid = new LinearLayout(c) { Orientation = Orientation.Vertical };
        _temp = Ui.Text(c, 34, "sans-serif-light");
        _text = Ui.Text(c, 13, "sans-serif-medium");
        _place = Ui.Text(c, 12, "sans-serif");
        _temp.Text = "--°"; _text.Text = "Loading weather…"; _place.Text = "";
        foreach (var tv in new[] { _text, _place }) { tv.SetMaxLines(1); tv.Ellipsize = Android.Text.TextUtils.TruncateAt.End; }
        mid.AddView(_temp); mid.AddView(_text, new LayoutParams(-2, -2) { TopMargin = Ui.Dp(c, 2) }); mid.AddView(_place);
        AddView(mid, new LayoutParams(Ui.Dp(c, 118), -2) { MarginStart = Ui.Dp(c, 10) });
        _days = new LinearLayout(c) { Orientation = Orientation.Horizontal };
        AddView(_days, new LayoutParams(-2, -2) { MarginStart = Ui.Dp(c, 6) });

        FocusChange += (_, a) =>
        {
            Animate()!.ScaleX(a.HasFocus ? 1.04f : 1f).ScaleY(a.HasFocus ? 1.04f : 1f).TranslationZ(a.HasFocus ? Ui.Dp(c, 12) : 0)
                      .SetDuration(220).SetInterpolator(a.HasFocus ? Ui.Overshoot : Ui.Decel)!.Start();
            _bg.SetStroke(Ui.Dp(c, a.HasFocus ? 2 : 0), new Color(_accent));
        };
    }

    protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
    {
        base.OnMeasure(widthMeasureSpec, heightMeasureSpec);
        if (MeasureSpec.GetMode(widthMeasureSpec) == MeasureSpecMode.Unspecified || _days.ChildCount == 0) return;
        // Work out how many forecast days fit, and change visibility only when that number changes:
        // toggling it on every pass would re-layout the whole screen every frame.
        int col = Ui.Dp(Context!, 54), n = _days.ChildCount, shown = 0;
        for (int i = 0; i < n; i++) if (_days.GetChildAt(i)!.Visibility == ViewStates.Visible) shown++;
        int full = MeasuredWidth + (n - shown) * col, room = MeasureSpec.GetSize(widthMeasureSpec) - ReserveEnd;
        int fit = n;
        while (fit > 0 && full - (n - fit) * col > room) fit--;
        if (fit == shown) return;
        for (int i = 0; i < n; i++) _days.GetChildAt(i)!.Visibility = i < fit ? ViewStates.Visible : ViewStates.Gone;
        base.OnMeasure(widthMeasureSpec, heightMeasureSpec);
    }

    public void Start() => _icon.Start();
    public void Stop() => _icon.Stop();

    public void Show(WeatherNow? w)
    {
        if (w == null) { _text.Text = "Weather unavailable"; _place.Text = "Check the internet, then press OK"; return; }
        _icon.Set(w.Sky, w.IsDay);
        _temp.Text = $"{w.Temp}°";
        _text.Text = w.Text;
        _place.Text = string.IsNullOrEmpty(w.Place) ? "" : w.Place;
        _days.RemoveAllViews(); _cols.Clear();
        foreach (var d in w.Days)
        {
            var col = new LinearLayout(Context) { Orientation = Orientation.Vertical };
            col.SetGravity(GravityFlags.CenterHorizontal);
            var day = Ui.Text(Context!, 12, "sans-serif-medium"); day.Text = d.Date.ToString("ddd");
            var ic = new WeatherIcon(Context!, false); ic.Set(d.Sky, true);
            var range = Ui.Text(Context!, 11, "sans-serif"); range.Text = $"{d.Max}° {d.Min}°";
            col.AddView(day); col.AddView(ic, new LayoutParams(Ui.Dp(Context!, 28), Ui.Dp(Context!, 28)) { TopMargin = Ui.Dp(Context!, 2) }); col.AddView(range);
            _days.AddView(col, new LayoutParams(Ui.Dp(Context!, 54), -2));
            _cols.Add((day, ic, range));
        }
        if (_theme != null) Apply(_theme);
    }

    public void Apply(TvTheme t)
    {
        _theme = t; _accent = t.Accent;
        _bg.SetColor(TvTheme.WithAlpha(t.Surface, Math.Min(255, ((t.Surface >> 24) & 0xFF) + 20)));
        _bg.SetStroke(Ui.Dp(Context!, IsFocused ? 2 : 0), new Color(t.Accent));
        _temp.SetTextColor(new Color(t.Heading));
        _text.SetTextColor(new Color(t.Text));
        _place.SetTextColor(new Color(t.Muted));
        foreach (var (d, _, r) in _cols) { d.SetTextColor(new Color(t.Muted)); r.SetTextColor(new Color(t.Text)); }
        Ui.Glow(this, t.Accent);
    }
}
