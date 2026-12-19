// Copyright (c) 2026 Rakesh Kumar <rakkarajput@gmail.com>. All rights reserved.
using Android.Animation;
using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Runtime;
using Android.Text;
using Android.Util;
using Android.Views;
using Android.Views.Animations;
using Android.Widget;
using Orientation = Android.Widget.Orientation;

namespace RakeshTvLauncher;

/// <param name="Icon">Square app icon, used by the compact (Glass hero) app row.</param>
/// <param name="Status">Second line under the label, e.g. "Connected" for an HDMI input.</param>
public enum FocusStyle { Zoom, Lift, Tilt }

public sealed record AppEntry(string Label, string Package, Drawable? Visual, bool IsBanner, Intent? Launch, Action? Run = null,
                              Drawable? Icon = null, string? Status = null, string Sub = "App on this TV");

static class Ui
{
    static readonly IInterpolator[] Bounces = { new DecelerateInterpolator(1.8f), new OvershootInterpolator(1.3f), new OvershootInterpolator(2.8f), new BounceInterpolator() };

    /// <summary>Focus "pop" curve, from the Icon bounce setting (Off, Soft, Bouncy, Springy).</summary>
    public static IInterpolator Overshoot => Bounces[Look.Bounce];
    public static readonly IInterpolator Decel = new DecelerateInterpolator(1.8f);
    public static readonly IInterpolator Smooth = new AccelerateDecelerateInterpolator();

    /// <summary>
    /// Every screen gets the same layout: the design is 960 x 540 dp, and the density is set so that it
    /// fills the real panel exactly — 720p, 1080p, 2K, 4K, 8K, ultra-wide or 4:3. Text and tiles stay sharp
    /// because they are drawn at the panel's real pixels; only the units change.
    /// </summary>
    /// <summary>Display modes the TV reports, best (most pixels, then highest refresh) first.</summary>
    public static Android.Views.Display.Mode[] Modes(Android.App.Activity a)
    {
        try
        {
            return (a.WindowManager!.DefaultDisplay!.GetSupportedModes() ?? Array.Empty<Android.Views.Display.Mode>())
                .OrderByDescending(m => (long)m.PhysicalWidth * m.PhysicalHeight).ThenByDescending(m => m.RefreshRate).ToArray();
        }
        catch { return Array.Empty<Android.Views.Display.Mode>(); }
    }

    public static string ModeName(Android.Views.Display.Mode m)
    {
        int w = m.PhysicalWidth, h = m.PhysicalHeight;
        string tag = h >= 4320 ? "8K" : h >= 2160 ? "4K" : h >= 1440 ? "2K" : h >= 1080 ? "Full HD" : h >= 720 ? "HD" : "SD";
        return $"{tag} {w}×{h} @ {Math.Round(m.RefreshRate)} Hz";
    }

    public static Context FitScreen(Context c)
    {
        try
        {
            var wm = c.GetSystemService(Context.WindowService)!.JavaCast<IWindowManager>()!;
            var dm = new DisplayMetrics();
            wm.DefaultDisplay!.GetRealMetrics(dm);
            int w = Math.Max(dm.WidthPixels, dm.HeightPixels), h = Math.Min(dm.WidthPixels, dm.HeightPixels);
            if (w <= 0 || h <= 0) return c;
            float density = Math.Min(w / 960f, h / 540f);
            var cfg = new Android.Content.Res.Configuration(c.Resources!.Configuration);
            cfg.DensityDpi = Math.Max(80, (int)Math.Round(density * 160));
            cfg.FontScale = 1f;        // the launcher has its own Text size setting
            return c.CreateConfigurationContext(cfg)!;
        }
        catch { return c; }
    }

    public static int Dp(Context c, float v) => (int)(v * c.Resources!.DisplayMetrics!.Density + 0.5f);

    /// <summary>A text view in the chosen font, size and text effect (Customize).</summary>
    public static TextView Text(Context c, float sp, string family, TypefaceStyle style = TypefaceStyle.Normal)
    {
        var t = new TextView(c) { Typeface = (sp >= 15 ? Look.BundledFace(c) : null) ?? Typeface.Create(Look.MapFamily(family), style) };
        t.SetTextSize(ComplexUnitType.Sp, sp * Look.TextScale);
        t.SetIncludeFontPadding(false);
        Effect(t);
        return t;
    }

