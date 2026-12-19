// Copyright (c) 2026 Rakesh Kumar <rakkarajput@gmail.com>. All rights reserved.
using Android.Content;
using Android.Graphics;
using Android.OS;
using Android.Views;
using Path = Android.Graphics.Path;

namespace RakeshTvLauncher;

/// <summary>
/// Live wallpaper behind the home screen, tuned for a 1 GB / 32-bit TV:
/// particles, rain and fireflies are drawn in a few batched DrawPoints/DrawLines calls, the rangoli,
/// aurora ribbons and ocean waves are pre-built Paths that are only moved each frame, shaders are
/// created once, and nothing is allocated per frame. Motion level decides the frame rate
/// (Off = still, Smooth = ~30 fps, Premium = 60 fps). Drawing stops while Home is hidden.
/// </summary>
public sealed class AmbientView : View
{
    const float FadeMs = 800f;
    const int Groups = 4, StarsPerGroup = 20, DustPerGroup = 12, RainGroups = 3, Drops = 30;

    TvTheme _theme;
    Ambient? _wallpaper;              // null = follow the theme
    TvTheme? _prevTheme;
    Ambient _prevEffect;
    long _fadeStart;
    bool _running;
    Motion _motion;

    readonly float _d;
    readonly int _seed;
    readonly long _t0 = SystemClock.UptimeMillis();
    readonly Paint _p = new(PaintFlags.AntiAlias | PaintFlags.Dither);
    readonly Paint _pts = new(PaintFlags.AntiAlias);
    readonly Paint _fill = new(PaintFlags.Dither);
    readonly Dictionary<int, Shader> _cache = new();
    readonly float[][] _starPts = new float[Groups][];
    readonly float[] _starSize = new float[Groups], _starSpeed = new float[Groups], _starPhase = new float[Groups];
    readonly float[][] _dustBase = new float[Groups][];    // x, y (0..1), speed, phase
    readonly float[][] _dustPts = new float[Groups][];
    readonly float[][] _rainBase = new float[RainGroups][]; // x, y phase, speed, length
    readonly float[][] _rainPts = new float[RainGroups][];
    readonly Path?[] _rings = new Path?[3];
    readonly Path?[] _ribbons = new Path?[3];
    readonly float[] _ribbonY = new float[3];
    readonly Path?[] _waves = new Path?[4];
    readonly Path?[] _ridges = new Path?[3];          // far, middle, near mountain silhouettes
    readonly float[] _cloud = new float[15];          // 5 clouds: x, y, speed
    // Scenic themes: sky (back) and mountains (front) are drawn once into pictures; only stars, clouds and aurora move.
    readonly Dictionary<int, (Bitmap Back, Bitmap Front)> _scenes = new();
    readonly Paint _bmp = new(PaintFlags.FilterBitmap);
    float _wavePeriod;
    static readonly int[] GlassColors = { 0, 0, unchecked((int)0xFF2C6E9B), unchecked((int)0xFF5B3E96), unchecked((int)0xFF1F8A84) };

    public AmbientView(Context c, TvTheme theme, Ambient? wallpaper, Motion motion) : base(c)
    {
        _theme = theme; _wallpaper = wallpaper; _motion = motion;
        _d = c.Resources!.DisplayMetrics!.Density;
        _pts.StrokeCap = Paint.Cap.Round;
        var r = new Random(11);
        for (int g = 0; g < Groups; g++)
        {
            _starSize[g] = (1.2f + g * 0.9f) * _d;
            _starSpeed[g] = 0.6f + g * 0.45f;
            _starPhase[g] = g * 1.7f;
            _starPts[g] = new float[StarsPerGroup * 2];
            _dustPts[g] = new float[DustPerGroup * 2];
            _dustBase[g] = new float[DustPerGroup * 4];
            for (int i = 0; i < DustPerGroup; i++)
            {
                _dustBase[g][i * 4] = (float)r.NextDouble();
                _dustBase[g][i * 4 + 1] = (float)r.NextDouble();
                _dustBase[g][i * 4 + 2] = 0.012f + (float)r.NextDouble() * 0.03f;
                _dustBase[g][i * 4 + 3] = (float)(r.NextDouble() * Math.PI * 2);
            }
        }
        for (int g = 0; g < RainGroups; g++)
        {
            _rainBase[g] = new float[Drops * 4];
            _rainPts[g] = new float[Drops * 4];
            for (int i = 0; i < Drops; i++)
            {
                _rainBase[g][i * 4] = (float)r.NextDouble();
                _rainBase[g][i * 4 + 1] = (float)r.NextDouble();
                _rainBase[g][i * 4 + 2] = 0.55f + g * 0.25f + (float)r.NextDouble() * 0.2f;   // screen heights per second
                _rainBase[g][i * 4 + 3] = (10 + g * 8 + (float)r.NextDouble() * 10) * _d;
            }
        }
        _seed = r.Next();
    }

