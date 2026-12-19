// Copyright (c) 2026 Rakesh Kumar <rakkarajput@gmail.com>. All rights reserved.
using Android.Content;

namespace RakeshTvLauncher;

/// <summary>Live wallpapers. The order matches <see cref="HomePrefs.WallNames"/>.</summary>
public enum Ambient { Mist, Stars, Spotlight, Orbs, Rangoli, Aurora, Waves, Rain, Fireflies, Peaks, Alpine, Dusk, AuroraLake }

/// <summary>Home layout: Classic = three big rows; Hero = big clock, Last opened card, inputs with live status, compact app icons.</summary>
public enum HomeLayout { Hero, Classic }

/// <summary>Animation level: Off = still wallpaper, no sweeps (fastest); Smooth = 30 fps drift; Premium = 60 fps + breathing glow.</summary>
public enum Motion { Off, Smooth, Premium }

public sealed record TvTheme(string Name, int Bg, int Bg2, int Surface, int Border, int Text, int Muted,
                             int Heading, int Accent, int Accent2, Ambient Effect)
{
    public static readonly TvTheme[] All =
    {
        new("Warm Linen Day",   C("#F2F5F7"), C("#DDE8EF"), C("#F8FAFC"), C("#D8E2EA"), C("#3D5061"), C("#53707F"), C("#1E3345"), C("#5B8FA8"), C("#7BAEC4"), Ambient.Mist),
        new("Warm Linen Night", C("#0F0C09"), C("#211A13"), C("#191410"), C("#2E2419"), C("#EDE4D5"), C("#A8957C"), C("#F5EDE0"), C("#C49A6C"), C("#E0B07A"), Ambient.Stars),
        new("Cinema OLED",      C("#000000"), C("#121216"), C("#0E0E10"), C("#26262C"), C("#E6E6EA"), C("#9A9AA3"), C("#FFFFFF"), C("#F5B942"), C("#FFD27A"), Ambient.Spotlight),
        new("Glass",            C("#0B1A2A"), C("#16324D"), unchecked((int)0x22FFFFFF), unchecked((int)0x40FFFFFF), C("#EAF2F8"), C("#B4C8D6"), C("#FFFFFF"), C("#7FD1E8"), C("#B79CFF"), Ambient.Orbs),
        new("Indian Festive",   C("#FFF6E8"), C("#FBE3C0"), C("#FFFDF8"), C("#EBD3B0"), C("#4A2A1E"), C("#7A4E33"), C("#6B0F2A"), C("#B8400B"), C("#E9A23B"), Ambient.Rangoli),
        new("Aurora",           C("#050B18"), C("#0B2A3A"), unchecked((int)0x26FFFFFF), unchecked((int)0x40FFFFFF), C("#E8F6F3"), C("#9FC7C0"), C("#FFFFFF"), C("#3DF5C2"), C("#8B7BFF"), Ambient.Aurora),
        new("Ocean",            C("#021B2E"), C("#04395E"), C("#0A2D47"), C("#15496E"), C("#E3F2FD"), C("#8FB8D6"), C("#FFFFFF"), C("#4FC3F7"), C("#26E0C8"), Ambient.Waves),
        new("Sunset",           C("#2A0E1F"), C("#5A1E2C"), C("#3A1626"), C("#5E2A3A"), C("#FFE9DE"), C("#E0A99A"), C("#FFF4EC"), C("#FF8A4C"), C("#FFC15E"), Ambient.Fireflies),
        new("Night Peaks",      C("#0A1426"), C("#1B2C4A"), unchecked((int)0x2EFFFFFF), unchecked((int)0x40FFFFFF), C("#E6EEF8"), C("#9FB2CC"), C("#FFFFFF"), C("#7FD8FF"), C("#B8C8FF"), Ambient.Peaks),
        new("Alpine",           C("#34557A"), C("#A9C3DA"), unchecked((int)0x66102030), unchecked((int)0x40FFFFFF), C("#FFFFFF"), C("#DCE6F0"), C("#FFFFFF"), C("#FFD27A"), C("#FFFFFF"), Ambient.Alpine),
        new("Purple Dusk",      C("#1C1240"), C("#8E3B78"), unchecked((int)0x55140A2E), unchecked((int)0x40FFFFFF), C("#FFF2FA"), C("#E3C3DD"), C("#FFFFFF"), C("#FF9BD2"), C("#FFC48A"), Ambient.Dusk),
        new("Aurora Lake",      C("#030914"), C("#0A2230"), unchecked((int)0x2EFFFFFF), unchecked((int)0x40FFFFFF), C("#E8F6F3"), C("#9FC7C0"), C("#FFFFFF"), C("#3DF5C2"), C("#6BA8FF"), Ambient.AuroraLake),
        new("Monsoon",          C("#0E1A1F"), C("#1F3A3F"), C("#16282D"), C("#2A4448"), C("#E2F0EE"), C("#93B3AF"), C("#FFFFFF"), C("#6FD3B8"), C("#A9E6FF"), Ambient.Rain),
    };

    public int Index => Array.IndexOf(All, this);

    static int C(string hex) => Android.Graphics.Color.ParseColor(hex).ToArgb();

    public static int Mix(int a, int b, float t)
    {
        int ch(int shift) => (int)(((a >> shift) & 0xFF) + ((((b >> shift) & 0xFF) - ((a >> shift) & 0xFF)) * t)) & 0xFF;
        return (ch(24) << 24) | (ch(16) << 16) | (ch(8) << 8) | ch(0);
    }

    public static int WithAlpha(int color, int alpha) => (color & 0x00FFFFFF) | (Math.Clamp(alpha, 0, 255) << 24);

    /// <summary>Colours part-way from this theme to <paramref name="to"/>; name and effect come from the target.</summary>
    public TvTheme Blend(TvTheme to, float t) => to with
    {
        Bg = Mix(Bg, to.Bg, t), Bg2 = Mix(Bg2, to.Bg2, t), Surface = Mix(Surface, to.Surface, t), Border = Mix(Border, to.Border, t),
        Text = Mix(Text, to.Text, t), Muted = Mix(Muted, to.Muted, t), Heading = Mix(Heading, to.Heading, t),
        Accent = Mix(Accent, to.Accent, t), Accent2 = Mix(Accent2, to.Accent2, t),
    };
}