    public static void Effect(TextView t)
    {
        float d = t.Context!.Resources!.DisplayMetrics!.Density;
        switch (Look.Effect)
        {
            case 1: t.SetShadowLayer(4 * d, 0, 1.5f * d, new Color(unchecked((int)0x99000000))); break;   // soft shadow
            case 2: t.SetShadowLayer(9 * d, 0, 0, new Color(unchecked((int)0x99FFFFFF))); break;         // glow
            case 3: t.SetShadowLayer(1.2f * d, 0, 0, new Color(unchecked((int)0xFF000000))); break;      // outline
            case 4: t.SetShadowLayer(12 * d, 0, 0, new Color(TvTheme.WithAlpha(Look.Accent, 240))); break; // neon glow in the theme colour
            default: t.SetShadowLayer(0, 0, 0, new Color(0)); break;
        }
    }

    public static void Glow(View v, int color)
    {
        if (Build.VERSION.SdkInt >= BuildVersionCodes.P)
        {
            v.SetOutlineSpotShadowColor(new Color(color));
            v.SetOutlineAmbientShadowColor(new Color(color));
        }
    }
}

/// <summary>App / input tile: grows with a slight overshoot, glows in the theme accent and gets a light sweep on focus.
/// In Premium motion the glow gently breathes while the tile stays focused.</summary>
public sealed class Tile : FrameLayout
{
    /// <summary>Dimmed tiles fade without an extra offscreen layer (cheaper on the 1 GB TV).</summary>
    public override bool HasOverlappingRendering => false;
    /// <summary>Set from the Animations setting.</summary>
    public static bool Shine = true, Breathe;

    readonly GradientDrawable _bg = new();
    readonly Paint _shinePaint = new(PaintFlags.AntiAlias);
    readonly Matrix _m = new();
    readonly TextView _label;
    readonly TextView? _status;
    readonly bool _live;
    LinearGradient? _shader;
    ValueAnimator? _anim, _pulse;
    float _shine = -1f;
    int _accent, _accent2, _border;
    bool _lifted;
    float _restX = 1f, _restY = 1f, _restA = 1f;

    public AppEntry Entry { get; }
    public bool Movable { get; set; }
    /// <summary>How this row's tiles react to focus: Zoom (apps), Lift (inputs), Tilt (cast &amp; settings).</summary>
    public FocusStyle Style { get; set; } = FocusStyle.Zoom;
    public string RowId { get; set; } = "";

    /// <param name="compact">Icon above the label instead of the wide banner (Glass hero apps row).</param>
    public Tile(Context c, int w, int h, AppEntry e, float labelSp, bool compact = false) : base(c)
    {
        Entry = e;
        Focusable = true; FocusableInTouchMode = true; Clickable = true;
        LayoutParameters = new LinearLayout.LayoutParams(w, h) { MarginEnd = Ui.Dp(c, 18) };
        _bg.SetCornerRadius(Ui.Dp(c, 14));
        Background = _bg;
        ClipToOutline = true;
        SetWillNotDraw(false);

        _label = Ui.Text(c, labelSp, "sans-serif-medium");
        _label.SetMaxLines(1); _label.Ellipsize = TextUtils.TruncateAt.End; _label.Gravity = GravityFlags.Center;
        _label.Text = e.Label;

        if (e.Status != null)
        {
            _status = Ui.Text(c, 12, "sans-serif");
            _status.Text = e.Status;
            _status.SetMaxLines(1); _status.Gravity = GravityFlags.Center;
            _live = e.Status is "Connected" or "Standby";
        }

        var visual = compact ? e.Icon ?? (e.IsBanner ? null : e.Visual) : e.Visual;
        if (!compact && e.IsBanner && e.Visual != null)
        {
            var iv = new ImageView(c);
            iv.SetScaleType(ImageView.ScaleType.CenterCrop!);
            iv.SetImageDrawable(e.Visual);
            AddView(iv, new LayoutParams(-1, -1));
        }
        else
        {
            var col = new LinearLayout(c) { Orientation = Orientation.Vertical };
            col.SetGravity(GravityFlags.Center);
            col.SetPadding(Ui.Dp(c, 8), 0, Ui.Dp(c, 8), 0);
            if (visual != null)
            {
                var iv = new ImageView(c);
                iv.SetImageDrawable(visual);
                int s = compact ? Math.Min(h * 52 / 100, Ui.Dp(c, 52)) : Math.Min(h * 45 / 100, Ui.Dp(c, 44));
                col.AddView(iv, new LinearLayout.LayoutParams(s, s) { BottomMargin = Ui.Dp(c, 6) });
            }
            col.AddView(_label, new LinearLayout.LayoutParams(-1, -2));
            if (_status != null) col.AddView(_status, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Ui.Dp(c, 4) });
            AddView(col, new LayoutParams(-1, -1));
        }