    Ambient Effect => _wallpaper ?? _theme.Effect;

    public void SetTheme(TvTheme t)
    {
        if (t == _theme) return;
        BeginFade();
        _theme = t;
    }

    public void SetWallpaper(Ambient? w)
    {
        if (w == _wallpaper) return;
        BeginFade();
        _wallpaper = w;
    }

    public void SetMotion(Motion m)
    {
        if (m == _motion) return;
        _motion = m;
        if (_running) PostInvalidateOnAnimation();
    }

    void BeginFade()
    {
        _prevTheme = _theme; _prevEffect = Effect; _fadeStart = SystemClock.UptimeMillis();
        PostInvalidateOnAnimation();
    }

    public void Start() { if (_running) return; _running = true; PostInvalidateOnAnimation(); }
    public void Stop() => _running = false;

    /// <summary>Frees the GPU shaders while Home is hidden, so the app being opened gets the memory. Rebuilt on the next frame.</summary>
    public void ReleaseCaches()
    {
        foreach (var s in _cache.Values) s.Dispose();
        _cache.Clear();
        foreach (var (b, f) in _scenes.Values) { b.Recycle(); f.Recycle(); }
        _scenes.Clear();
    }

    /// <summary>Back = sky gradient with its glow (Milky Way / sun); Front = the three ridges on transparent.
    /// Keeps at most the two scenes needed for a cross-fade.</summary>
    (Bitmap Back, Bitmap Front) Scene(TvTheme th, Ambient effect, int key)
    {
        if (_scenes.TryGetValue(key, out var sc)) return sc;
        if (_scenes.Count >= 2) { foreach (var (b0, f0) in _scenes.Values) { b0.Recycle(); f0.Recycle(); } _scenes.Clear(); }
        int W = Width, H = Height;
        float s = Math.Min(1f, Look.SceneCap / W);      // soft gradients and hills look the same when upscaled
        int bw = Math.Max(1, (int)(W * s)), bh = Math.Max(1, (int)(H * s));
        var back = Bitmap.CreateBitmap(bw, bh, Bitmap.Config.Argb8888!)!;
        var front = Bitmap.CreateBitmap(bw, bh, Bitmap.Config.Argb8888!)!;
        using (var c = new Canvas(back))
        {
            c.Scale(s, s);
            using var g = new LinearGradient(0, 0, W * 0.3f, H, new[] { th.Bg, th.Bg2 }, null, Shader.TileMode.Clamp!);
            using var gp = new Paint(PaintFlags.Dither);
            gp.SetShader(g);
            c.DrawRect(0, 0, W, H, gp);
            if (effect == Ambient.Peaks)
            {
                c.Save(); c.Translate(W * 0.58f, H * 0.28f); c.Rotate(-22f); c.Scale(3.6f, 0.55f);
                Orb(c, key + 1, th.Accent2, 0, 0, H * 0.3f, 60);
                c.Restore();
            }
            else if (effect == Ambient.Alpine) Orb(c, key + 1, th.Accent, W * 0.78f, H * 0.42f, H * 0.5f, 70);
            else if (effect == Ambient.Dusk)
            {
                Orb(c, key + 1, th.Accent2, W * 0.62f, H * 0.5f, H * 0.55f, 150);
                _p.Color = new Color(TvTheme.WithAlpha(th.Accent2, 230));
                c.DrawCircle(W * 0.62f, H * 0.5f, H * 0.07f, _p);
            }
        }
        using (var c = new Canvas(front))
        {
            c.Scale(s, s);
            if (effect == Ambient.Peaks) DrawRidges(c, th, 0, 1f, TvTheme.Mix(th.Bg2, Black, 0.25f), TvTheme.Mix(th.Bg, Black, 0.35f), TvTheme.Mix(th.Bg, Black, 0.7f), TvTheme.WithAlpha(th.Accent2, 70));
            else if (effect == Ambient.Alpine) DrawRidges(c, th, 0, 1f, TvTheme.Mix(th.Bg2, th.Bg, 0.45f), TvTheme.Mix(th.Bg, Black, 0.3f), TvTheme.Mix(th.Bg, Black, 0.62f), TvTheme.WithAlpha(unchecked((int)0xFFFFFFFF), 150));
            else if (effect == Ambient.Dusk) DrawRidges(c, th, 0, 1f, TvTheme.Mix(th.Bg2, th.Bg, 0.35f), TvTheme.Mix(th.Bg, Black, 0.25f), TvTheme.Mix(th.Bg, Black, 0.6f), TvTheme.WithAlpha(th.Accent, 90));
            else DrawRidges(c, th, 0, 1f, TvTheme.Mix(th.Bg2, Black, 0.2f), TvTheme.Mix(th.Bg, Black, 0.4f), 0, 0);
        }
        if (_cache.Remove(key + 1, out var used)) used.Dispose();   // the glow shader was only needed for the picture
        sc = (back, front);
        _scenes[key] = sc;
        return sc;
    }

