// Copyright (c) 2026 Rakesh Kumar <rakkarajput@gmail.com>. All rights reserved.
using Android.App;
using Android.Content;
using Android.Graphics;
using Android.Views;

namespace RakeshTvLauncher;

/// <summary>
/// Resolution steps from HD to 8K. A step works when the TV can show it (a display mode it reports) or,
/// above the panel, as supersampling: TV Home draws its pictures at that detail and the TV scales them down,
/// which smooths edges. Higher steps need more memory, so steps beyond what the TV's RAM can hold are locked.
/// </summary>
static class Resolution
{
    public static readonly (string Label, int W, int H)[] Steps =
        { ("720p", 1280, 720), ("1080p", 1920, 1080), ("2K", 2560, 1440), ("4K", 3840, 2160), ("8K", 7680, 4320) };

    /// <summary>The panel's step (what the TV shows at its best mode).</summary>
    public static int Native(Activity a)
    {
        var modes = Ui.Modes(a);
        int h = modes.Length > 0 ? modes[0].PhysicalHeight : Math.Min(a.Resources!.DisplayMetrics!.HeightPixels, a.Resources.DisplayMetrics.WidthPixels);
        int best = 0;
        for (int i = 0; i < Steps.Length; i++) if (h >= Steps[i].H * 0.95) best = i;
        return best;
    }

    /// <summary>Highest step this TV's memory can draw: 1 GB → 1080p, 2 GB → 2K, 3 GB → 4K, 6 GB+ → 8K.</summary>
    public static int MaxForMemory(Context c)
    {
        var am = (ActivityManager)c.GetSystemService(Context.ActivityService)!;
        var mi = new ActivityManager.MemoryInfo();
        am.GetMemoryInfo(mi);
        double gb = mi.TotalMem / 1024d / 1024 / 1024;
        return gb >= 5.5 ? 4 : gb >= 2.8 ? 3 : gb >= 1.8 ? 2 : 1;
    }

    /// <summary>Chosen step; -1 (default) = the panel's own resolution.</summary>
    public static int Chosen(Activity a)
    {
        int v = HomePrefs.Get(a).GetInt("look_res", -1);
        int native = Native(a);
        if (v < 0) return native;
        return Math.Clamp(v, 0, Steps.Length - 1);
    }

    public static void Set(Context c, int step) => HomePrefs.Get(c).Edit()!.PutInt("look_res", step)!.Apply();

    /// <summary>Width that wallpaper pictures are drawn at, from the chosen step.</summary>
    public static float RenderWidth = 1920;

    /// <summary>Picks the display mode for the chosen step (the TV switches only to modes it supports)
    /// and the drawing detail for wallpapers.</summary>
    public static void Apply(Activity a)
    {
        int step = Chosen(a);
        // Bitmaps beyond what RAM holds would crash a 1 GB TV, so the drawing detail is capped there;
        // the chosen step and display mode still apply.
        RenderWidth = Steps[Math.Min(step, Math.Max(Native(a), MaxForMemory(a)))].W;
        try
        {
            var modes = Ui.Modes(a);
            if (modes.Length > 0)
            {
                var want = Steps[step];
                var m = modes.FirstOrDefault(x => x.PhysicalHeight <= want.H * 1.05) ?? modes[^1];
                var lp = a.Window!.Attributes!;
                lp.PreferredDisplayModeId = m.ModeId;
                a.Window.Attributes = lp;
            }
            if (Look.Quality == 2 && a.WindowManager!.DefaultDisplay!.IsWideColorGamut)
                a.Window!.Class.GetMethod("setColorMode", Java.Lang.Integer.Type)!.Invoke(a.Window, Java.Lang.Integer.ValueOf(1));
        }
        catch (Exception ex) { Android.Util.Log.Warn("TvHome", "display mode: " + ex.Message); }
    }
}

/// <summary>
/// Customize row with a bar from 720p to 8K. Left / Right moves along it; OK applies. Steps the TV shows
/// natively are marked "screen", steps above it say "sharper drawing", and locked steps say why.
/// </summary>
public sealed class ResolutionBar : View
{
    readonly Paint _p = new(PaintFlags.AntiAlias), _t = new(PaintFlags.AntiAlias);
    readonly RectF _r = new();
    readonly Activity _a;
    int _surface, _border, _text, _muted, _accent;
    int _sel, _native, _max;
    float _anim;                    // animated knob position
    public event Action<int>? Changed;