        FocusChange += (_, a) => SetFocusedLook(a.HasFocus);
    }

    public void Apply(TvTheme t)
    {
        _accent = t.Accent; _accent2 = t.Accent2; _border = t.Border;
        _bg.SetColor(t.Surface);
        _bg.SetStroke(Ui.Dp(Context!, IsFocused ? 3 : 1), new Color(IsFocused ? _accent : _border));
        _label.SetTextColor(new Color(t.Text));
        _status?.SetTextColor(new Color(_live ? t.Accent : TvTheme.WithAlpha(t.Muted, 170)));
        Ui.Glow(this, t.Accent);
    }

    /// <summary>Picked up for re-arranging: lifted higher with a thicker accent ring.</summary>
    public void SetMoving(bool m)
    {
        _lifted = m;
        StopPulse();
        Animate()!.ScaleX(m ? 1.18f : IsFocused ? 1.1f : 1f).ScaleY(m ? 1.18f : IsFocused ? 1.1f : 1f)
                  .TranslationZ(Ui.Dp(Context!, m ? 30 : IsFocused ? 16 : 0)).TranslationY(m ? -Ui.Dp(Context!, 8) : 0)
                  .SetDuration(200).SetInterpolator(Ui.Overshoot)!.Start();
        _bg.SetStroke(Ui.Dp(Context!, m ? 4 : IsFocused ? 3 : 1), new Color(m ? _accent2 : IsFocused ? _accent : _border));
    }

    /// <summary>Size and dimming when not selected: the focus spotlight shrinks the other items in the selected row.</summary>
    public void SetRest(float sx, float sy, float alpha)
    {
        _restX = sx; _restY = sy; _restA = alpha;
        if (!IsFocused && !_lifted && !_showing)
            Animate()!.ScaleX(sx).ScaleY(sy).Alpha(alpha).SetDuration(220).SetInterpolator(Ui.Decel)!.Start();
    }

    bool _showing;

    /// <summary>Shows the selected look without taking focus (Customize preview).</summary>
    public void ShowFocus(bool f) { _showing = f; SetFocusedLook(f); }

    void SetFocusedLook(bool f)
    {
        if (_lifted) { if (f) SetMoving(true); return; }
        StopPulse();
        float zoom = Style switch { FocusStyle.Lift => 1.05f, FocusStyle.Tilt => 1.07f, _ => 1.1f };
        if (Style == FocusStyle.Tilt) SetCameraDistance(8000 * Resources!.DisplayMetrics!.Density);
        Animate()!.ScaleX(f ? zoom : _restX).ScaleY(f ? zoom : _restY).Alpha(f ? 1f : _restA).TranslationZ(f ? Ui.Dp(Context!, 16) : 0)
                  .TranslationY(f && Style == FocusStyle.Lift ? -Ui.Dp(Context!, 9) : 0).RotationY(f && Style == FocusStyle.Tilt ? 10f : 0f)
                  .SetDuration(f ? 260 : 180).SetInterpolator(f ? Ui.Overshoot : Ui.Decel)!.Start();
        _bg.SetStroke(Ui.Dp(Context!, f ? 3 : 1), new Color(f ? _accent : _border));
        _anim?.Cancel();
        if (!f) { _shine = -1f; _showing = false; Invalidate(); return; }
        if (Shine)
        {
            _anim = ValueAnimator.OfFloat(0f, 1f)!;
            _anim.SetDuration(750);
            _anim.StartDelay = 140;
            _anim.SetInterpolator(Ui.Decel);
            _anim.Update += (_, e) => { _shine = e.Animation.AnimatedFraction; Invalidate(); };
            _anim.AnimationEnd += (_, _) => { _shine = -1f; Invalidate(); };
            _anim.Start();
        }
        if (Breathe)
        {
            float lo = Ui.Dp(Context!, 16), hi = Ui.Dp(Context!, 26);
            _pulse = ValueAnimator.OfFloat(lo, hi)!;
            _pulse.SetDuration(1400);
            _pulse.StartDelay = 300;
            _pulse.RepeatCount = ValueAnimator.Infinite;
            _pulse.RepeatMode = ValueAnimatorRepeatMode.Reverse;
            _pulse.SetInterpolator(Ui.Smooth);
            _pulse.Update += (_, e) => TranslationZ = lo + (hi - lo) * e.Animation.AnimatedFraction;
            _pulse.Start();
        }
    }

    void StopPulse() { _pulse?.Cancel(); _pulse = null; }

    protected override void OnDetachedFromWindow() { StopPulse(); _anim?.Cancel(); base.OnDetachedFromWindow(); }

    protected override void DispatchDraw(Canvas canvas)
    {
        base.DispatchDraw(canvas);
        if (_shine < 0 || Width == 0) return;
        _shader ??= new LinearGradient(0, 0, Width * 0.35f, Height * 0.2f,
            new[] { 0x00FFFFFF, 0x48FFFFFF, 0x00FFFFFF }, null, Shader.TileMode.Clamp!);
        _m.SetTranslate(-Width * 0.35f + _shine * Width * 1.35f, 0);
        _shader.SetLocalMatrix(_m);
        _shinePaint.SetShader(_shader);
        canvas.DrawRect(0, 0, Width, Height, _shinePaint);
    }
}