    readonly RectF _dst = new();

    void Picture(Canvas c, Bitmap b, float a)
    {
        _bmp.Alpha = (int)(255 * a);
        _dst.Set(0, 0, Width, Height);
        c.DrawBitmap(b, null, _dst, _bmp);
    }

    protected override void OnSizeChanged(int w, int h, int oldw, int oldh)
    {
        base.OnSizeChanged(w, h, oldw, oldh);
        ReleaseCaches();
        var r = new Random(_seed);
        for (int g = 0; g < Groups; g++)
            for (int i = 0; i < StarsPerGroup; i++)
            {
                _starPts[g][i * 2] = (float)r.NextDouble() * w;
                _starPts[g][i * 2 + 1] = (float)r.NextDouble() * h * 0.92f;
            }

        var m = new Matrix();
        for (int k = 0; k < 3; k++)
        {
            int n = 12 + k * 6;
            float rad = h * (0.07f + k * 0.07f), len = rad * 0.6f, wid = rad * 0.26f;
            var path = new Path();
            for (int j = 0; j < n; j++)
            {
                var petal = new Path();
                petal.AddOval(new RectF(-wid / 2, -rad - len / 2, wid / 2, -rad + len / 2), Path.Direction.Cw!);
                m.SetRotate(360f * j / n);
                petal.Transform(m);
                path.AddPath(petal);
            }
            _rings[k]?.Dispose();
            _rings[k] = path;
        }

        // Aurora ribbons: a wavy band across the top of the screen.
        for (int k = 0; k < 3; k++)
        {
            int n = 8;
            float baseY = h * (0.14f + 0.1f * k), amp = h * 0.06f, thick = h * (0.17f - 0.03f * k);
            float x0 = -w * 0.15f, x1 = w * 1.15f, step = (x1 - x0) / n;
            var p = new Path();
            p.MoveTo(x0, baseY);
            for (int i = 1; i <= n; i++)
            {
                float x = x0 + i * step;
                p.QuadTo(x - step / 2, baseY + amp * 1.5f * MathF.Sin((i - 0.5f) * 1.3f + k), x, baseY + amp * MathF.Sin(i * 1.3f + k));
            }
            for (int i = n; i >= 0; i--)
                p.LineTo(x0 + i * step, baseY + thick + amp * 0.6f * MathF.Sin(i * 1.1f + k * 2));
            p.Close();
            _ribbons[k]?.Dispose();
            _ribbons[k] = p;
            _ribbonY[k] = baseY;
        }

        // Ocean waves: each path covers the screen plus one period, so sliding it left by up to a period loops seamlessly.
        _wavePeriod = w * 0.5f;
        for (int k = 0; k < 4; k++)
        {
            float baseY = h * (0.6f + k * 0.085f), amp = h * (0.022f + k * 0.006f);
            var p = new Path();
            p.MoveTo(0, h);
            int pts = (int)((w + _wavePeriod) / (_wavePeriod / 16)) + 1;
            for (int i = 0; i <= pts; i++)
            {
                float x = i * _wavePeriod / 16;
                p.LineTo(x, baseY + amp * MathF.Sin(x / _wavePeriod * MathF.PI * 2 + k * 1.1f));
            }
            p.LineTo(w + _wavePeriod, h);
            p.Close();
            _waves[k]?.Dispose();
            _waves[k] = p;
        }

        // Mountain ridges by midpoint displacement: built once, only slid a little each frame.
        var rr = new Random(_seed + 7);
        float margin = w * 0.06f;
        for (int k = 0; k < 3; k++)
        {
            const int N = 64;
            var v = new float[N + 1];
            v[0] = (float)rr.NextDouble(); v[N] = (float)rr.NextDouble();
            float rough = 1f;
            for (int step = N; step > 1; step /= 2, rough *= 0.55f)
                for (int i = step / 2; i < N; i += step)
                    v[i] = (v[i - step / 2] + v[i + step / 2]) / 2 + ((float)rr.NextDouble() - 0.5f) * rough;
            float baseY = h * (0.6f + k * 0.08f), height = h * (0.26f - k * 0.06f);
            var p = new Path();
            p.MoveTo(-margin, h);
            for (int i = 0; i <= N; i++)
                p.LineTo(-margin + (w + margin * 2) * i / N, baseY - height * Math.Clamp(v[i], 0f, 1.2f));
            p.LineTo(w + margin, h);
            p.Close();
            _ridges[k]?.Dispose();
            _ridges[k] = p;
        }
        for (int i = 0; i < 5; i++)
        {
            _cloud[i * 3] = (float)rr.NextDouble();
            _cloud[i * 3 + 1] = 0.08f + (float)rr.NextDouble() * 0.3f;
            _cloud[i * 3 + 2] = 0.5f + (float)rr.NextDouble();
        }
    }