    public ResolutionBar(Activity a) : base(a)
    {
        _a = a;
        Focusable = true; FocusableInTouchMode = true; Clickable = true;
        _native = Resolution.Native(a);
        _max = Math.Max(_native, Resolution.MaxForMemory(a));
        _sel = Resolution.Chosen(a);
        _anim = _sel;
        _t.SetTypeface(Typeface.Create(Look.MapFamily("sans-serif"), TypefaceStyle.Normal));
        FocusChange += (_, e) =>
        {
            Animate()!.ScaleX(e.HasFocus ? 1.03f : 1f).ScaleY(e.HasFocus ? 1.03f : 1f).SetDuration(200).SetInterpolator(Ui.Overshoot)!.Start();
            Invalidate();
        };
    }

    public void Apply(TvTheme t) { _surface = t.Surface; _border = t.Border; _text = t.Heading; _muted = t.Muted; _accent = t.Accent; Invalidate(); }

    public override bool OnKeyDown(Keycode keyCode, KeyEvent? e)
    {
        int to = keyCode switch { Keycode.DpadLeft => _sel - 1, Keycode.DpadRight => _sel + 1, _ => int.MinValue };
        if (to == int.MinValue) return base.OnKeyDown(keyCode, e);
        if (to < 0 || to >= Resolution.Steps.Length) return true;
        _sel = to;
        Resolution.Set(Context!, _sel);
        Changed?.Invoke(_sel);
        Invalidate();
        return true;
    }

    protected override void OnMeasure(int w, int h) => SetMeasuredDimension(MeasureSpec.GetSize(w), Ui.Dp(Context!, 112));

    protected override void OnDraw(Canvas c)
    {
        float d = Resources!.DisplayMetrics!.Density, W = Width, H = Height;
        // card like the other rows
        _r.Set(d, d, W - d, H - d);
        _p.SetStyle(Paint.Style.Fill!); _p.Color = new Color(_surface);
        c.DrawRoundRect(_r, 18 * d, 18 * d, _p);
        _p.SetStyle(Paint.Style.Stroke!); _p.StrokeWidth = (IsFocused ? 3 : 1) * d; _p.Color = new Color(IsFocused ? _accent : _border);
        c.DrawRoundRect(_r, 18 * d, 18 * d, _p);

        var step = Resolution.Steps[_sel];
        _t.TextSize = 20 * d * Look.TextScale; _t.Color = new Color(_text); _t.TextAlign = Paint.Align.Left;
        c.DrawText("Screen resolution", 30 * d, 36 * d, _t);
        _t.TextAlign = Paint.Align.Right; _t.Color = new Color(_accent);
        c.DrawText($"{step.Label}  {step.W}×{step.H}", W - 30 * d, 36 * d, _t);
        _t.TextSize = 13 * d * Look.TextScale; _t.Color = new Color(_muted);
        string note = _sel == _native ? "This TV's screen resolution"
                    : _sel < _native ? "Lower than the screen: lighter on memory"
                    : _sel > _max ? "Sharper drawing; may be slow, this TV has little memory"
                    : "Above the screen: pictures drawn sharper, then scaled down";
        c.DrawText(note, W - 30 * d, 56 * d, _t);


        // track
        float x0 = 44 * d, x1 = W - 44 * d, y = 76 * d, n = Resolution.Steps.Length - 1;
        _anim += (_sel - _anim) * 0.25f;
        if (Math.Abs(_sel - _anim) > 0.01f) PostInvalidateOnAnimation(); else _anim = _sel;
        _p.SetStyle(Paint.Style.Stroke!); _p.StrokeCap = Paint.Cap.Round; _p.StrokeWidth = 6 * d;
        _p.Color = new Color(TvTheme.WithAlpha(_muted, 70));
        c.DrawLine(x0, y, x1, y, _p);
        _p.Color = new Color(_accent);
        float kx = x0 + (x1 - x0) * _anim / n;
        c.DrawLine(x0, y, kx, y, _p);
        _t.TextAlign = Paint.Align.Center; _t.TextSize = 12 * d * Look.TextScale;
        for (int i = 0; i <= n; i++)
        {
            float x = x0 + (x1 - x0) * i / n;
            bool heavy = i > _max;
            _p.SetStyle(Paint.Style.Fill!);
            _p.Color = new Color(i <= _anim + 0.01f ? _accent : TvTheme.WithAlpha(_muted, 140));
            c.DrawCircle(x, y, 6 * d, _p);
            _t.Color = new Color(i == _sel ? _text : _muted);
            string label = Resolution.Steps[i].Label + (i == _native ? " · screen" : "");
            c.DrawText(label, x, y + 24 * d, _t);
        }
        // knob with glow
        _p.Color = new Color(TvTheme.WithAlpha(_accent, 80));
        c.DrawCircle(kx, y, 15 * d, _p);
        _p.Color = new Color(unchecked((int)0xFFFFFFFF));
        c.DrawCircle(kx, y, 9 * d, _p);
    }
}
