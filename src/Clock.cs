// Copyright (c) 2026 Rakesh Kumar <rakkarajput@gmail.com>. All rights reserved.
using Android.Content;
using Android.Graphics;
using Android.OS;
using Android.Views;

namespace RakeshTvLauncher;

/// <summary>Clock and date settings (saved with the other Customize choices).</summary>
static class ClockPrefs
{
    public static readonly string[] TypeNames = { "Digital", "Analog", "Analog + digital" };
    public static readonly string[] DialNames = { "Numbers", "Roman", "Minimal", "Neon" };
    public static readonly string[] TimeNames = { "02:05:00 (12-hour)", "14:05:00 (24-hour)", "2:05:00 (12-hour, no leading zero)" };
    public static readonly string[] SecEffectNames = { "Jump", "Flip", "Slide up", "Pulse", "Fade", "None" };
    public static readonly string[] SecondsNames = { "Show", "Hide" };
    public static readonly string[] DateNames = { "Saturday, 19 December", "Sat, 19 Dec", "19 Dec 2026", "December 19, 2026", "19/12/2026", "Hide date" };
    static readonly string?[] DateFormats = { "dddd, d MMMM", "ddd, d MMM", "d MMM yyyy", "MMMM d, yyyy", "dd/MM/yyyy", null };
    public static readonly string[] HandNames = { "Smooth sweep", "Tick with bounce" };

    public static int Type, Dial, Time, Seconds, Date, Hands, SecEffect;

    public static bool Analog => Type != 0;
    public static bool Digital => Type != 1;
    public static bool ShowSeconds => Seconds == 0;
    public static string Signature => $"{Type}{Dial}{Time}{Seconds}{Date}{Hands}{SecEffect}";

    public static void Load(Context c)
    {
        var p = HomePrefs.Get(c);
        Type = Math.Clamp(p.GetInt("clock_type", 0), 0, TypeNames.Length - 1);
        Dial = Math.Clamp(p.GetInt("clock_dial", 0), 0, DialNames.Length - 1);
        Time = Math.Clamp(p.GetInt("clock_time", 0), 0, TimeNames.Length - 1);
        SecEffect = Math.Clamp(p.GetInt("clock_seffect", 0), 0, SecEffectNames.Length - 1);
        Seconds = Math.Clamp(p.GetInt("clock_seconds", 0), 0, 1);
        Date = Math.Clamp(p.GetInt("clock_date", 0), 0, DateNames.Length - 1);
        Hands = Math.Clamp(p.GetInt("clock_hands", 0), 0, 1);
    }

    public static void Cycle(Context c, string key, int count)
    {
        var p = HomePrefs.Get(c);
        p.Edit()!.PutInt("clock_" + key, (p.GetInt("clock_" + key, 0) + 1) % count)!.Apply();
        Load(c);
    }

    public static void Reset(Context c)
    {
        var e = HomePrefs.Get(c).Edit()!;
        foreach (var k in new[] { "type", "dial", "time", "seconds", "date", "hands", "seffect" }) e.Remove("clock_" + k);
        e.Apply();
        Load(c);
    }

    public static string TimeText(DateTime t) => t.ToString(Time switch { 1 => "HH:mm", 2 => "h:mm", _ => "hh:mm" });
    public static string SecondsText(DateTime t) => ShowSeconds ? t.ToString(":ss") : "";
    public static string DateText(DateTime t) => DateFormats[Date] is { } f ? t.ToString(f) : "";
}

