// Copyright (c) 2026 Rakesh Kumar <rakkarajput@gmail.com>. All rights reserved.
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Util;
using Android.Views;
using Android.Widget;
using Settings = Android.Provider.Settings;
using Orientation = Android.Widget.Orientation;

namespace RakeshTvLauncher;

/// <summary>Customize: layout, theme, wallpaper, animations, font, text size, tile height, text effect, icon bounce,
/// focus spotlight, default launcher, reset, about — with a live preview on the right that updates on every change.
/// Has its own Back and Home buttons; the remote's Back key returns to Home.</summary>
[Activity(Label = "Customize", Exported = false, Theme = "@style/HomeTheme", ScreenOrientation = ScreenOrientation.Landscape,
          ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.Keyboard |
                                 ConfigChanges.KeyboardHidden | ConfigChanges.Navigation | ConfigChanges.UiMode |
                                 ConfigChanges.ScreenLayout | ConfigChanges.Density)]
public class HomeSettingsActivity : Activity
{
    static readonly string[] SamplePkgs = { "com.google.android.youtube.tv", "in.startv.hotstar", "com.companyname.zqvideoplayer", "com.realtek.tv" };
    static readonly string[] SampleNames = { "YouTube", "JioHotstar", "OrbiQ", "Live TV" };

    AmbientView _ambient = null!;
    TextView _title = null!, _previewLabel = null!;
    FrameLayout _preview = null!;
    TextView _about2 = null!;
    AmbientView? _previewAmbient;
    readonly List<Tile> _previewTiles = new();
    readonly Handler _handler = new(Looper.MainLooper!);
    int _demo;
    readonly List<Pill> _pills = new();
    readonly List<SettingRow> _rows = new();
    SettingRow _weatherRow = null!, _layoutRow = null!, _theme = null!, _wall = null!, _motion = null!, _font = null!, _size = null!, _height = null!,
               _effect = null!, _bounce = null!, _spot = null!, _fontColor = null!, _buttons = null!,
               _quality = null!, _clockType = null!, _dial = null!, _timeFmt = null!, _secs = null!, _dateFmt = null!, _hands = null!, _secFx = null!, _launcher = null!, _about = null!;

    ResolutionBar _resBar = null!;
    TvTheme Theme => Look.Tint(TvTheme.All[HomePrefs.ThemeIndex(this)]);

    protected override void AttachBaseContext(Context? @base) => base.AttachBaseContext(@base == null ? null : Ui.FitScreen(@base));

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        Android.Runtime.AndroidEnvironment.UnhandledExceptionRaiser += (_, e) => { Log.Error("TvHome", e.Exception.ToString()); e.Handled = true; };
        Window!.SetFormat(Format.Rgba8888);
        Look.Load(this);
        ClockPrefs.Load(this);
        Resolution.Apply(this);

        var root = new FrameLayout(this);
        _ambient = new AmbientView(this, Theme, HomePrefs.GetWallpaper(this), Motion.Off);   // still backdrop: settings stay snappy
        root.AddView(_ambient, new FrameLayout.LayoutParams(-1, -1));

        var page = new LinearLayout(this) { Orientation = Orientation.Vertical };
        page.SetPadding(Dp(48), Dp(24), Dp(48), Dp(16));
        page.SetClipChildren(false); page.SetClipToPadding(false);

        var head = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        head.SetGravity(GravityFlags.CenterVertical);
        head.SetClipChildren(false);
        var back = AddPill(head, "\u2190  Back", Finish);
        _title = Ui.Text(this, 26, "serif", TypefaceStyle.Bold);
        _title.Text = "Customize";
        head.AddView(_title, new LinearLayout.LayoutParams(0, -2, 1f) { MarginStart = Dp(20) });
        AddPill(head, "Home", Finish);
        page.AddView(head, new LinearLayout.LayoutParams(-1, -2) { BottomMargin = Dp(10) });

        var body = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        body.SetClipChildren(true);          // the list scrolls under the header, never over it

