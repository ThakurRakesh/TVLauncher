// Copyright (c) 2026 Rakesh Kumar <rakkarajput@gmail.com>. All rights reserved.
using Android.Animation;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Content.Res;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Media.TV;
using Android.OS;
using Android.Runtime;
using Android.Util;
using Android.Views;
using Android.Views.Animations;
using Android.Widget;
using Settings = Android.Provider.Settings;
using Orientation = Android.Widget.Orientation;

namespace RakeshTvLauncher;

/// <summary>One row on Home. Each row keeps its own saved order and hidden list.</summary>
sealed record RowDef(string Id, string Title, int W, int H, string[] DefaultOrder, string[] DefaultHidden);

[Activity(Label = "TV Home", MainLauncher = true, Exported = true, LaunchMode = LaunchMode.SingleTask,
          StateNotNeeded = true, ClearTaskOnLaunch = true, ScreenOrientation = ScreenOrientation.Landscape,
          Theme = "@style/HomeTheme",
          ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.Keyboard |
                                 ConfigChanges.KeyboardHidden | ConfigChanges.Navigation | ConfigChanges.UiMode |
                                 ConfigChanges.ScreenLayout | ConfigChanges.Density)]
[IntentFilter(new[] { Intent.ActionMain }, Categories = new[] { Intent.CategoryHome, Intent.CategoryDefault })]
[IntentFilter(new[] { Intent.ActionMain }, Categories = new[] { "android.intent.category.LEANBACK_LAUNCHER" })]
public partial class MainActivity : Activity
{
    const string Tag = "TvHome", PlusId = "+", LiveTv = "com.realtek.tv";
    const string StockHome = "com.google.android.tvlauncher";

    static readonly RowDef[] Rows =
    {
        new("apps", "Apps", 176, 99,
            new[] { "com.google.android.youtube.tv", "in.startv.hotstar", "com.companyname.zqvideoplayer", LiveTv, "com.rtk.mediabrowser", "com.alphainventor.filemanager", "com.android.vending" },
            new[] { "com.factory.factoryautomation", "com.realtek.factorymenu", "com.rtk.engmenu", "com.hk.factorymenu" }),
        new("inputs", "TV & inputs", 150, 72, Array.Empty<string>(), Array.Empty<string>()),
        new("connect", "Cast & settings", 150, 72, new[] { "cast", "wifi", "bluetooth", "settings" }, Array.Empty<string>()),
    };

    FrameLayout _root = null!;
    AmbientView _ambient = null!;
    ScrollView _scroll = null!;
    LinearLayout _rows = null!;
    ProgressBar _loader = null!;
    TextView _greet = null!, _date = null!, _clock = null!, _sec = null!;
    AnalogClock? _analog;
    readonly List<Pill> _pills = new();
    readonly List<Tile> _tiles = new();
    readonly Dictionary<string, TextView> _titles = new();
    readonly Handler _handler = new(Looper.MainLooper!);
    readonly int[] _loc = new int[2];
    Dictionary<string, List<AppEntry>> _all = new();
    Pill _themeBtn = null!, _wallBtn = null!;
    PackageReceiver? _receiver;
    ValueAnimator? _themeAnim;
    TvTheme _shown = TvTheme.All[1];
    int _themeIndex, _loadGen, _layoutVersion;
    Motion _motion;
    HomeLayout _layout;
    LastOpenedCard? _lastCard;
    WeatherCard? _weather;
    readonly List<TextView> _arrows = new();
    string? _focusRow;
    bool _firstBuild = true;

    /// <summary>Apps shown on a fresh Home; every other app starts hidden and can be shown from the + tile.</summary>
    static readonly HashSet<string> DefaultShownApps = new()
    {
        "com.google.android.youtube.tv", "in.startv.hotstar", "com.companyname.zqvideoplayer", LiveTv,
        "com.rtk.mediabrowser", "com.alphainventor.filemanager", "com.android.vending",
    };

    string _lookSig = "";
    LinearLayout? _spotStrip;

    TvTheme Theme => Look.Tint(TvTheme.All[_themeIndex]);
    ISharedPreferences Store => HomePrefs.Get(this);

    protected override void AttachBaseContext(Context? @base) => base.AttachBaseContext(@base == null ? null : Ui.FitScreen(@base));

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        AndroidEnvironment.UnhandledExceptionRaiser += (_, e) => { Log.Error(Tag, e.Exception.ToString()); e.Handled = true; };
        Window!.SetFormat(Format.Rgba8888);   // full 8-bit colour: smooth gradients, no banding

        HomePrefs.ApplyV13Defaults(this);
        Look.Load(this);
        ClockPrefs.Load(this);
        Resolution.Apply(this);
        _lookSig = Look.Signature + ClockPrefs.Signature;
        _themeIndex = HomePrefs.ThemeIndex(this);
        _motion = HomePrefs.GetMotion(this);
        _layoutVersion = HomePrefs.LayoutVersion(this);
        _layout = HomePrefs.GetLayout(this);
        _shown = Theme;
        ApplyMotionFlags();

        _root = new FrameLayout(this);
        _ambient = new AmbientView(this, Theme, HomePrefs.GetWallpaper(this), _motion) { ScaleX = 1.06f, ScaleY = 1.06f };   // oversized for parallax
        _root.AddView(_ambient, new FrameLayout.LayoutParams(-1, -1));