    protected override void OnDraw(Canvas c)
    {
        if (Width == 0) return;
        long now = SystemClock.UptimeMillis();
        float t = (now - _t0) / 1000f;
        float f = 1f;
        if (_prevTheme != null)
        {
            f = Math.Min(1f, (now - _fadeStart) / FadeMs);
            f = f * f * (3 - 2 * f);
            Draw(c, _prevTheme, _prevEffect, t, 1f);
            if (f >= 1f) _prevTheme = null;
        }
        Draw(c, _theme, Effect, t, f);
        if (_prevTheme != null) PostInvalidateOnAnimation();                 // cross-fade: full frame rate
        else if (!_running || _motion == Motion.Off) { }                      // still picture
        else if (_motion == Motion.Premium || Look.Quality == 2) PostInvalidateOnAnimation();      // 60 fps (Premium motion or Ultra quality)
        else PostInvalidateDelayed(32);                                       // ~30 fps keeps the UI thread free
    }

    void Draw(Canvas c, TvTheme th, Ambient effect, float t, float a)
    {
        int W = Width, H = Height, key = th.Index * 1000 + (int)effect * 100;
        bool scenic = effect is Ambient.Peaks or Ambient.Alpine or Ambient.Dusk or Ambient.AuroraLake;
        if (scenic) goto Effects;      // the stored scene picture already holds the sky
        if (!_cache.TryGetValue(th.Index * 1000 + 999, out var bg))
            _cache[th.Index * 1000 + 999] = bg = new LinearGradient(0, 0, W * 0.6f, H, new[] { th.Bg, th.Bg2 }, null, Shader.TileMode.Clamp!);
        _fill.SetShader(bg);
        _fill.Alpha = (int)(255 * a);
        c.DrawRect(0, 0, W, H, _fill);
        _fill.SetShader(null);

        Effects:
        switch (effect)
        {
            case Ambient.Mist:
                for (int i = 0; i < 4; i++)
                {
                    float cx = W * (0.15f + 0.24f * i) + MathF.Sin(t * 0.07f + i * 1.3f) * W * 0.07f;
                    float cy = H * (i % 2 == 0 ? 0.25f : 0.78f) + MathF.Cos(t * 0.05f + i) * H * 0.06f;
                    Orb(c, key + 1 + i, i % 2 == 0 ? th.Accent2 : th.Accent, cx, cy, H * 0.42f, (int)(70 * a));
                }
                _p.SetStyle(Paint.Style.Stroke!); _p.StrokeWidth = 1f * _d;
                _p.Color = new Color(TvTheme.WithAlpha(th.Accent, (int)(32 * a)));
                for (int i = 0; i < 6; i++)
                {
                    float y = H * (0.12f + i * 0.15f);
                    c.DrawLine(0, y, W, y + MathF.Sin(t * 0.3f + i) * 24 * _d, _p);
                }
                _p.SetStyle(Paint.Style.Fill!);
                break;

            case Ambient.Stars:
                Orb(c, key + 1, th.Accent, W * 0.85f + MathF.Sin(t * 0.06f) * W * 0.05f, H * 0.1f, H * 0.55f, (int)(55 * a));
                Orb(c, key + 2, th.Accent2, W * 0.1f, H * 0.95f + MathF.Cos(t * 0.05f) * H * 0.05f, H * 0.45f, (int)(35 * a));
                DrawStars(c, th.Text, t, a);
                float ph = t % 9f / 9f;
                if (ph < 0.1f)
                {
                    float p = ph / 0.1f, sx = W * (0.25f + 0.5f * p), sy = H * (0.08f + 0.22f * p);
                    _p.SetStyle(Paint.Style.Stroke!); _p.StrokeWidth = 1.6f * _d;
                    _p.Color = new Color(TvTheme.WithAlpha(th.Accent2, (int)(200 * (1 - p) * a)));
                    c.DrawLine(sx, sy, sx - 70 * _d, sy - 30 * _d, _p);
                    _p.SetStyle(Paint.Style.Fill!);
                }
                break;

            case Ambient.Spotlight:
                Orb(c, key + 1, th.Accent, W * (0.5f + 0.42f * MathF.Sin(t * 0.12f)), H * 0.05f, H * 0.95f, (int)(60 * a));
                Orb(c, key + 2, th.Accent2, W * (0.5f - 0.35f * MathF.Sin(t * 0.09f)), H * 1.05f, H * 0.6f, (int)(28 * a));
                DrawDust(c, t, th.Accent2, th.Accent2, 75 * a, 0.9f);
                Vignette(c, key + 50, a);
                break;

            case Ambient.Orbs:
                for (int i = 0; i < 5; i++)
                {
                    int col = i == 0 ? th.Accent : i == 1 ? th.Accent2 : GlassColors[i];
                    float cx = W * (0.5f + 0.4f * MathF.Sin(t * 0.045f * (i + 1) + i * 1.7f));
                    float cy = H * (0.5f + 0.38f * MathF.Cos(t * 0.038f * (i + 2) + i));
                    Orb(c, key + 1 + i, col, cx, cy, H * (0.34f + 0.05f * i), (int)(110 * a));
                }
                break;

            case Ambient.Rangoli:
                Orb(c, key + 1, th.Accent2, W * 0.9f, H * 0.86f, H * 0.5f, (int)(60 * a));
                Orb(c, key + 2, th.Accent, W * 0.05f, H * 0.1f, H * 0.4f, (int)(30 * a));
                _p.SetStyle(Paint.Style.Stroke!); _p.StrokeWidth = 1.6f * _d;
                c.Save(); c.Translate(W * 0.9f, H * 0.86f);
                for (int k = 0; k < 3; k++)
                {
                    var ring = _rings[k];
                    if (ring == null) continue;
                    _p.Color = new Color(TvTheme.WithAlpha(k == 1 ? th.Accent2 : k == 0 ? th.Heading : th.Accent, (int)(85 * a)));
                    c.Save(); c.Rotate(t * (k % 2 == 0 ? 6f : -4f));
                    c.DrawPath(ring, _p);
                    c.Restore();
                }
                _p.SetStyle(Paint.Style.Fill!);
                _p.Color = new Color(TvTheme.WithAlpha(th.Accent, (int)(110 * a)));
                c.DrawCircle(0, 0, H * 0.025f * (1f + 0.15f * MathF.Sin(t * 1.5f)), _p);
                c.Restore();
                DrawDust(c, t, th.Accent, th.Accent2, 150 * a, 1.2f);
                break;

            case Ambient.Aurora:
                DrawStars(c, th.Text, t, a * 0.6f);
                DrawAurora(c, th, key, t, a);
                break;

            case Ambient.Waves:
                Orb(c, key + 1, th.Accent2, W * 0.8f, H * 0.18f, H * 0.35f, (int)(55 * a));
                _p.Color = new Color(TvTheme.WithAlpha(th.Heading, (int)(200 * a)));
                c.DrawCircle(W * 0.8f, H * 0.18f, H * 0.045f, _p);                                  // moon
                DrawDust(c, t, th.Text, th.Accent2, 40 * a, 0.7f);
                for (int k = 0; k < 4; k++)
                {
                    var wave = _waves[k];
                    if (wave == null) continue;
                    float shift = (t * (0.035f + k * 0.018f) * _wavePeriod) % _wavePeriod;
                    _p.Color = new Color(TvTheme.WithAlpha(k % 2 == 0 ? th.Accent2 : th.Accent, (int)((40 + k * 18) * a)));
                    c.Save(); c.Translate(-shift, 0);
                    c.DrawPath(wave, _p);
                    c.Restore();
                }
                break;

            case Ambient.Rain:
                Orb(c, key + 1, th.Accent, W * 0.2f, H * 0.2f, H * 0.6f, (int)(40 * a));
                Orb(c, key + 2, th.Accent2, W * 0.85f, H * 0.75f, H * 0.5f, (int)(30 * a));
                for (int g = 0; g < RainGroups; g++)
                {
                    var b = _rainBase[g]; var p = _rainPts[g];
                    for (int i = 0; i < Drops; i++)
                    {
                        float len = b[i * 4 + 3];
                        float y = ((b[i * 4 + 1] + t * b[i * 4 + 2]) % 1f) * (H + len * 2) - len;
                        float x = b[i * 4] * W * 1.2f - W * 0.1f - y * 0.18f;
                        p[i * 4] = x; p[i * 4 + 1] = y; p[i * 4 + 2] = x - len * 0.18f; p[i * 4 + 3] = y + len;
                    }
                    _pts.StrokeWidth = (0.8f + g * 0.45f) * _d;
                    _pts.Color = new Color(TvTheme.WithAlpha(th.Accent2, (int)((50 + g * 30) * a)));
                    c.DrawLines(p, _pts);
                }
                float lt = t % 14f;                                                   // soft lightning every 14 s
                float flash = lt < 0.15f ? 1 - lt / 0.15f : lt is > 0.3f and < 0.42f ? 0.5f * (1 - (lt - 0.3f) / 0.12f) : 0f;
                if (flash > 0) c.DrawColor(new Color(TvTheme.WithAlpha(unchecked((int)0xFFFFFFFF), (int)(38 * flash * a))));
                break;

            case Ambient.Fireflies:
                Orb(c, key + 1, th.Accent, W * 0.5f, H * 1.1f, H * 0.8f, (int)(70 * a));
                for (int g = 0; g < Groups; g++)
                {
                    var b = _dustBase[g]; var p = _dustPts[g];
                    for (int i = 0; i < DustPerGroup; i++)
                    {
                        float spd = b[i * 4 + 2] * 20, ph2 = b[i * 4 + 3];
                        p[i * 2] = b[i * 4] * W + MathF.Sin(t * 0.3f * spd + ph2) * W * 0.04f;
                        p[i * 2 + 1] = (0.25f + b[i * 4 + 1] * 0.7f) * H + MathF.Cos(t * 0.25f * spd + ph2 * 1.3f) * H * 0.05f;
                    }
                    float tw = 0.25f + 0.75f * MathF.Abs(MathF.Sin(t * (0.7f + g * 0.3f) + g * 2.1f));
                    int col = g % 2 == 0 ? th.Accent2 : th.Accent;
                    _pts.StrokeWidth = 9f * _d;                                       // soft glow
                    _pts.Color = new Color(TvTheme.WithAlpha(col, (int)(40 * tw * a)));
                    c.DrawPoints(p, _pts);
                    _pts.StrokeWidth = 2.6f * _d;                                     // bright core
                    _pts.Color = new Color(TvTheme.WithAlpha(col, (int)(230 * tw * a)));
                    c.DrawPoints(p, _pts);
                }
                break;

            case Ambient.Peaks:                                            // night sky, Milky Way, dark peaks
            {
                var (back, front) = Scene(th, effect, key);
                Picture(c, back, a);
                DrawStars(c, th.Text, t, a);
                Picture(c, front, a);
                break;
            }

            case Ambient.Alpine:                                           // evening sky, drifting clouds, snow-lit ridges
            {
                var (back, front) = Scene(th, effect, key);
                Picture(c, back, a);
                for (int i = 0; i < 5; i++)
                {
                    float x = ((_cloud[i * 3] + t * 0.004f * _cloud[i * 3 + 2]) % 1.3f - 0.15f) * W;
                    Cloud(c, key + 10, unchecked((int)0xFFFFFFFF), x, _cloud[i * 3 + 1] * H, H * 0.09f, (int)(90 * a));
                }
                Picture(c, front, a);
                break;
            }

            case Ambient.Dusk:                                             // sunset behind violet mountains
            {
                var (back, front) = Scene(th, effect, key);
                Picture(c, back, a);
                DrawStars(c, th.Text, t, a * 0.45f);
                Picture(c, front, a);
                break;
            }

            case Ambient.AuroraLake:                                       // aurora over mountains, mirrored in a lake
            {
                var (back, front) = Scene(th, effect, key);
                Picture(c, back, a);
                DrawStars(c, th.Text, t, a * 0.7f);
                DrawAurora(c, th, key, t, a);
                Picture(c, front, a);
                float horizon = H * 0.7f;
                c.Save();
                c.ClipRect(0, horizon, W, H);
                _p.Color = new Color(TvTheme.WithAlpha(TvTheme.Mix(th.Bg, Black, 0.3f), (int)(240 * a)));
                c.DrawRect(0, horizon, W, H, _p);
                c.Scale(1f, -1f, 0, horizon);
                DrawAurora(c, th, key, t, a * 0.35f);
                c.Restore();
                _p.SetStyle(Paint.Style.Stroke!); _p.StrokeWidth = 1f * _d;
                _p.Color = new Color(TvTheme.WithAlpha(th.Accent, (int)(40 * a)));
                for (int i = 0; i < 5; i++)
                {
                    float y = horizon + (H - horizon) * (0.15f + i * 0.17f), sx = W * (0.2f + 0.12f * MathF.Sin(t * 0.3f + i));
                    c.DrawLine(sx, y, sx + W * 0.25f, y, _p);
                }
                _p.SetStyle(Paint.Style.Fill!);
                break;
            }
        }
    }