/// <summary>Settings shared by the Home screen and the Home settings screen.</summary>
static class HomePrefs
{
    public static readonly string[] WallNames = { "Mist", "Starry night", "Spotlight", "Glass orbs", "Rangoli", "Aurora", "Ocean waves", "Monsoon rain", "Fireflies", "Night peaks", "Alpine", "Purple dusk", "Aurora lake" };
    public static readonly string[] LayoutNames = { "Glass hero", "Classic rows" };
    public static readonly string[] MotionNames = { "Off (fastest)", "Smooth", "Premium" };

    public static ISharedPreferences Get(Context c) => c.GetSharedPreferences("home", FileCreationMode.Private)!;

    public const int DefaultTheme = 8;   // Night Peaks
    public static int ThemeIndex(Context c) => Math.Clamp(Get(c).GetInt("theme", DefaultTheme), 0, TvTheme.All.Length - 1);
    public static void SetTheme(Context c, int i) => Get(c).Edit()!.PutInt("theme", i)!.Apply();

    public static Ambient? GetWallpaper(Context c)
    {
        int w = Get(c).GetInt("wallpaper", -1);
        return w >= 0 && w < WallNames.Length ? (Ambient)w : null;
    }
    public static void SetWallpaper(Context c, Ambient? w) => Get(c).Edit()!.PutInt("wallpaper", w.HasValue ? (int)w.Value : -1)!.Apply();
    public static string WallpaperName(Ambient? w) => w == null ? "Auto (match theme)" : WallNames[(int)w.Value];

    public static Motion GetMotion(Context c) => (Motion)Math.Clamp(Get(c).GetInt("motion", (int)Motion.Smooth), 0, 2);
    public static void SetMotion(Context c, Motion m) => Get(c).Edit()!.PutInt("motion", (int)m)!.Apply();