        _scroll = new ScrollView(this) { VerticalScrollBarEnabled = false, FillViewport = true, OverScrollMode = OverScrollMode.Never };
        NoClip(_scroll);
        var content = new LinearLayout(this) { Orientation = Orientation.Vertical };
        content.SetPadding(Dp(48), Dp(18), Dp(48), Dp(12));
        NoClip(content);
        content.AddView(_layout == HomeLayout.Hero ? BuildHeroHeader() : BuildHeader());
        _rows = new LinearLayout(this) { Orientation = Orientation.Vertical };
        NoClip(_rows);
        // Glass hero leaves a band of open sky between the clock and the rows so the scenery shows.
        content.AddView(_rows, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(_layout == HomeLayout.Hero ? 14 : 4) });
        _scroll.AddView(content, new FrameLayout.LayoutParams(-1, -2));
        _root.AddView(_scroll, new FrameLayout.LayoutParams(-1, -1));

        _loader = new ProgressBar(this) { Indeterminate = true };
        _root.AddView(_loader, new FrameLayout.LayoutParams(Dp(52), Dp(52), GravityFlags.Center));

        SetContentView(_root);
        _root.ViewTreeObserver!.GlobalFocusChange += (_, e) => OnFocusMoved(e.NewFocus);
        ApplyColors(Theme);
        LoadAsync();
        ShowCopyrightIfNeeded();   // first launch: the copyright notice covers Home until Accept

        _receiver = new PackageReceiver(() => RunOnUiThread(LoadAsync));
        var filter = new IntentFilter();
        filter.AddAction(Intent.ActionPackageAdded); filter.AddAction(Intent.ActionPackageRemoved); filter.AddAction(Intent.ActionPackageChanged);
        filter.AddDataScheme("package");
        RegisterReceiver(_receiver, filter);
    }

    protected override void OnResume()
    {
        base.OnResume();
        Look.Load(this);
        ClockPrefs.Load(this);
        if (HomePrefs.GetLayout(this) != _layout || Look.Signature + ClockPrefs.Signature != _lookSig) { Recreate(); return; }   // layout, font or sizes changed in Customize
        SyncSettings();          // picks up changes made on the Home settings screen
        var last = HomePrefs.LastOpened(this);
        _lastCard?.Set(last.Label, last.Sub);
        _ambient.Start();
        _analog?.Start();
        _weather?.Start();
        RefreshWeather(false);
        WelcomeOnce();
        OpenCustomizeIfAsked(Intent);
        UpdateClock(false);
        ScheduleTick();
    }

    protected override void OnPause()
    {
        _ambient.Stop();
        _analog?.Stop();
        _weather?.Stop();
        _handler.RemoveCallbacksAndMessages(null);
        base.OnPause();
    }

    protected override void OnStop()
    {
        _ambient.ReleaseCaches();   // give the app that is opening as much memory as possible
        base.OnStop();
    }

    public override void OnTrimMemory([GeneratedEnum] TrimMemory level)
    {
        base.OnTrimMemory(level);
        if (level >= TrimMemory.UiHidden)
        {
            _ambient.ReleaseCaches();
            GC.Collect();
        }
    }

    protected override void OnDestroy()
    {
        if (_receiver != null) { try { UnregisterReceiver(_receiver); } catch { } }
        base.OnDestroy();
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        Intent = intent;
        _scroll.SmoothScrollTo(0, 0);
        _tiles.FirstOrDefault()?.RequestFocus();
    }

    // This is the Home screen: there is no previous screen to go back to.
    public override void OnBackPressed() { }

    void SyncSettings()
    {
        int theme = HomePrefs.ThemeIndex(this);
        if (theme != _themeIndex) SwitchTheme(theme);
        _ambient.SetWallpaper(HomePrefs.GetWallpaper(this));
        var motion = HomePrefs.GetMotion(this);
        if (motion != _motion) { _motion = motion; ApplyMotionFlags(); _ambient.SetMotion(motion); }
        int lv = HomePrefs.LayoutVersion(this);
        if (lv != _layoutVersion) { _layoutVersion = lv; LoadAsync(); }
        UpdateMenuLabels();
    }

    void ApplyMotionFlags()
    {
        Tile.Shine = _motion != Motion.Off;
        Tile.Breathe = _motion == Motion.Premium;
    }

    // ---------- header ----------

    View BuildHeader()
    {
        var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        row.SetGravity(GravityFlags.CenterVertical);
        NoClip(row);

        var left = new LinearLayout(this) { Orientation = Orientation.Vertical };
        _greet = Ui.Text(this, 30, "serif", TypefaceStyle.Bold);
        _date = Ui.Text(this, 15, "sans-serif");
        left.AddView(_greet);
        left.AddView(_date, new LinearLayout.LayoutParams(-2, -2) { TopMargin = Dp(6) });
        row.AddView(left, new LinearLayout.LayoutParams(0, -2, 1f));

        var right = new LinearLayout(this) { Orientation = Orientation.Vertical };
        right.SetGravity(GravityFlags.End);
        NoClip(right);
        var clockRow = new LinearLayout(this) { Orientation = Orientation.Horizontal, BaselineAligned = true };
        _clock = Ui.Text(this, 40, "sans-serif-light");
        _sec = Ui.Text(this, 20, "sans-serif");
        _clock.FontFeatureSettings = "tnum"; _sec.FontFeatureSettings = "tnum";   // fixed-width digits: no jitter as seconds tick
        clockRow.AddView(_clock);
        clockRow.AddView(_sec, new LinearLayout.LayoutParams(-2, -2) { MarginStart = Dp(2) });
        var clocks = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        clocks.SetGravity(GravityFlags.CenterVertical);
        if (ClockPrefs.Analog)
        {
            _analog = new AnalogClock(this, _motion != Motion.Off);
            clocks.AddView(_analog, new LinearLayout.LayoutParams(Dp(64), Dp(64)) { MarginEnd = Dp(12) });
        }
        if (ClockPrefs.Digital) clocks.AddView(clockRow);
        right.AddView(clocks, new LinearLayout.LayoutParams(-2, -2) { MarginEnd = Dp(4) });
        var menu = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        NoClip(menu);
        _themeBtn = AddPill(menu, "Theme", () => SwitchTheme((_themeIndex + 1) % TvTheme.All.Length));
        _wallBtn = AddPill(menu, "Wallpaper", NextWallpaper);
        AddPill(menu, "Customize", () => StartActivity(new Intent(this, typeof(HomeSettingsActivity))));
        right.AddView(menu, new LinearLayout.LayoutParams(-2, -2) { TopMargin = Dp(10) });
        row.AddView(right, new LinearLayout.LayoutParams(-2, -2));
        return row;
    }

    /// <summary>Glass hero header: big thin clock, a divider, the Last opened card, and the menu on the right.</summary>
    View BuildHeroHeader()
    {
        var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        row.SetGravity(GravityFlags.CenterVertical);     // clock, weather and buttons share one centre line
        NoClip(row);

        var left = new LinearLayout(this) { Orientation = Orientation.Vertical };
        left.SetGravity(GravityFlags.CenterVertical);
        NoClip(left);
        var clockRow = new LinearLayout(this) { Orientation = Orientation.Horizontal, BaselineAligned = true };
        bool both = ClockPrefs.Analog && ClockPrefs.Digital;
        _clock = Ui.Text(this, both ? 50 : 72, "sans-serif-thin");
        _sec = Ui.Text(this, both ? 20 : 26, "sans-serif-light");
        _clock.FontFeatureSettings = "tnum"; _sec.FontFeatureSettings = "tnum";
        clockRow.AddView(_clock);
        clockRow.AddView(_sec, new LinearLayout.LayoutParams(-2, -2) { MarginStart = Dp(4) });
        if (ClockPrefs.Digital) left.AddView(clockRow);
        _date = Ui.Text(this, 16, "sans-serif");
        _greet = Ui.Text(this, 16, "sans-serif-medium");
        bool stack = ClockPrefs.Analog;                  // beside a dial: greeting above the date, not one long line
        var dateRow = new LinearLayout(this) { Orientation = stack ? Orientation.Vertical : Orientation.Horizontal };
        dateRow.AddView(_greet);
        dateRow.AddView(_date, stack ? new LinearLayout.LayoutParams(-2, -2) { TopMargin = Dp(2) } : new LinearLayout.LayoutParams(-2, -2) { MarginStart = Dp(10) });
        left.AddView(dateRow, new LinearLayout.LayoutParams(-2, -2) { TopMargin = Dp(4) });
        if (ClockPrefs.Analog)
        {
            // Analog dial on the left, digital time (if chosen) and date beside it.
            var withDial = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            withDial.SetGravity(GravityFlags.CenterVertical);
            NoClip(withDial);
            _analog = new AnalogClock(this, _motion != Motion.Off);
            withDial.AddView(_analog, new LinearLayout.LayoutParams(Dp(104), Dp(104)));
            withDial.AddView(left, new LinearLayout.LayoutParams(-2, -2) { MarginStart = Dp(16) });
            row.AddView(withDial);
        }
        else row.AddView(left);

        var divider = new View(this);
        _divider = divider;
        row.AddView(divider, new LinearLayout.LayoutParams(Dp(1), Dp(80)) { MarginStart = Dp(ClockPrefs.Analog ? 18 : 28), MarginEnd = Dp(ClockPrefs.Analog ? 16 : 22) });

        _weather = new WeatherCard(this) { ReserveEnd = Dp(142) };   // the button column always stays on screen
        _weather.SetMinimumHeight(Dp(118));
        _weather.Click += (_, _) => RefreshWeather(true);
        _weather.Show(WeatherService.Cached(this));
        row.AddView(_weather, new LinearLayout.LayoutParams(-2, Dp(118)));
        row.AddView(new View(this), new LinearLayout.LayoutParams(0, 1, 1f));      // pushes the menu to the right edge

        var menu = new LinearLayout(this) { Orientation = Orientation.Vertical };   // stacked: leaves room for the weather
        menu.SetGravity(GravityFlags.End);
        NoClip(menu);
        _themeBtn = AddPill(menu, "Theme", () => SwitchTheme((_themeIndex + 1) % TvTheme.All.Length));
        _wallBtn = AddPill(menu, "Wallpaper", NextWallpaper);
        AddPill(menu, "Customize", () => StartActivity(new Intent(this, typeof(HomeSettingsActivity))));
        row.AddView(menu, new LinearLayout.LayoutParams(-2, -2) { MarginStart = Dp(14) });
        return row;
    }

    View? _divider;

    Pill AddPill(LinearLayout row, string text, Action click)
    {
        var p = new Pill(this, text);
        p.Click += (_, _) => click();
        bool stacked = row.Orientation == Orientation.Vertical;
        row.AddView(p, stacked ? new LinearLayout.LayoutParams(Dp(124), Dp(34)) { TopMargin = row.ChildCount == 0 ? 0 : Dp(8) }
                               : new LinearLayout.LayoutParams(-2, Dp(40)) { MarginStart = Dp(10) });
        _pills.Add(p);
        return p;
    }

    void UpdateClock(bool animate)
    {
        var now = DateTime.Now;
        _greet.Text = now.Hour switch { < 5 => "Good night", < 12 => "Good morning", < 17 => "Good afternoon", < 21 => "Good evening", _ => "Good night" };
        _date.Text = ClockPrefs.DateText(now);
        _date.Visibility = _date.Text.Length == 0 ? ViewStates.Gone : ViewStates.Visible;
        string time = ClockPrefs.TimeText(now);
        if (!animate || _clock.Text == time) { _clock.Text = time; return; }
        _clock.Animate()!.Alpha(0.15f).TranslationY(-Dp(6)).SetDuration(180).WithEndAction(new Java.Lang.Runnable(() =>
        {
            _clock.Text = time;
            _clock.TranslationY = Dp(6);
            _clock.Animate()!.Alpha(1f).TranslationY(0).SetDuration(320).SetInterpolator(Ui.Decel)!.Start();
        }))!.Start();
    }

    /// <summary>The chosen effect for each new second: Jump, Flip, Slide up, Pulse, Fade or None.</summary>
    void SecondEffect(TextView v)
    {
        v.Animate()!.Cancel();
        v.TranslationY = 0; v.RotationX = 0; v.ScaleX = v.ScaleY = 1f; v.Alpha = 1f;
        switch (ClockPrefs.SecEffect)
        {
            case 0:   // jump: hop up and land with a small bounce
                v.TranslationY = -Dp(9);
                v.Animate()!.TranslationY(0).SetDuration(380).SetInterpolator(new BounceInterpolator())!.Start();
                break;
            case 1:   // flip: turns over like a flip clock
                v.PivotY = v.Height / 2f; v.RotationX = -90f;
                v.Animate()!.RotationX(0).SetDuration(320).SetInterpolator(Ui.Decel)!.Start();
                break;
            case 2:   // slide up from below
                v.TranslationY = Dp(10); v.Alpha = 0f;
                v.Animate()!.TranslationY(0).Alpha(1f).SetDuration(300).SetInterpolator(Ui.Decel)!.Start();
                break;
            case 3:   // pulse
                v.ScaleX = v.ScaleY = 1.3f;
                v.Animate()!.ScaleX(1f).ScaleY(1f).SetDuration(360).SetInterpolator(new OvershootInterpolator(2f))!.Start();
                break;
            case 4:   // fade
                v.Alpha = 0.15f;
                v.Animate()!.Alpha(1f).SetDuration(400)!.Start();
                break;
        }
    }

    void ScheduleTick()
    {
        _handler.RemoveCallbacksAndMessages(null);
        var now = DateTime.Now;
        _sec.Text = ClockPrefs.SecondsText(now);
        if (_sec.Text.Length > 0 && _motion != Motion.Off) SecondEffect(_sec);
        long ms = 1000 - now.Millisecond + 15;          // wake just after the next whole second
        _handler.PostDelayed(() =>
        {
            if (DateTime.Now.Second == 0) UpdateClock(true);   // minute flip animation
            ScheduleTick();
        }, ms);
    }

    /// <summary>`adb shell am start -n …/MainActivity --ez open_customize true` opens Customize (used by the test scripts).</summary>
    void OpenCustomizeIfAsked(Intent? i)
    {
        if (i?.GetBooleanExtra("open_customize", false) != true) return;
        i.RemoveExtra("open_customize");
        StartActivity(new Intent(this, typeof(HomeSettingsActivity)));
    }

    /// <summary>First run on a new TV: offer to make TV Home the Home screen.</summary>
    void WelcomeOnce()
    {
        if (_copyright != null) return;   // the welcome prompt waits until the copyright notice is accepted
        var p = HomePrefs.Get(this);
        if (p.GetBoolean("welcomed", false)) return;
        p.Edit()!.PutBoolean("welcomed", true)!.Apply();
        var home = PackageManager!.ResolveActivity(new Intent(Intent.ActionMain).AddCategory(Intent.CategoryHome), PackageInfoFlags.MatchDefaultOnly);
        if (home?.ActivityInfo?.PackageName == PackageName) return;      // already the Home screen
        _handler.PostDelayed(() =>
        {
            if (IsFinishing) return;
            new AlertDialog.Builder(this)
                .SetTitle("Welcome to TV Home")!
                .SetMessage("Make TV Home the screen that opens when you press Home on the remote?")!
                .SetPositiveButton("Make it my Home screen", (_, _) =>
                {
                    foreach (var action in new[] { Settings.ActionHomeSettings, "android.settings.MANAGE_DEFAULT_APPS_SETTINGS" })
                    {
                        var i = new Intent(action);
                        if (i.ResolveActivity(PackageManager!) == null) continue;
                        StartActivity(i);
                        return;
                    }
                    StartActivity(new Intent(this, typeof(HomeSettingsActivity)).PutExtra("setup_home", true));
                })!
                .SetNegativeButton("Later", (_, _) => { })!
                .Show();
        }, 1500);
    }

    bool _weatherBusy;
    void RefreshWeather(bool force)
    {
        if (_weather == null || _weatherBusy) return;
        _weatherBusy = true;
        Task.Run(() => WeatherService.GetAsync(this, force)).ContinueWith(t =>
        {
            var w = t.IsCompletedSuccessfully ? t.Result : null;
            RunOnUiThread(() => { _weatherBusy = false; if (!IsFinishing) _weather?.Show(w); });
        });
    }

    // ---------- focus: parallax + row highlight ----------

    void OnFocusMoved(View? v)
    {
        if (v == null || _root.Width == 0) return;
        _focusRow = (v as Tile)?.RowId;
        TintTitles(_shown);
        Spotlight((v as Tile)?.Parent as LinearLayout);
        if (_motion == Motion.Off) return;
        v.GetLocationOnScreen(_loc);
        float cx = (_loc[0] + v.Width / 2f) / _root.Width - 0.5f;
        float cy = (_loc[1] + v.Height / 2f) / _root.Height - 0.5f;
        _ambient.Animate()!.TranslationX(-cx * Dp(30)).TranslationY(-cy * Dp(18)).SetDuration(700).SetInterpolator(Ui.Decel)!.Start();
    }

    /// <summary>Focus spotlight: in the row being browsed, every item but the selected one gets shorter and dimmer.</summary>
    void Spotlight(LinearLayout? strip)
    {
        if (!Look.SpotlightOn) strip = null;
        if (_spotStrip != null && _spotStrip != strip) RestRow(_spotStrip, 1f, 1f, 1f);
        if (strip != null && strip != _spotStrip) RestRow(strip, 0.95f, 0.82f, 0.7f);
        _spotStrip = strip;
    }

    static void RestRow(LinearLayout strip, float sx, float sy, float a)
    {
        for (int i = 0; i < strip.ChildCount; i++)
            if (strip.GetChildAt(i) is Tile t) t.SetRest(sx, sy, a);
    }

    void TintTitles(TvTheme t)
    {
        foreach (var (id, tv) in _titles) tv.SetTextColor(new Color(id == _focusRow ? t.Accent : t.Muted));
    }

    // ---------- theme & wallpaper ----------

    void SwitchTheme(int index)
    {
        var from = _shown;
        _themeIndex = index;
        var to = Theme;
        HomePrefs.SetTheme(this, _themeIndex);
        _ambient.SetTheme(to);
        _themeAnim?.Cancel();
        _themeAnim = ValueAnimator.OfFloat(0f, 1f)!;
        _themeAnim.SetDuration(800);
        _themeAnim.SetInterpolator(Ui.Smooth);
        _themeAnim.Update += (_, e) => ApplyColors(from.Blend(to, e.Animation.AnimatedFraction));
        _themeAnim.Start();
    }

    void NextWallpaper()
    {
        var cur = HomePrefs.GetWallpaper(this);
        Ambient? next = cur == null ? Ambient.Mist : (int)cur.Value == HomePrefs.WallNames.Length - 1 ? null : (Ambient)((int)cur.Value + 1);
        HomePrefs.SetWallpaper(this, next);
        _ambient.SetWallpaper(next);
        UpdateMenuLabels();
    }

    void UpdateMenuLabels()
    {
        if (_layout == HomeLayout.Hero) { _themeBtn.Text = "Theme"; _wallBtn.Text = "Wallpaper"; return; }   // short labels leave room for the weather
        _themeBtn.Text = "Theme: " + Theme.Name;
        var w = HomePrefs.GetWallpaper(this);
        _wallBtn.Text = "Wallpaper: " + (w == null ? "Auto" : HomePrefs.WallNames[(int)w.Value]);
    }

    // ---------- re-arrange (hold OK, or press Menu) ----------

    Tile? _moving;

    void StartMove(Tile t)
    {
        if (_moving != null || !t.Movable) return;
        _moving = t;
        t.SetMoving(true);
        Toast.MakeText(this, "Move with \u25C0 \u25B6, press OK to drop", ToastLength.Short)!.Show();
    }

    void MoveBy(int d)
    {
        var t = _moving!;
        if (t.Parent is not LinearLayout strip) return;
        int i = strip.IndexOfChild(t), j = i + d;
        if (j < 0 || j >= strip.ChildCount || strip.GetChildAt(j) is Tile { Movable: false }) return;   // the + tile stays last
        strip.RemoveViewAt(i);
        strip.AddView(t, j);
        t.RequestFocus();
        t.SetMoving(true);
    }

    void EndMove()
    {
        var t = _moving!;
        _moving = null;
        t.SetMoving(false);
        if (t.Parent is not LinearLayout strip) return;
        var shown = new List<string>();
        for (int i = 0; i < strip.ChildCount; i++)
            if (strip.GetChildAt(i) is Tile { Movable: true } x) shown.Add(x.Entry.Package);
        // keep hidden items' places at the end so they come back where they were
        var hiddenTail = (_all.GetValueOrDefault(t.RowId) ?? new()).Select(a => a.Package).Where(p => !shown.Contains(p));
        Store.Edit()!.PutString("order_" + t.RowId, string.Join("|", shown.Concat(hiddenTail)))!.Apply();
    }

    public override bool DispatchKeyEvent(KeyEvent? e)
    {
        if (e != null && _moving != null)
        {
            if (e.Action == KeyEventActions.Down)
                switch (e.KeyCode)
                {
                    case Keycode.DpadLeft: MoveBy(-1); return true;
                    case Keycode.DpadRight: MoveBy(1); return true;
                    case Keycode.DpadCenter: case Keycode.Enter: case Keycode.Back: case Keycode.Menu: EndMove(); return true;
                    case Keycode.DpadUp: case Keycode.DpadDown: return true;
                }
            else if (e.Action == KeyEventActions.Up) return true;   // swallow: no click when the tile is picked up
        }
        else if (e is { Action: KeyEventActions.Down, KeyCode: Keycode.Menu } && CurrentFocus is Tile tile && tile.Movable)
        {
            StartMove(tile);
            return true;
        }
        return base.DispatchKeyEvent(e);
    }

    // ---------- show / hide (+ tile) ----------

    HashSet<string> Hidden(RowDef r, List<AppEntry> rowAll)
    {
        var s = Store.GetString("hidden_" + r.Id, null);
        if (s != null) return new HashSet<string>(s.Split('|', StringSplitOptions.RemoveEmptyEntries));
        if (r.Id == "apps")
        {
            // On another TV most of these apps may be missing: then show every app instead of an empty row.
            if (rowAll.Count(a => DefaultShownApps.Contains(a.Package)) < 4) return new HashSet<string>();
            return rowAll.Select(a => a.Package).Where(p => !DefaultShownApps.Contains(p)).ToHashSet();
        }
        return new HashSet<string>(r.DefaultHidden);
    }

    void ShowHideDialog(RowDef row)
    {
        var all = _all.GetValueOrDefault(row.Id);
        if (all == null || all.Count == 0) return;
        var hidden = Hidden(row, all);
        var labels = all.Select(a => a.Label).ToArray();
        var shown = all.Select(a => !hidden.Contains(a.Package)).ToArray();
        new AlertDialog.Builder(this)
            .SetTitle("Show on Home: " + row.Title)!
            .SetMultiChoiceItems(labels, shown, (_, e) => shown[e.Which] = e.IsChecked)!
            .SetPositiveButton("Save", (_, _) =>
            {
                var h = all.Where((_, i) => !shown[i]).Select(a => a.Package);
                Store.Edit()!.PutString("hidden_" + row.Id, string.Join("|", h))!.Apply();
                LoadAsync();
            })!
            .SetNegativeButton("Back", (_, _) => { })!
            .Show();
    }

    // ---------- data ----------

    void LoadAsync()
    {
        int gen = ++_loadGen;
        _loader.Visibility = ViewStates.Visible;
        _loader.Alpha = 1f;
        Task.Run(() =>
        {
            try { return LoadData(); }
            catch (Exception ex) { Log.Error(Tag, ex.ToString()); return new Dictionary<string, List<AppEntry>>(); }
        }).ContinueWith(t => RunOnUiThread(() =>
        {
            if (gen != _loadGen || IsFinishing) return;
            try { BuildRows(t.Result); }
            catch (Exception ex) { Log.Error(Tag, ex.ToString()); }
            _loader.Animate()!.Alpha(0f).SetDuration(250).WithEndAction(new Java.Lang.Runnable(() => _loader.Visibility = ViewStates.Gone))!.Start();
        }));
    }

    Dictionary<string, List<AppEntry>> LoadData()
    {
        var pm = PackageManager!;
        var result = new Dictionary<string, List<AppEntry>>();

        // Apps
        var apps = new List<AppEntry>();
        var seen = new HashSet<string> { PackageName!, StockHome };
        foreach (var cat in new[] { "android.intent.category.LEANBACK_LAUNCHER", Intent.CategoryLauncher })
        {
            var query = new Intent(Intent.ActionMain).AddCategory(cat);
            foreach (var ri in pm.QueryIntentActivities(query, 0))
            {
                var ai = ri.ActivityInfo;
                if (ai?.PackageName == null || !seen.Add(ai.PackageName)) continue;
                var launch = new Intent(Intent.ActionMain).AddCategory(cat).SetClassName(ai.PackageName, ai.Name!)
                                 .AddFlags(ActivityFlags.NewTask | ActivityFlags.ResetTaskIfNeeded);
                var banner = ai.LoadBanner(pm) ?? ai.ApplicationInfo?.LoadBanner(pm);
                var icon = banner == null || _layout == HomeLayout.Hero ? SharpIcon(pm, ai) : null;
                apps.Add(new AppEntry(ri.LoadLabel(pm) ?? ai.PackageName, ai.PackageName, banner ?? icon, banner != null, launch, Icon: icon));
            }
        }
        result["apps"] = apps;

        // TV inputs
        var inputs = new List<AppEntry>();
        var labels = new HashSet<string>();
        if (GetSystemService(TvInputService) is TvInputManager tim)
        {
            foreach (var info in tim.TvInputList)
            {
                if (info.IsHidden(this)) continue;
                string label = info.LoadLabel(this) ?? "Input";
                if (!labels.Add(label)) continue;
                var id = info.Id!;
                bool pass = info.IsPassthroughInput;
                string status;
                if (!pass) status = "TV tuner";
                else
                {
                    int st = -1;
                    try { st = Convert.ToInt32(tim.GetInputState(id)); } catch { }
                    status = st == 0 ? "Connected" : st == 1 ? "Standby" : "Nothing connected";   // TvInputManager INPUT_STATE_*
                }
                inputs.Add(new AppEntry(label, id, info.LoadIcon(this), false, null, () => OpenInput(id, pass), Status: status, Sub: "Input"));
            }
        }
        result["inputs"] = inputs;

        // Cast & settings
        result["connect"] = new List<AppEntry>
        {
            new("Screen Cast", "cast", null, false, null, ShowCastHelp),
            new("Wi-Fi", "wifi", null, false, new Intent(Settings.ActionWifiSettings), Sub: "Setting"),
            new("Bluetooth", "bluetooth", null, false, new Intent(Settings.ActionBluetoothSettings), Sub: "Setting"),
            new("TV settings", "settings", null, false, new Intent(Settings.ActionSettings), Sub: "Setting"),
        };

        // Sort each row: your saved order, then the row's default order, then (inputs: HDMI first) A-Z.
        foreach (var row in Rows)
        {
            var rank = new Dictionary<string, int>();
            foreach (var p in (Store.GetString("order_" + row.Id, "") ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries))
                rank.TryAdd(p, rank.Count);
            result[row.Id] = result[row.Id]
                .OrderBy(a => rank.TryGetValue(a.Package, out var r) ? r : 10000)
                .ThenBy(a => { int i = Array.IndexOf(row.DefaultOrder, a.Package); return i < 0 ? 100 : i; })
                .ThenBy(a => a.Label.StartsWith("HDMI", StringComparison.OrdinalIgnoreCase) ? 0 : a.Label == "AV" ? 1 : 2)
                .ThenBy(a => a.Label, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        return result;
    }

    /// <summary>The app's icon from its highest-density resources, so it stays sharp when the tile zooms.</summary>
    static Drawable? SharpIcon(PackageManager pm, ActivityInfo ai)
    {
        try
        {
            int res = ai.IconResource != 0 ? ai.IconResource : ai.ApplicationInfo?.Icon ?? 0;
            if (res != 0 && ai.ApplicationInfo != null)
            {
                var r = pm.GetResourcesForApplication(ai.ApplicationInfo);
                var d = r.GetDrawableForDensity(res, (int)DisplayMetricsDensity.Xxxhigh, null);
                if (d != null) return d;
            }
        }
        catch (Exception) { }
        return ai.LoadIcon(pm);
    }

    // ---------- rows ----------

    void BuildRows(Dictionary<string, List<AppEntry>> all)
    {
        _all = all;
        string? focusedId = (CurrentFocus as Tile)?.Entry.Package;
        _rows.RemoveAllViews();
        _tiles.Clear(); _titles.Clear(); _arrows.Clear(); _spotStrip = null;
        // Glass hero puts inputs (with live status) first, then compact app icons, like a TV's own home.
        var order = _layout == HomeLayout.Hero ? new[] { Rows[1], Rows[0], Rows[2] } : Rows;
        for (int i = 0; i < order.Length; i++)
        {
            var row = order[i];
            var rowAll = all.GetValueOrDefault(row.Id) ?? new();
            var hidden = Hidden(row, rowAll);
            var items = rowAll.Where(a => !hidden.Contains(a.Package)).ToList();
            string title = row.Title;
            if (row.Id == "apps") title += $"   {items.Count} of {rowAll.Count} shown";
            if (row.Id == "inputs") title += $"   {items.Count(e => e.Status == "Connected")} connected";
            AddRow(row, items, i, title);
        }
        _firstBuild = false;
        (_tiles.FirstOrDefault(t => t.Entry.Package == focusedId) ?? _tiles.FirstOrDefault())?.RequestFocus();
    }

    void AddRow(RowDef row, List<AppEntry> items, int index, string title)
    {
        bool hero = _layout == HomeLayout.Hero;
        bool compact = hero && row.Id == "apps";
        int w = !hero ? row.W : row.Id switch { "apps" => 104, "inputs" => 180, _ => 150 };
        int h = !hero ? row.H : row.Id switch { "apps" => 98, "inputs" => 66, _ => 60 };
        w = (int)(w * Look.TileScale); h = (int)(h * Look.TileScale);
        bool animate = _firstBuild && _motion != Motion.Off;
        var block = new LinearLayout(this) { Orientation = Orientation.Vertical };
        NoClip(block);
        var t = Ui.Text(this, 17, "sans-serif-medium");
        t.Text = title + "   \u00B7   hold OK to move";
        t.LetterSpacing = 0.04f;
        _titles[row.Id] = t;
        block.AddView(t, new LinearLayout.LayoutParams(-2, -2) { TopMargin = Dp(2) });

        // Carousel: tiles scroll only inside the container between the ‹ and › arrows.
        var hs = new SnapScrollView(this) { HorizontalScrollBarEnabled = false, OverScrollMode = OverScrollMode.Never, SmoothScrollingEnabled = true };
        hs.SetClipToPadding(false);
        var style = row.Id switch { "inputs" => FocusStyle.Lift, "connect" => FocusStyle.Tilt, _ => FocusStyle.Zoom };
        var strip = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        NoClip(strip);
        strip.SetPadding(Dp(8), Dp(11), Dp(60), Dp(12));

        items = items.Append(new AppEntry("+  Show / hide", PlusId, null, false, null, () => ShowHideDialog(row))).ToList();
        for (int i = 0; i < items.Count; i++)
        {
            var it = items[i];
            bool plus = it.Package == PlusId;
            var tile = new Tile(this, Dp(plus ? 130 : w), Dp(h), it, compact ? 12 : 14, compact) { RowId = row.Id, Movable = !plus, Style = style };
            tile.Click += (_, _) => Open(it);
            if (!plus)
            {
                tile.LongClickable = true;
                tile.LongClick += (_, e) => { StartMove(tile); e.Handled = true; };
            }
            tile.Apply(_shown);
            strip.AddView(tile);
            _tiles.Add(tile);
            if (animate && i < 8) Entrance(tile, style, 160 + index * 140 + i * 55);
        }
        hs.AddView(strip);
        var line = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        line.SetGravity(GravityFlags.CenterVertical);
        line.SetClipChildren(true);      // the carousel window: scrolled tiles never draw past the arrows
        var left = Arrow("\u2039", () => hs.SmoothScrollBy(-hs.Width * 2 / 3, 0));
        var right = Arrow("\u203A", () => hs.SmoothScrollBy(hs.Width * 2 / 3, 0));
        void UpdateArrows()
        {
            left.Animate()!.Alpha(hs.CanScrollHorizontally(-1) ? 1f : 0.2f).SetDuration(200).Start();
            right.Animate()!.Alpha(hs.CanScrollHorizontally(1) ? 1f : 0.2f).SetDuration(200).Start();
        }
        hs.ScrollChange += (_, _) => UpdateArrows();
        hs.Post(UpdateArrows);
        line.AddView(left, new LinearLayout.LayoutParams(Dp(26), -2));
        line.AddView(hs, new LinearLayout.LayoutParams(0, -2, 1f));
        line.AddView(right, new LinearLayout.LayoutParams(Dp(26), -2));
        block.AddView(line, new LinearLayout.LayoutParams(-1, -2) { MarginStart = -Dp(26) });
        if (animate)
        {
            block.Alpha = 0f; block.TranslationX = Dp(90);
            block.Animate()!.Alpha(1f).TranslationX(0).SetStartDelay(index * 140).SetDuration(560).SetInterpolator(Ui.Decel)!.Start();
        }
        _rows.AddView(block);
        TintTitles(_shown);
    }

    TextView Arrow(string glyph, Action click)
    {
        var a = Ui.Text(this, 30, "sans-serif-light");
        a.Text = glyph; a.Gravity = GravityFlags.Center; a.Clickable = true;
        a.SetTextColor(new Color(_shown.Muted));
        a.Click += (_, _) => click();
        _arrows.Add(a);
        return a;
    }

    /// <summary>Each row arrives its own way: inputs slide in from the right, apps pop in with a bounce, cast &amp; settings flip down.</summary>
    void Entrance(Tile tile, FocusStyle style, long delay)
    {
        tile.Alpha = 0f;
        var anim = tile.Animate()!.Alpha(1f).SetStartDelay(delay);
        switch (style)
        {
            case FocusStyle.Lift:
                tile.TranslationX = Dp(70);
                anim.TranslationX(0).SetDuration(460).SetInterpolator(Ui.Decel);
                break;
            case FocusStyle.Tilt:
                tile.PivotY = 0; tile.RotationX = -80f;
                anim.RotationX(0).SetDuration(520).SetInterpolator(Ui.Decel);
                break;
            default:
                tile.ScaleX = tile.ScaleY = 0.6f;
                anim.ScaleX(1f).ScaleY(1f).SetDuration(480).SetInterpolator(new OvershootInterpolator(2f));
                break;
        }
        anim.Start();
    }

    // ---------- actions ----------

    /// <summary>Runs a tile's action and remembers apps and inputs for the Last opened card.</summary>
    void Open(AppEntry it)
    {
        if (it.Package != PlusId && ((it.Launch != null && it.Sub != "Setting") || it.Sub == "Input"))
        {
            HomePrefs.SetLastOpened(this, it.Package, it.Label, it.Sub);
            _lastCard?.Set(it.Label, it.Sub);
        }
        if (it.Run != null) it.Run(); else Launch(it.Launch);
    }

    /// <summary>Opens an app fast: the wallpaper stops first so the CPU is free, and a short 150 ms fade replaces the slow default transition.</summary>
    void Launch(Intent? intent)
    {
        if (intent == null) return;
        _ambient.Stop();
        try
        {
            intent.AddFlags(ActivityFlags.NewTask);
            var opts = ActivityOptions.MakeCustomAnimation(this, Resource.Animation.quick_in, Resource.Animation.quick_out);
            StartActivity(intent, opts.ToBundle());
        }
        catch (Exception ex)
        {
            Log.Warn(Tag, ex.Message);
            _ambient.Start();
            Toast.MakeText(this, "This can't be opened right now.", ToastLength.Short)!.Show();
        }
    }

    void OpenInput(string inputId, bool passthrough)
    {
        try
        {
            _ambient.Stop();
            var uri = passthrough ? TvContract.BuildChannelUriForPassthroughInput(inputId)! : TvContract.Channels.ContentUri!;
            StartActivity(new Intent(Intent.ActionView, uri).AddFlags(ActivityFlags.NewTask));
        }
        catch (Exception)
        {
            Launch(PackageManager!.GetLeanbackLaunchIntentForPackage(LiveTv));   // fall back to the Live TV app
        }
    }

    void ShowCastHelp()
    {
        string name = Settings.Global.GetString(ContentResolver, "device_name") ?? Build.Model ?? "this TV";
        new AlertDialog.Builder(this)
            .SetTitle("Screen Cast to " + name)!
            .SetMessage(
                "Chromecast built-in is on and ready. Your phone must be on the same Wi-Fi as the TV.\n\n" +
                "Android phone: open Quick Settings and tap Cast or Screen Cast, then choose \"" + name + "\".\n" +
                "Samsung phone: install Google Home, tap this TV, then Cast my screen.\n" +
                "YouTube, JioHotstar and other apps: tap the cast icon inside the app.\n" +
                "iPhone: use the cast icon inside apps (full-screen mirroring needs AirPlay, which this TV doesn't have).")!
            .SetPositiveButton("Back", (_, _) => { })!
            .Show();
    }

    void ApplyColors(TvTheme t)
    {
        _shown = t;
        _greet.SetTextColor(new Color(t.Heading));
        _date.SetTextColor(new Color(t.Muted));
        _clock.SetTextColor(new Color(t.Heading));
        _sec.SetTextColor(new Color(t.Accent));
        _analog?.Apply(t);
        TintTitles(t);
        foreach (var x in _tiles) x.Apply(t);
        foreach (var x in _pills) x.Apply(t);
        _lastCard?.Apply(t);
        _weather?.Apply(t);
        foreach (var a in _arrows) a.SetTextColor(new Color(t.Muted));
        Look.Accent = t.Accent;
        if (Look.Effect == 4) foreach (var tv in new[] { _greet, _date, _clock, _sec }.Concat(_titles.Values)) Ui.Effect(tv);
        _divider?.SetBackgroundColor(new Color(TvTheme.WithAlpha(t.Muted, 110)));
        UpdateMenuLabels();
        _loader.IndeterminateTintList = ColorStateList.ValueOf(new Color(t.Accent));
    }

    int Dp(float v) => Ui.Dp(this, v);

    static void NoClip(ViewGroup g) { g.SetClipChildren(false); g.SetClipToPadding(false); }

    sealed class PackageReceiver(Action changed) : BroadcastReceiver
    {
        public override void OnReceive(Context? context, Intent? intent) => changed();
    }
}