/// <summary>"Last opened" panel on the Glass hero layout: press OK to reopen that app.</summary>
public sealed class LastOpenedCard : LinearLayout
{
    readonly GradientDrawable _bg = new();
    readonly TextView _caption, _name, _sub;
    int _accent;

    public LastOpenedCard(Context c) : base(c)
    {
        Orientation = Orientation.Vertical;
        Focusable = true; FocusableInTouchMode = true; Clickable = true;
        SetPadding(Ui.Dp(c, 18), Ui.Dp(c, 10), Ui.Dp(c, 22), Ui.Dp(c, 12));
        _bg.SetCornerRadius(Ui.Dp(c, 16));
        Background = _bg;
        _caption = Ui.Text(c, 13, "sans-serif"); _caption.Text = "Last opened";
        _name = Ui.Text(c, 30, "sans-serif-light");
        _sub = Ui.Text(c, 13, "sans-serif");
        _name.SetMaxLines(1); _name.Ellipsize = TextUtils.TruncateAt.End;
        _sub.SetMaxLines(1); _caption.SetMaxLines(1);
        AddView(_caption);
        AddView(_name, new LayoutParams(-2, -2) { TopMargin = Ui.Dp(c, 6) });
        AddView(_sub, new LayoutParams(-2, -2) { TopMargin = Ui.Dp(c, 6) });
        FocusChange += (_, a) =>
        {
            Animate()!.ScaleX(a.HasFocus ? 1.05f : 1f).ScaleY(a.HasFocus ? 1.05f : 1f).TranslationZ(a.HasFocus ? Ui.Dp(c, 12) : 0)
                      .SetDuration(220).SetInterpolator(a.HasFocus ? Ui.Overshoot : Ui.Decel)!.Start();
            _bg.SetStroke(Ui.Dp(c, a.HasFocus ? 2 : 0), new Color(_accent));
        };
    }

    public void Set(string? name, string? sub)
    {
        _name.Text = name ?? "Nothing yet";
        _sub.Text = name == null ? "Open an app and it shows here" : sub ?? "App on this TV";
    }

    public void Apply(TvTheme t)
    {
        _accent = t.Accent;
        _bg.SetColor(TvTheme.WithAlpha(t.Surface, Math.Min(255, ((t.Surface >> 24) & 0xFF) + 20)));
        _bg.SetStroke(Ui.Dp(Context!, IsFocused ? 2 : 0), new Color(t.Accent));
        _caption.SetTextColor(new Color(t.Muted));
        _name.SetTextColor(new Color(t.Heading));
        _sub.SetTextColor(new Color(t.Muted));
        Ui.Glow(this, t.Accent);
    }
}