    public static HomeLayout GetLayout(Context c) => (HomeLayout)Math.Clamp(Get(c).GetInt("layout", 0), 0, 1);
    public static void SetLayout(Context c, HomeLayout l) => Get(c).Edit()!.PutInt("layout", (int)l)!.Apply();

    /// <summary>Last app or input opened from Home; YouTube until something has been opened.</summary>
    public static (string? Package, string? Label, string? Sub) LastOpened(Context c)
    {
        var p = Get(c);
        return (p.GetString("last_pkg", "com.google.android.youtube.tv"), p.GetString("last_label", "YouTube"), p.GetString("last_sub", "App on this TV"));
    }

    /// <summary>One-time switch of an existing install to the v1.3 defaults: Glass hero, Night Peaks, the 7 default apps.</summary>
    public static void ApplyV13Defaults(Context c)
    {
        var p = Get(c);
        if (p.GetBoolean("defaults_v13", false)) return;
        p.Edit()!.PutInt("theme", DefaultTheme)!.PutInt("layout", (int)HomeLayout.Hero)!.PutInt("wallpaper", -1)!
                 .Remove("hidden_apps")!.PutBoolean("defaults_v13", true)!.Apply();
    }
    public static void SetLastOpened(Context c, string pkg, string label, string sub) =>
        Get(c).Edit()!.PutString("last_pkg", pkg)!.PutString("last_label", label)!.PutString("last_sub", sub)!.Apply();

    /// <summary>Bumped by "Reset layout" so Home reloads its rows.</summary>
    public static int LayoutVersion(Context c) => Get(c).GetInt("layout_version", 0);

    public static void ResetLayout(Context c)
    {
        var p = Get(c);
        var e = p.Edit()!;
        foreach (var key in p.All!.Keys)
            if (key.StartsWith("order_") || key.StartsWith("hidden_")) e.Remove(key);
        e.PutInt("layout_version", LayoutVersion(c) + 1)!.Apply();
    }
}

/// <summary>Customize settings for text and tiles. Loaded once per screen; Home rebuilds itself when they change.</summary>
static class Look
{
    public static readonly string[] FontNames = { "Modern", "Classic serif", "Condensed", "Rounded", "Typewriter", "Neon", "Retro neon", "Script", "Strong", "Future", "Bold round" };
    /// <summary>Bundled Google Fonts (SIL Open Font License) for the styles after Typewriter; used for text 15 sp and up.</summary>
    static readonly string?[] FontFiles = { null, null, null, null, null, "fonts/Neonderthaw-Regular.ttf", "fonts/Monoton-Regular.ttf",
        "fonts/Pacifico-Regular.ttf", "fonts/BebasNeue-Regular.ttf", "fonts/Orbitron-Variable.ttf", "fonts/Righteous-Regular.ttf" };
    static readonly Dictionary<int, Android.Graphics.Typeface> Faces = new();
    /// <summary>Theme accent, used by the Neon glow text effect.</summary>
    public static int Accent = unchecked((int)0xFF7FD8FF);

    public static Android.Graphics.Typeface? BundledFace(Context c)
    {
        var file = FontFiles[Font];
        if (file == null) return null;
        if (!Faces.TryGetValue(Font, out var tf))
        {
            try { tf = Android.Graphics.Typeface.CreateFromAsset(c.Assets, file)!; Faces[Font] = tf; }
            catch { return null; }
        }
        return tf;
    }
    public static readonly string[] SizeNames = { "Small", "Normal", "Large", "Extra large" };
    public static readonly string[] HeightNames = { "Compact", "Normal", "Tall" };
    public static readonly string[] EffectNames = { "None", "Soft shadow", "Glow", "Outline", "Neon glow" };
    public static readonly string[] BounceNames = { "Off", "Soft", "Bouncy", "Springy" };
    public static readonly string[] SpotlightNames = { "On", "Off" };
    public static readonly string[] FontColorNames = { "Theme colour", "White", "Warm white", "Gold", "Sky blue", "Pink", "Mint", "Peach", "Lavender" };
    static readonly int[] FontColors = { 0, unchecked((int)0xFFFFFFFF), unchecked((int)0xFFFFF4E0), unchecked((int)0xFFFFD54F), unchecked((int)0xFF7FD8FF),
        unchecked((int)0xFFFF8AC8), unchecked((int)0xFF7DF5C4), unchecked((int)0xFFFFB48A), unchecked((int)0xFFC9B6FF) };
    public static readonly string[] ButtonNames = { "Solid + animated", "Solid", "Glass" };
    public static readonly string[] QualityNames = { "Standard", "High", "Ultra" };
    static readonly float[] SizeScales = { 0.9f, 1f, 1.12f, 1.25f };
    static readonly float[] HeightScales = { 0.85f, 1f, 1.18f };