        var scroll = new ScrollView(this) { VerticalScrollBarEnabled = false };
        scroll.SetClipChildren(false); scroll.SetClipToPadding(false);
        scroll.SetPadding(0, Dp(8), 0, 0);   // room for the focused row's zoom at the top
        var col = new LinearLayout(this) { Orientation = Orientation.Vertical };
        col.SetClipChildren(false); col.SetClipToPadding(false);
        col.SetPadding(Dp(8), 0, Dp(16), Dp(24));
        _layoutRow = AddRow(col, "Home layout", "Glass hero or Classic rows", () => { HomePrefs.SetLayout(this, HomePrefs.GetLayout(this) == HomeLayout.Hero ? HomeLayout.Classic : HomeLayout.Hero); Refresh(); });
        _theme = AddRow(col, "Theme", "Colours of the whole Home screen", NextTheme);
        _wall = AddRow(col, "Live wallpaper", "Animated background, or Auto to match the theme", NextWallpaper);
        _motion = AddRow(col, "Animations", "Off is fastest; Premium adds 60 fps motion and a breathing glow", () => { HomePrefs.SetMotion(this, (Motion)(((int)HomePrefs.GetMotion(this) + 1) % 3)); Refresh(); });
        _resBar = new ResolutionBar(this);
        _resBar.Changed += _ => { Look.Load(this); Resolution.Apply(this); Refresh(); };
        _resBar.FocusChange += (_, e) => { if (e.HasFocus) ShowAbout("Choose 720p up to 8K. The TV switches to the closest mode it supports; steps above its screen draw pictures sharper and then scale them down. 4K and 8K use much more memory."); };
        col.AddView(_resBar, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(8) });
        _quality = AddRow(col, "Picture quality", "Ultra: 60 fps and wide colour where the screen has it; Standard saves memory", () => { Look.Cycle(this, "quality", Look.QualityNames.Length); Refresh(); });
        _clockType = AddRow(col, "Clock", "Digital, analog with a dial, or both", () => { ClockPrefs.Cycle(this, "type", ClockPrefs.TypeNames.Length); Refresh(); });
        _dial = AddRow(col, "Clock dial", "Numbers, Roman numerals, minimal dots or a glowing neon ring", () => { ClockPrefs.Cycle(this, "dial", ClockPrefs.DialNames.Length); Refresh(); });
        _hands = AddRow(col, "Clock hands", "Second hand sweeps smoothly, or ticks with a little bounce", () => { ClockPrefs.Cycle(this, "hands", ClockPrefs.HandNames.Length); Refresh(); });
        _timeFmt = AddRow(col, "Time format", "02:05:00, 24-hour 14:05:00, or 2:05:00", () => { ClockPrefs.Cycle(this, "time", ClockPrefs.TimeNames.Length); Refresh(); });
        _secs = AddRow(col, "Seconds", "Show the seconds next to the time and on the dial", () => { ClockPrefs.Cycle(this, "seconds", 2); Refresh(); });
        _secFx = AddRow(col, "Seconds effect", "How each new second appears: jump, flip, slide, pulse or fade", () => { ClockPrefs.Cycle(this, "seffect", ClockPrefs.SecEffectNames.Length); Refresh(); });
        _dateFmt = AddRow(col, "Date format", "How the date is written under the time", () => { ClockPrefs.Cycle(this, "date", ClockPrefs.DateNames.Length); Refresh(); });
        _font = AddRow(col, "Font", "Letter style for the clock, titles and tiles", () => { Look.Cycle(this, "font", Look.FontNames.Length); Refresh(); });
        _fontColor = AddRow(col, "Font colour", "Colour of the clock, titles and tile names", () => { Look.Cycle(this, "fontcolor", Look.FontColorNames.Length); Refresh(); });
        _size = AddRow(col, "Text size", "Bigger text is easier to read from the sofa", () => { Look.Cycle(this, "size", Look.SizeNames.Length); Refresh(); });
        _height = AddRow(col, "Tile height", "Size of the app and input tiles", () => { Look.Cycle(this, "height", Look.HeightNames.Length); Refresh(); });
        _effect = AddRow(col, "Text effect", "Shadow, glow or outline behind text", () => { Look.Cycle(this, "effect", Look.EffectNames.Length); Refresh(); });
        _bounce = AddRow(col, "Icon bounce", "How tiles pop when you select them", () => { Look.Cycle(this, "bounce", Look.BounceNames.Length); Refresh(); });
        _buttons = AddRow(col, "Menu buttons", "Theme, Wallpaper and Customize buttons", () => { Look.Cycle(this, "buttons", Look.ButtonNames.Length); Refresh(); });
        _spot = AddRow(col, "Focus spotlight", "Other items in the row get shorter while you browse", () => { Look.Cycle(this, "spotlight", 2); Refresh(); });
        _weatherRow = AddRow(col, "Weather location", "Detected from your internet, or type a city", WeatherCity);
        _launcher = AddRow(col, "Default launcher", "Which home screen opens when you press Home", DefaultLauncher);
        AddRow(col, "Share TV Home", "Install this launcher on another TV over your Wi-Fi", ShareApp).Value = "Share";
        AddRow(col, "Reset look & layout", "Default theme, sizes, order and shown apps", ResetAll).Value = "Reset";
        _about = AddRow(col, "About", "TV Home by Rakesh Kumar", () => { });
        scroll.AddView(col);
        body.AddView(scroll, new LinearLayout.LayoutParams(0, -1, 1f));

        var side = new LinearLayout(this) { Orientation = Orientation.Vertical };
        _previewLabel = Ui.Text(this, 15, "sans-serif-medium");
        _previewLabel.Text = "Preview";
        side.AddView(_previewLabel, new LinearLayout.LayoutParams(-2, -2) { BottomMargin = Dp(8) });
        _preview = new FrameLayout(this) { ClipToOutline = true };
        var bg = new GradientDrawable();
        bg.SetCornerRadius(Dp(16));
        bg.SetColor(unchecked((int)0xFF000000));
        _preview.Background = bg;
        side.AddView(_preview, new LinearLayout.LayoutParams(Dp(384), Dp(216)));
        _about2 = Ui.Text(this, 15, "sans-serif");      // description of the focused setting
        _about2.SetLineSpacing(0, 1.15f);
        side.AddView(_about2, new LinearLayout.LayoutParams(Dp(384), -2) { TopMargin = Dp(14) });
        body.AddView(side, new LinearLayout.LayoutParams(-2, -2) { MarginStart = Dp(24), TopMargin = Dp(10) });

        page.AddView(body, new LinearLayout.LayoutParams(-1, 0, 1f));
        root.AddView(page, new FrameLayout.LayoutParams(-1, -1));
        SetContentView(root);
        Refresh();
        back.RequestFocus();
    }

    protected override void OnResume() { base.OnResume();
        if (Intent?.GetBooleanExtra("setup_home", false) == true)
        {
            Intent.RemoveExtra("setup_home");
            DefaultLauncher();
        } _ambient.Start(); _previewAmbient?.Start(); DemoTick(); }

    protected override void OnPause()
    {
        _ambient.Stop(); _previewAmbient?.Stop();
        _handler.RemoveCallbacksAndMessages(null);
        base.OnPause();
    }

    Pill AddPill(LinearLayout row, string text, Action click)
    {
        var p = new Pill(this, text);
        p.Click += (_, _) => click();
        row.AddView(p, new LinearLayout.LayoutParams(-2, Dp(40)) { MarginStart = Dp(8) });
        _pills.Add(p);
        return p;
    }

    SettingRow AddRow(LinearLayout col, string title, string hint, Action click)
    {
        var r = new SettingRow(this, title, hint);
        r.FocusChange += (_, e) => { if (e.HasFocus) ShowAbout(r.Hint); };
        r.Click += (_, _) => { try { click(); } catch (Exception ex) { Log.Error("TvHome", ex.ToString()); } };
        col.AddView(r, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(8) });
        _rows.Add(r);
        return r;
    }

    void Refresh()
    {
        var t = Theme;
        _title.SetTextColor(new Color(t.Heading));
        _previewLabel.SetTextColor(new Color(t.Muted));
        _about2.SetTextColor(new Color(t.Text));
        foreach (var p in _pills) p.Apply(t);
        foreach (var r in _rows) r.Apply(t);
        _layoutRow.Value = HomePrefs.LayoutNames[(int)HomePrefs.GetLayout(this)];
        _theme.Value = t.Name;
        _wall.Value = HomePrefs.WallpaperName(HomePrefs.GetWallpaper(this));
        _motion.Value = HomePrefs.MotionNames[(int)HomePrefs.GetMotion(this)];
        _font.Value = Look.FontNames[Look.Font];
        _size.Value = Look.SizeNames[Look.Size];
        _height.Value = Look.HeightNames[Look.Height];
        _effect.Value = Look.EffectNames[Look.Effect];
        _bounce.Value = Look.BounceNames[Look.Bounce];
        _spot.Value = Look.SpotlightNames[Look.Spotlight];
        _fontColor.Value = Look.FontColorNames[Look.FontColor];
        _resBar.Apply(t);
        _quality.Value = Look.QualityNames[Look.Quality];
        _clockType.Value = ClockPrefs.TypeNames[ClockPrefs.Type];
        _dial.Value = ClockPrefs.DialNames[ClockPrefs.Dial];
        _hands.Value = ClockPrefs.HandNames[ClockPrefs.Hands];
        _timeFmt.Value = ClockPrefs.TimeNames[ClockPrefs.Time];
        _secs.Value = ClockPrefs.SecondsNames[ClockPrefs.Seconds];
        _secFx.Value = ClockPrefs.SecEffectNames[ClockPrefs.SecEffect];
        _dateFmt.Value = ClockPrefs.DateNames[ClockPrefs.Date];
        _buttons.Value = Look.ButtonNames[Look.Buttons];
        _launcher.Value = CurrentHomeLabel();
        _weatherRow.Value = WeatherService.City(this) ?? "Auto";

        var am = (ActivityManager)GetSystemService(ActivityService)!;
        var mi = new ActivityManager.MemoryInfo();
        am.GetMemoryInfo(mi);
        string ver = PackageManager!.GetPackageInfo(PackageName!, 0)!.VersionName ?? "";
        _about.Value = $"v{ver}  \u00B7  {mi.AvailMem / (1024 * 1024)} MB free";
        BuildPreview();
    }

    /// <summary>A small Home: wallpaper, clock and four sample tiles drawn with the current settings.
    /// The "selected" tile moves every 1.6 s so the bounce and spotlight can be seen.</summary>
    void BuildPreview()
    {
        var t = Theme;
        _previewAmbient?.Stop();
        _preview.RemoveAllViews();
        _previewTiles.Clear();
        var motion = HomePrefs.GetMotion(this) == Motion.Off ? Motion.Off : Motion.Smooth;
        _previewAmbient = new AmbientView(this, t, HomePrefs.GetWallpaper(this), motion);
        _preview.AddView(_previewAmbient, new FrameLayout.LayoutParams(-1, -1));
        _previewAmbient.Start();

        bool hero = HomePrefs.GetLayout(this) == HomeLayout.Hero;
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(16), Dp(12), Dp(16), Dp(10));
        box.SetClipChildren(false); box.SetClipToPadding(false);
        var clock = Ui.Text(this, hero ? 30 : 22, hero ? "sans-serif-thin" : "sans-serif-light");
        clock.Text = ClockPrefs.TimeText(DateTime.Now) + ClockPrefs.SecondsText(DateTime.Now);
        clock.SetTextColor(new Color(t.Heading));
        var date = Ui.Text(this, 9, "sans-serif");
        date.Text = ClockPrefs.DateText(DateTime.Now);
        date.SetTextColor(new Color(t.Muted));
        var head = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        head.SetGravity(GravityFlags.Top);
        if (ClockPrefs.Analog)
        {
            var dial = new AnalogClock(this, HomePrefs.GetMotion(this) != Motion.Off);
            dial.Apply(t);
            dial.Start();
            head.AddView(dial, new LinearLayout.LayoutParams(Dp(62), Dp(62)) { MarginEnd = Dp(10) });
        }
        if (!ClockPrefs.Digital) clock.Visibility = ViewStates.Gone;
        head.AddView(clock, new LinearLayout.LayoutParams(0, -2, 1f));
        var samplePill = new Pill(this, "Customize") { Focusable = false };
        samplePill.SetTextSize(Android.Util.ComplexUnitType.Sp, 10);
        samplePill.Apply(t);
        head.AddView(samplePill, new LinearLayout.LayoutParams(-2, Dp(24)) { TopMargin = Dp(4) });
        box.AddView(head);
        box.AddView(date, new LinearLayout.LayoutParams(-2, -2) { TopMargin = Dp(2) });
        box.AddView(new View(this), new LinearLayout.LayoutParams(1, 0, 1f));

        var strip = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        strip.SetClipChildren(false); strip.SetClipToPadding(false);
        strip.SetPadding(Dp(4), Dp(8), Dp(4), Dp(6));
        int w = (int)((hero ? 58 : 76) * Look.TileScale), h = (int)((hero ? 56 : 44) * Look.TileScale);
        var pm = PackageManager!;
        for (int i = 0; i < SamplePkgs.Length; i++)
        {
            Drawable? icon = null;
            try { icon = pm.GetApplicationIcon(SamplePkgs[i]); } catch { }
            var e = new AppEntry(SampleNames[i], SamplePkgs[i], icon, false, null, Icon: icon);
            var tile = new Tile(this, Dp(w), Dp(h), e, 8, hero) { Focusable = false };
            ((LinearLayout.LayoutParams)tile.LayoutParameters!).MarginEnd = Dp(10);
            tile.Apply(t);
            strip.AddView(tile);
            _previewTiles.Add(tile);
        }
        box.AddView(strip);
        _preview.AddView(box, new FrameLayout.LayoutParams(-1, -1));
        ShowDemo();
    }

    void ShowDemo()
    {
        for (int i = 0; i < _previewTiles.Count; i++)
        {
            var tile = _previewTiles[i];
            if (i == _demo) { tile.SetRest(1f, 1f, 1f); tile.ShowFocus(true); }
            else
            {
                tile.ShowFocus(false);
                if (Look.SpotlightOn) tile.SetRest(0.95f, 0.82f, 0.7f); else tile.SetRest(1f, 1f, 1f);
            }
        }
    }

    void DemoTick()
    {
        _handler.RemoveCallbacksAndMessages(null);
        _handler.PostDelayed(() =>
        {
            if (_previewTiles.Count > 0) { _demo = (_demo + 1) % _previewTiles.Count; ShowDemo(); }
            DemoTick();
        }, 1600);
    }

    void NextTheme()
    {
        int i = (HomePrefs.ThemeIndex(this) + 1) % TvTheme.All.Length;
        HomePrefs.SetTheme(this, i);
        _ambient.SetTheme(TvTheme.All[i]);
        Refresh();
    }

    void NextWallpaper()
    {
        var cur = HomePrefs.GetWallpaper(this);
        Ambient? next = cur == null ? Ambient.Mist : (int)cur.Value == HomePrefs.WallNames.Length - 1 ? null : (Ambient)((int)cur.Value + 1);
        HomePrefs.SetWallpaper(this, next);
        _ambient.SetWallpaper(next);
        Refresh();
    }

    void ShowAbout(string text)
    {
        if (_about2.Text == text) return;
        _about2.Alpha = 0f; _about2.TranslationY = Dp(6);
        _about2.Text = text;
        _about2.Animate()!.Alpha(1f).TranslationY(0).SetDuration(220).SetInterpolator(Ui.Decel)!.Start();
    }

    void ResetAll()
    {
        new AlertDialog.Builder(this)
            .SetTitle("Reset look & layout?")!
            .SetMessage("Glass hero with Night Peaks, normal sizes and effects, the default app order, and only YouTube, JioHotstar, OrbiQ, Live TV, Media Player, File Manager+ and Play Store shown.")!
            .SetPositiveButton("Reset", (_, _) =>
            {
                HomePrefs.ResetLayout(this);
                Look.Reset(this);
                ClockPrefs.Reset(this);
                HomePrefs.SetTheme(this, HomePrefs.DefaultTheme);
                HomePrefs.SetLayout(this, HomeLayout.Hero);
                HomePrefs.SetWallpaper(this, null);
                HomePrefs.SetMotion(this, Motion.Smooth);
                _ambient.SetTheme(Theme);
                _ambient.SetWallpaper(null);
                Refresh();
                Toast.MakeText(this, "Reset done", ToastLength.Short)!.Show();
            })!
            .SetNegativeButton("Back", (_, _) => { })!
            .Show();
    }

    void WeatherCity()
    {
        var input = new EditText(this) { Hint = "City, e.g. Shimla", Text = WeatherService.City(this) ?? "" };
        input.SetSingleLine(true);
        new AlertDialog.Builder(this)
            .SetTitle("Weather location")!
            .SetView(input)!
            .SetPositiveButton("Save", (_, _) => { WeatherService.SetCity(this, input.Text); Refresh(); })!
            .SetNeutralButton("Auto", (_, _) => { WeatherService.SetCity(this, null); Refresh(); })!
            .SetNegativeButton("Back", (_, _) => { })!
            .Show();
    }

    string CurrentHomeLabel()
    {
        var home = new Intent(Intent.ActionMain).AddCategory(Intent.CategoryHome);
        var ri = PackageManager!.ResolveActivity(home, PackageInfoFlags.MatchDefaultOnly);
        var pkg = ri?.ActivityInfo?.PackageName;
        if (pkg == PackageName) return "TV Home (this)";
        return pkg == null || pkg == "android" ? "Ask every time" : ri!.LoadLabel(PackageManager) ?? pkg;
    }

    /// <summary>Opens Android's own "Home app" chooser where the TV has one; otherwise explains the PC switch.</summary>
    void DefaultLauncher()
    {
        foreach (var action in new[] { Settings.ActionHomeSettings, "android.settings.MANAGE_DEFAULT_APPS_SETTINGS" })
        {
            var i = new Intent(action);
            if (i.ResolveActivity(PackageManager!) == null) continue;
            StartActivity(i);
            return;
        }
        bool isDefault = CurrentHomeLabel().StartsWith("TV Home");
        new AlertDialog.Builder(this)
            .SetTitle("Default launcher")!
            .SetMessage((isDefault ? "TV Home is your default launcher.\n\n" : "TV Home is not the default launcher yet.\n\n") +
                        "This TV doesn't have a setting for choosing the Home app, and Android doesn't let one app switch another on or off.\n\n" +
                        "On a Windows PC on the same Wi-Fi, open the TV Home setup kit and double-click Install-TVHome.cmd. " +
                        "It connects to this TV, installs TV Home and makes it the Home screen (it asks before changing anything, " +
                        "and Restore-GoogleHome.cmd switches back).\n\n" +
                        "Turn on Developer options > Network debugging on the TV first. This TV's address: " + (ShareServer.LocalIp() ?? "not connected"))!
            .SetPositiveButton("Back", (_, _) => { })!
            .Show();
    }

    /// <summary>Serves this APK on the home Wi-Fi while the window is open.</summary>
    void ShareApp()
    {
        var ip = ShareServer.LocalIp();
        if (ip == null)
        {
            new AlertDialog.Builder(this).SetTitle("Share TV Home")!.SetMessage("Connect this TV to Wi-Fi or Ethernet first.")!
                .SetPositiveButton("Back", (_, _) => { })!.Show();
            return;
        }
        var server = new ShareServer(this);
        try { server.Start(); }
        catch (Exception ex)
        {
            Log.Error("TvHome", ex.ToString());
            new AlertDialog.Builder(this).SetTitle("Share TV Home")!.SetMessage("Couldn't start sharing: " + ex.Message)!
                .SetPositiveButton("Back", (_, _) => { })!.Show();
            return;
        }
        var url = $"http://{ip}:{ShareServer.Port}";
        var msg = Ui.Text(this, 15, "sans-serif");
        msg.Text = "On the other Android TV (or a phone on the same Wi-Fi), open the Downloader app or a browser and go to:";
        var link = Ui.Text(this, 34, "sans-serif-medium");
        link.Text = url;
        link.SetTextColor(new Color(Theme.Accent));
        link.SetTextIsSelectable(false);
        var steps = Ui.Text(this, 14, "sans-serif");
        steps.Text = "Download TVHome.apk, press Install, then open TV Home.\nSharing stops when you close this window.";
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(28), Dp(16), Dp(28), Dp(4));
        box.AddView(msg);
        box.AddView(link, new LinearLayout.LayoutParams(-2, -2) { TopMargin = Dp(14), BottomMargin = Dp(14) });
        box.AddView(steps);
        var dlg = new AlertDialog.Builder(this)
            .SetTitle("Share TV Home")!
            .SetView(box)!
            .SetPositiveButton("Stop sharing", (_, _) => { })!
            .Create()!;
        dlg.DismissEvent += (_, _) => server.Dispose();
        dlg.Show();
    }

    int Dp(float v) => Ui.Dp(this, v);
}