/// <summary>
/// Analog clock face. Dials: Numbers (1–12), Roman (I–XII), Minimal (dots) and Neon (glowing ring with a
/// seconds arc). Second hand: smooth sweep, or a tick that springs past the mark and settles.
/// When it appears, the numerals light up one after another. ~30 fps while visible; nothing allocated per frame.
/// </summary>
public sealed class AnalogClock : View
{
    static readonly string[] Roman = { "XII", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI" };
    readonly Paint _face = new(PaintFlags.AntiAlias), _line = new(PaintFlags.AntiAlias), _num = new(PaintFlags.AntiAlias);
    readonly RectF _arc = new();
    readonly long _born = SystemClock.UptimeMillis();
    readonly bool _animate;
    int _surface, _border, _heading, _muted, _accent;
    bool _running;

    public AnalogClock(Context c, bool animate) : base(c)
    {
        _animate = animate;
        _line.StrokeCap = Paint.Cap.Round;
        _num.TextAlign = Paint.Align.Center;
        _num.SetTypeface(Look.BundledFace(c) ?? Typeface.Create(Look.MapFamily("sans-serif-medium"), TypefaceStyle.Normal));
    }

    public void Apply(TvTheme t)
    {
        _surface = t.Surface; _border = t.Border; _heading = t.Heading; _muted = t.Muted; _accent = t.Accent;
        Invalidate();
    }

    public void Start() { _running = true; Invalidate(); }
    public void Stop() => _running = false;

    static float Spring(float x)       // 0..1 → overshoots ~12 % then settles
    {
        if (x >= 1f) return 1f;
        return 1f - MathF.Exp(-7f * x) * MathF.Cos(10f * x);
    }

    protected override void OnDraw(Canvas c)
    {
        float size = Math.Min(Width, Height);
        if (size <= 0) return;
        float cx = Width / 2f, cy = Height / 2f, r = size / 2f - size * 0.04f;
        var now = DateTime.Now;
        float intro = _animate ? Math.Clamp((SystemClock.UptimeMillis() - _born) / 1400f, 0f, 1f) : 1f;
        int dial = ClockPrefs.Dial;

        // face
        _face.SetStyle(Paint.Style.Fill!);
        _face.Color = new Color(TvTheme.WithAlpha(_surface, Math.Min(255, ((_surface >> 24) & 0xFF) + 30)));
        c.DrawCircle(cx, cy, r, _face);
        _line.SetStyle(Paint.Style.Stroke!);
        if (dial == 3)
        {
            _line.StrokeWidth = size * 0.025f;
            _line.Color = new Color(_accent);
            _line.SetShadowLayer(size * 0.06f, 0, 0, new Color(_accent));
            c.DrawCircle(cx, cy, r, _line);
            _line.ClearShadowLayer();
            // seconds arc grows around the ring
            float sweep = (now.Second + now.Millisecond / 1000f) * 6f;
            _arc.Set(cx - r * 0.9f, cy - r * 0.9f, cx + r * 0.9f, cy + r * 0.9f);
            _line.StrokeWidth = size * 0.02f;
            _line.Color = new Color(TvTheme.WithAlpha(_accent, 120));
            c.DrawArc(_arc, -90f, sweep, false, _line);
        }
        else
        {
            _line.StrokeWidth = Math.Max(1f, size * 0.012f);
            _line.Color = new Color(_border);
            c.DrawCircle(cx, cy, r, _line);
        }

        // ticks and numerals, lit one after another on first show
        for (int i = 0; i < 60; i++)
        {
            bool major = i % 5 == 0;
            float a = MathF.PI * 2f * i / 60f, sin = MathF.Sin(a), cos = MathF.Cos(a);
            float lit = Math.Clamp(intro * 13f - i / 5f, 0f, 1f);
            if (dial == 2)       // minimal: dots on the hours only
            {
                if (!major) continue;
                _face.Color = new Color(TvTheme.WithAlpha(i == 0 ? _accent : _heading, (int)(230 * lit)));
                c.DrawCircle(cx + sin * r * 0.84f, cy - cos * r * 0.84f, size * (i == 0 ? 0.035f : 0.022f), _face);
                continue;
            }
            float r1 = r * (major ? 0.86f : 0.9f), r2 = r * 0.95f;
            _line.StrokeWidth = size * (major ? 0.018f : 0.008f);
            _line.Color = new Color(TvTheme.WithAlpha(major ? _heading : _muted, (int)((major ? 230 : 140) * lit)));
            c.DrawLine(cx + sin * r1, cy - cos * r1, cx + sin * r2, cy - cos * r2, _line);
            if (major)
            {
                int h = i / 5;
                string label = dial == 1 ? Roman[h] : (h == 0 ? "12" : h.ToString());
                _num.TextSize = size * (dial == 1 ? 0.095f : 0.12f);
                _num.Color = new Color(TvTheme.WithAlpha(dial == 3 ? _accent : _heading, (int)(255 * lit)));
                if (dial == 3) _num.SetShadowLayer(size * 0.03f, 0, 0, new Color(_accent)); else _num.ClearShadowLayer();
                float nr = r * 0.66f, pop = 0.6f + 0.4f * Spring(lit);
                c.Save();
                c.Translate(cx + sin * nr, cy - cos * nr);
                c.Scale(pop, pop);
                c.DrawText(label, 0, _num.TextSize * 0.36f, _num);
                c.Restore();
            }
        }

        // hands (they swing into place on first show)
        float sec = ClockPrefs.Hands == 0 || !_animate
            ? now.Second + now.Millisecond / 1000f
            : now.Second - 1 + Spring(Math.Min(1f, now.Millisecond / 380f));
        float min = now.Minute + sec / 60f, hr = now.Hour % 12 + min / 60f;
        float swing = Spring(intro);
        Hand(c, cx, cy, hr * 30f * swing, r * 0.5f, size * 0.045f, _heading);
        Hand(c, cx, cy, min * 6f * swing, r * 0.74f, size * 0.03f, _heading);
        if (ClockPrefs.ShowSeconds)
        {
            Hand(c, cx, cy, sec * 6f * swing, r * 0.82f, size * 0.014f, _accent, tail: r * 0.16f);
        }
        _face.Color = new Color(_accent);
        c.DrawCircle(cx, cy, size * 0.035f, _face);
        _face.Color = new Color(_surface | unchecked((int)0xFF000000));
        c.DrawCircle(cx, cy, size * 0.014f, _face);

        if (_running)
        {
            bool fast = intro < 1f || ClockPrefs.ShowSeconds && (ClockPrefs.Hands == 0 || now.Millisecond < 420) || ClockPrefs.Dial == 3 && ClockPrefs.ShowSeconds;
            PostInvalidateDelayed(fast && _animate ? 33 : 1000 - now.Millisecond + 5);
        }
    }

    void Hand(Canvas c, float cx, float cy, float deg, float len, float width, int color, float tail = 0)
    {
        float a = deg * MathF.PI / 180f, sin = MathF.Sin(a), cos = MathF.Cos(a);
        _line.SetStyle(Paint.Style.Stroke!);
        _line.StrokeWidth = width;
        _line.Color = new Color(color);
        c.DrawLine(cx - sin * tail, cy + cos * tail, cx + sin * len, cy - cos * len, _line);
    }
}