    const int Black = unchecked((int)0xFF000000);

    void DrawRidges(Canvas c, TvTheme th, float t, float a, int far, int mid, int near, int rim)
    {
        int W = Width;
        for (int k = 0; k < 3; k++)
        {
            var ridge = _ridges[k];
            int col = k == 0 ? far : k == 1 ? mid : near;
            if (ridge == null || col == 0) continue;
            c.Save();
            c.Translate(MathF.Sin(t * 0.03f + k) * W * 0.006f * (k + 1), 0);
            _p.Color = new Color(TvTheme.WithAlpha(col, (int)(255 * a)));
            c.DrawPath(ridge, _p);
            if (k == 0 && rim != 0)                                      // light catching the far peaks
            {
                _p.SetStyle(Paint.Style.Stroke!); _p.StrokeWidth = 1.6f * _d;
                _p.Color = new Color(TvTheme.WithAlpha(rim, (int)(((rim >> 24) & 0xFF) * a)));
                c.DrawPath(ridge, _p);
                _p.SetStyle(Paint.Style.Fill!);
            }
            c.Restore();
        }
    }

    void DrawAurora(Canvas c, TvTheme th, int key, float t, float a)
    {
        int W = Width, H = Height;
        for (int k = 0; k < 3; k++)
        {
            var rib = _ribbons[k];
            if (rib == null) continue;
            if (!_cache.TryGetValue(key + 10 + k, out var s))
                _cache[key + 10 + k] = s = new LinearGradient(0, _ribbonY[k] - H * 0.08f, 0, _ribbonY[k] + H * 0.24f,
                    new[] { TvTheme.WithAlpha(k == 1 ? th.Accent2 : th.Accent, 0), TvTheme.WithAlpha(k == 1 ? th.Accent2 : th.Accent, 200),
                            TvTheme.WithAlpha(k == 1 ? th.Accent : th.Accent2, 90), TvTheme.WithAlpha(th.Accent2, 0) },
                    new[] { 0f, 0.3f, 0.65f, 1f }, Shader.TileMode.Clamp!);
            c.Save();
            c.Translate(MathF.Sin(t * 0.05f + k * 2f) * W * 0.06f, MathF.Sin(t * 0.08f + k) * H * 0.015f);
            c.Scale(1f, 1f + 0.12f * MathF.Sin(t * 0.25f + k), 0, _ribbonY[k]);
            _p.SetShader(s);
            _p.Alpha = (int)((140 + 70 * MathF.Sin(t * 0.4f + k * 1.7f)) * a);
            c.DrawPath(rib, _p);
            c.Restore();
        }
        _p.SetShader(null); _p.Alpha = 255;
    }