/// <summary>Row scroller that never leaves a tile half cut on the left: when the selected tile would go off screen,
/// the row snaps so that tile lines up with the left edge (the last tiles snap to the end of the row).</summary>
public sealed class SnapScrollView : HorizontalScrollView
{
    readonly int _inset;

    public SnapScrollView(Context c) : base(c) { _inset = Ui.Dp(c, 18); }

    protected override int ComputeScrollDeltaToGetChildRectOnScreen(Rect? rect)
    {
        if (rect == null || ChildCount == 0 || Width == 0) return 0;
        int sx = ScrollX, w = Width;
        if (rect.Left - _inset >= sx && rect.Right + _inset <= sx + w) return 0;     // already fully on screen
        int max = Math.Max(0, GetChildAt(0)!.Width - w);
        int target = Math.Clamp(rect.Left - _inset, 0, max);
        return target - sx;
    }
}

/// <summary>Header button (Theme, Wallpaper, Customize, Back, Home).</summary>
public sealed class Pill : TextView
{
    readonly GradientDrawable _bg = new();
    int _accent, _accent2, _border, _text, _onAccent;
    readonly Paint _shine = new(PaintFlags.AntiAlias);
    readonly Android.Graphics.Path _clip = new();
    float _shineX = -1f;                   // 0..1 while a shine sweep runs
    Android.Animation.ValueAnimator? _sweep;
    readonly int _phase = Random.Shared.Next(0, 1800);   // buttons shine one after another, not all at once

    public Pill(Context c, string text) : base(c)
    {
        Text = text;
        Focusable = true; FocusableInTouchMode = true; Clickable = true;
        Typeface = Typeface.Create("sans-serif-medium", TypefaceStyle.Normal);
        SetTextSize(ComplexUnitType.Sp, 14);
        Gravity = GravityFlags.Center;
        SetPadding(Ui.Dp(c, 18), 0, Ui.Dp(c, 18), 0);
        _bg.SetCornerRadius(Ui.Dp(c, 20));
        Background = _bg;
        FocusChange += (_, a) =>
        {
            Animate()!.ScaleX(a.HasFocus ? 1.08f : 1f).ScaleY(a.HasFocus ? 1.08f : 1f).TranslationZ(a.HasFocus ? Ui.Dp(c, 8) : 0)
                      .SetDuration(200).SetInterpolator(a.HasFocus ? Ui.Overshoot : Ui.Decel)!.Start();
            Repaint();
        };
    }

    public void Apply(TvTheme t) { _accent = t.Accent; _accent2 = t.Accent2; _border = t.Border; _text = t.Text; _onAccent = t.Bg; Ui.Glow(this, t.Accent); Repaint(); }

    static bool Light(int c) => (((c >> 16) & 0xFF) * 299 + ((c >> 8) & 0xFF) * 587 + (c & 0xFF) * 114) / 1000 > 150;

    void Repaint()
    {
        if (Look.Buttons == 2)      // glass (the old look)
        {
            _bg.SetColors(null);
            _bg.SetColor(IsFocused ? _accent : TvTheme.WithAlpha(_border, 160));
            _bg.SetStroke(Ui.Dp(Context!, 1), new Color(IsFocused ? _accent : _border));
            SetTextColor(new Color(IsFocused ? _onAccent : _text));
            return;
        }
        // Solid: a full-colour accent gradient; the focused button gets a white ring.
        int a = IsFocused ? _accent : TvTheme.Mix(_accent, unchecked((int)0xFF000000), 0.18f);
        int b = IsFocused ? _accent2 : TvTheme.Mix(_accent2, unchecked((int)0xFF000000), 0.18f);
        _bg.SetOrientation(GradientDrawable.Orientation.LeftRight!);
        _bg.SetColors(new[] { a, b });
        _bg.SetStroke(Ui.Dp(Context!, IsFocused ? 2 : 0), new Color(unchecked((int)0xFFFFFFFF)));
        SetTextColor(new Color(Light(a) ? unchecked((int)0xFF14161C) : unchecked((int)0xFFFFFFFF)));
    }