    public static int Font, Size = 1, Height = 1, Effect = 1, Bounce = 1, Spotlight, FontColor, Buttons, Quality = 1, Screen;

    public static float TextScale => SizeScales[Size];
    public static float TileScale => HeightScales[Height];
    public static bool SpotlightOn => Spotlight == 0;
    public static string Signature => $"{Font}{Size}{Height}{Effect}{Bounce}{Spotlight}.{FontColor}.{Buttons}.{Quality}.{Screen}";
    /// <summary>Widest wallpaper picture in pixels: the chosen screen resolution (up to 8K); Standard caps it at 1280.</summary>
    public static float SceneCap => Quality == 0 ? Math.Min(1280f, Resolution.RenderWidth) : Resolution.RenderWidth;

    /// <summary>The theme with the chosen font colour on headings and text (Theme colour keeps it as is).</summary>
    public static TvTheme Tint(TvTheme t)
    {
        if (FontColor == 0) return t;
        int c = FontColors[FontColor];
        return t with { Heading = c, Text = c, Muted = TvTheme.WithAlpha(c, 185) };
    }

    public static void Load(Context c)
    {
        var p = HomePrefs.Get(c);
        Font = Math.Clamp(p.GetInt("look_font", 0), 0, FontNames.Length - 1);
        Size = Math.Clamp(p.GetInt("look_size", 1), 0, SizeNames.Length - 1);
        Height = Math.Clamp(p.GetInt("look_height", 1), 0, HeightNames.Length - 1);
        Effect = Math.Clamp(p.GetInt("look_effect", 1), 0, EffectNames.Length - 1);
        Bounce = Math.Clamp(p.GetInt("look_bounce", 1), 0, BounceNames.Length - 1);
        Spotlight = Math.Clamp(p.GetInt("look_spotlight", 0), 0, 1);
        FontColor = Math.Clamp(p.GetInt("look_fontcolor", 0), 0, FontColorNames.Length - 1);
        Buttons = Math.Clamp(p.GetInt("look_buttons", 0), 0, ButtonNames.Length - 1);
        Quality = Math.Clamp(p.GetInt("look_quality", 1), 0, QualityNames.Length - 1);
        Screen = p.GetInt("look_res", -1);
    }

    /// <summary>Moves one setting to its next value, saves it and reloads.</summary>
    public static void Cycle(Context c, string key, int count)
    {
        var p = HomePrefs.Get(c);
        int def = key is "size" or "height" or "effect" or "bounce" or "quality" ? 1 : 0;
        p.Edit()!.PutInt("look_" + key, (p.GetInt("look_" + key, def) + 1) % count)!.Apply();
        Load(c);
    }

    public static void Reset(Context c)
    {
        var e = HomePrefs.Get(c).Edit()!;
        foreach (var k in new[] { "font", "size", "height", "effect", "bounce", "spotlight", "fontcolor", "buttons", "quality", "res" }) e.Remove("look_" + k);
        e.Apply();
        Load(c);
    }

    /// <summary>Maps a built-in Android font family to the chosen style, keeping its weight where the style has one.</summary>
    public static string MapFamily(string family) => Font switch
    {
        1 => "serif",
        2 => family.Contains("light") || family.Contains("thin") ? "sans-serif-condensed-light"
           : family.Contains("medium") || family == "serif" ? "sans-serif-condensed-medium" : "sans-serif-condensed",
        3 => "casual",
        4 => "monospace",
        _ => family,
    };
}