    void Cloud(Canvas c, int key, int color, float cx, float cy, float r, int alpha)
    {
        c.Save(); c.Translate(cx, cy); c.Scale(2.6f, 1f);
        Orb(c, key, color, 0, 0, r, alpha);
        c.Translate(r * 0.6f, -r * 0.25f);
        Orb(c, key, color, 0, 0, r * 0.8f, alpha);
        c.Restore();
    }

    void DrawStars(Canvas c, int color, float t, float a)
    {
        for (int g = 0; g < Groups; g++)
        {
            float tw = 0.2f + 0.8f * MathF.Abs(MathF.Sin(t * _starSpeed[g] + _starPhase[g]));
            _pts.StrokeWidth = _starSize[g];
            _pts.Color = new Color(TvTheme.WithAlpha(color, (int)(220 * tw * a)));
            c.DrawPoints(_starPts[g], _pts);
        }
    }

    void DrawDust(Canvas c, float t, int colA, int colB, float alpha, float sizeMul)
    {
        int W = Width, H = Height;
        for (int g = 0; g < Groups; g++)
        {
            var b = _dustBase[g]; var p = _dustPts[g];
            for (int i = 0; i < DustPerGroup; i++)
            {
                float y = ((b[i * 4 + 1] - t * b[i * 4 + 2]) % 1f + 1f) % 1f;
                p[i * 2] = b[i * 4] * W + MathF.Sin(t * 0.4f + b[i * 4 + 3]) * 10 * _d;
                p[i * 2 + 1] = y * H;
            }
            float tw = 0.35f + 0.65f * MathF.Abs(MathF.Sin(t * 1.2f + g * 1.9f));
            _pts.StrokeWidth = (1.6f + g * 1.1f) * _d * sizeMul;
            _pts.Color = new Color(TvTheme.WithAlpha(g % 2 == 0 ? colA : colB, (int)(alpha * tw)));
            c.DrawPoints(p, _pts);
        }
    }