    protected override void OnAttachedToWindow()
    {
        base.OnAttachedToWindow();
        if (Look.Buttons != 0) return;
        _sweep = Android.Animation.ValueAnimator.OfFloat(0f, 1f)!;
        _sweep.SetDuration(900);
        _sweep.StartDelay = 2600 + _phase;
        _sweep.RepeatCount = Android.Animation.ValueAnimator.Infinite;
        _sweep.SetInterpolator(Ui.Smooth);
        _sweep.Update += (_, e) => { _shineX = (float)e.Animation.AnimatedValue!; Invalidate(); };
        _sweep.AnimationRepeat += (_, _) => { _sweep!.Pause(); PostDelayed(() => _sweep?.Resume(), 3200 + _phase); };
        _sweep.Start();
    }

    protected override void OnDetachedFromWindow()
    {
        _sweep?.Cancel(); _sweep = null; _shineX = -1f;
        base.OnDetachedFromWindow();
    }

    protected override void OnDraw(Canvas canvas)
    {
        base.OnDraw(canvas);
        if (_shineX <= 0f || _shineX >= 1f || Width == 0) return;
        // A soft diagonal light band sweeping across the button.
        float w = Width, band = w * 0.35f, x = -band + (w + band * 2) * _shineX;
        _shine.SetShader(new LinearGradient(x - band, 0, x + band, Height,
            new[] { 0x00FFFFFF, 0x66FFFFFF, 0x00FFFFFF }, null, Shader.TileMode.Clamp!));
        _clip.Reset();
        _clip.AddRoundRect(new RectF(0, 0, w, Height), Height / 2f, Height / 2f, Android.Graphics.Path.Direction.Cw!);
        canvas.Save();
        canvas.ClipPath(_clip);
        canvas.DrawRect(0, 0, w, Height, _shine);
        canvas.Restore();
    }
}

/// <summary>One line on the Home settings screen: a label on the left, the current value on the right.</summary>
public sealed class SettingRow : LinearLayout
{
    readonly GradientDrawable _bg = new();
    readonly TextView _title, _hint, _value;
    int _accent, _border, _surface;

    public SettingRow(Context c, string title, string hint) : base(c)
    {
        Orientation = Orientation.Horizontal;
        SetGravity(GravityFlags.CenterVertical);
        Focusable = true; FocusableInTouchMode = true; Clickable = true;
        SetPadding(Ui.Dp(c, 24), Ui.Dp(c, 12), Ui.Dp(c, 24), Ui.Dp(c, 12));
        _bg.SetCornerRadius(Ui.Dp(c, 14));
        Background = _bg;

        var left = new LinearLayout(c) { Orientation = Orientation.Vertical };
        Hint = hint;
        _title = Ui.Text(c, 18, "sans-serif-medium"); _title.Text = title;
        _hint = Ui.Text(c, 13, "sans-serif"); _hint.Text = hint;
        _hint.SetMaxLines(1); _hint.Ellipsize = Android.Text.TextUtils.TruncateAt.End;
        if (hint.Length > 44) _hint.Visibility = ViewStates.Gone;   // long text goes under the preview
        left.AddView(_title);
        left.AddView(_hint, new LayoutParams(-2, -2) { TopMargin = Ui.Dp(c, 4) });
        AddView(left, new LayoutParams(0, -2, 1f));
        _value = Ui.Text(c, 16, "sans-serif-medium");
        AddView(_value, new LayoutParams(-2, -2) { MarginStart = Ui.Dp(c, 16) });

        FocusChange += (_, a) =>
        {
            Animate()!.ScaleX(a.HasFocus ? 1.03f : 1f).ScaleY(a.HasFocus ? 1.03f : 1f).TranslationZ(a.HasFocus ? Ui.Dp(c, 10) : 0)
                      .SetDuration(200).SetInterpolator(a.HasFocus ? Ui.Overshoot : Ui.Decel)!.Start();
            Repaint();
        };
    }

    public string Value { set => _value.Text = value; }
    /// <summary>The full description; long ones are shown under the Customize preview instead of in the row.</summary>
    public string Hint { get; }

    public void Apply(TvTheme t)
    {
        _accent = t.Accent; _border = t.Border; _surface = t.Surface;
        _title.SetTextColor(new Color(t.Heading));
        _hint.SetTextColor(new Color(t.Muted));
        _value.SetTextColor(new Color(t.Accent));
        Ui.Glow(this, t.Accent);
        Repaint();
    }

    void Repaint()
    {
        _bg.SetColor(_surface);
        _bg.SetStroke(Ui.Dp(Context!, IsFocused ? 3 : 1), new Color(IsFocused ? _accent : _border));
    }
}
