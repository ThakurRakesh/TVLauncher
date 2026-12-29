// Copyright (c) 2026 Rakesh Kumar <rakkarajput@gmail.com>. All rights reserved.
namespace RakeshTvLauncher;

/// <summary>
/// Summary: The copyright notice text and the "must it show?" rule, with no UI types.
/// Working: <see cref="Version"/> is raised whenever the text changes; the launcher saves the version the viewer accepted in
/// its "home" preferences under <see cref="PreferenceKey"/> and asks <see cref="MustShow"/> when Home starts.
/// Purpose: One plain place for the notice, so it can be unit tested without Android (see tests/TVHome.Tests).
/// </summary>
public static class CopyrightNotice
{
    /// <summary>
    /// Summary: Version of the notice text.
    /// Working: Compared with the accepted version in the preferences; a higher number shows the notice again.
    /// Purpose: Lets the owner ask again after changing the terms.
    /// </summary>
    public const int Version = 1;

    /// <summary>Summary: Preference key. Working: An int in the "home" SharedPreferences. Purpose: Remembers Accept.</summary>
    public const string PreferenceKey = "accepted_copyright_version";

    /// <summary>
    /// Summary: The owner line.
    /// Working: Shown first on the notice and checked by the tests.
    /// Purpose: States who owns the launcher.
    /// </summary>
    public const string OwnerLine = "Copyright (c) 2026 Rakesh Kumar. All rights reserved.";

    /// <summary>
    /// Summary: The notice as separate paragraphs.
    /// Working: The notice screen shows one text block per paragraph in a scrolling area that the remote can scroll.
    /// Purpose: Describes this launcher's own features and what a viewer may and may not do.
    /// </summary>
    public static readonly string[] Paragraphs =
    {
        OwnerLine,
        "TV Home is proprietary software. Its code, design, themes and animated scenery, the Glass hero and Classic layouts, " +
        "clocks, the weather card, the app rows and the Customize screen, backup and restore, and the setup kit belong to Rakesh Kumar.",
        "You may: install TV Home on TVs you own and use it as your Home screen for your own personal, non-commercial use, " +
        "and back up and restore your own layout.",
        "You may not: copy, modify, redistribute, rent, sell or publish TV Home or any part of it; decompile or reverse engineer it; " +
        "or remove this notice - unless Rakesh Kumar gives written permission.",
        "Third-party parts keep their own licences: the Bebas Neue, Monoton, Neonderthaw, Orbitron, Pacifico and Righteous fonts " +
        "(SIL Open Font License) and the .NET for Android runtime (MIT). Weather data comes from Open-Meteo under its own terms.",
        "Press Accept to agree and use TV Home. Exit opens the list of Home apps so you can pick another Home screen.",
    };

    /// <summary>
    /// Summary: The whole notice as one text.
    /// Working: Joins <see cref="Paragraphs"/> with blank lines.
    /// Purpose: Used by the tests and anywhere one string is needed.
    /// </summary>
    public static string FullText => string.Join("\n\n", Paragraphs);

    /// <summary>
    /// Summary: Tells whether the notice must be shown.
    /// Working: True when nothing was accepted yet (0 or less) or the accepted version is older than <see cref="Version"/>.
    /// Purpose: The one rule Home and the tests use.
    /// </summary>
    /// <param name="acceptedVersion">Version the viewer accepted last time, 0 if never.</param>
    public static bool MustShow(int acceptedVersion) => acceptedVersion < Version;
}