    void Vignette(Canvas c, int key, float a)
    {
        int W = Width, H = Height;
        if (!_cache.TryGetValue(key, out var vig))
            _cache[key] = vig = new RadialGradient(W / 2f, H / 2f, W * 0.75f,
                new[] { 0, unchecked((int)0x90000000) }, new[] { 0.55f, 1f }, Shader.TileMode.Clamp!);
        _fill.SetShader(vig);
        _fill.Alpha = (int)(255 * a);
        c.DrawRect(0, 0, W, H, _fill);
        _fill.SetShader(null);
    }

    void Orb(Canvas c, int key, int color, float cx, float cy, float radius, int alpha)
    {
        if (!_cache.TryGetValue(key, out var s))
            _cache[key] = s = new RadialGradient(0, 0, radius,
                new[] { TvTheme.WithAlpha(color, 255), TvTheme.WithAlpha(color, 90), TvTheme.WithAlpha(color, 0) },
                new[] { 0f, 0.45f, 1f }, Shader.TileMode.Clamp!);
        _p.SetShader(s); _p.Alpha = alpha;
        c.Save(); c.Translate(cx, cy);
        c.DrawCircle(0, 0, radius, _p);
        c.Restore();
        _p.SetShader(null); _p.Alpha = 255;
    }
}
