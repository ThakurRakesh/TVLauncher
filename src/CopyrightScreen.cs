// Copyright (c) 2026 Rakesh Kumar <rakkarajput@gmail.com>. All rights reserved.
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Util;
using Android.Views;
using Android.Widget;
using Settings = Android.Provider.Settings;
using Orientation = Android.Widget.Orientation;

namespace RakeshTvLauncher;

/// <summary>The copyright notice over Home, shown once on first launch (and again only for a new notice version).</summary>
public partial class MainActivity
{
    /// <summary>
    /// Summary: The notice overlay while it is up, otherwise null.
    /// Working: Set by <see cref="ShowCopyright"/>; cleared after Accept.
    /// Purpose: Welcome and focus code check it so nothing skips or hides the notice.
    /// </summary>
    FrameLayout? _copyright;

    /// <summary>
    /// Summary: Shows the notice if this TV has not accepted the current version.
    /// Working: Reads <see cref="CopyrightNotice.PreferenceKey"/>; any read error counts as "not accepted".
    /// Purpose: Called once from OnCreate.
    /// </summary>
    void ShowCopyrightIfNeeded()
    {
        int accepted = 0;
        try { accepted = Store.GetInt(CopyrightNotice.PreferenceKey, 0); } catch (Exception ex) { Log.Warn(Tag, "copyright pref: " + ex.Message); }
        if (!CopyrightNotice.MustShow(accepted)) return;
        try { ShowCopyright(); } catch (Exception ex) { Log.Error(Tag, "copyright screen: " + ex); }
    }

    /// <summary>
    /// Summary: Builds the notice overlay.
    /// Working: A dim full-screen layer over Home with a centred panel (max 900 dp wide): title, the notice in a ScrollView that the
    /// D-pad can scroll, a spinner, and Accept / Exit buttons. Home's rows are blocked from focus while it is up, so the D-pad moves
    /// only between the notice, Accept and Exit. Buttons show a focus highlight and a hand pointer for a mouse. Back stays here
    /// (Home's OnBackPressed does nothing).
    /// Purpose: The launcher's copyright gate.
    /// </summary>
    void ShowCopyright()
    {
        if (_copyright != null) return;
        var overlay = new FrameLayout(this) { Clickable = true, Focusable = false };
        overlay.SetBackgroundColor(Color.Argb(235, 8, 10, 16));

        var panel = new LinearLayout(this) { Orientation = Orientation.Vertical };
        panel.SetPadding(Dp(36), Dp(28), Dp(36), Dp(24));
        var bg = new GradientDrawable(); bg.SetColor(Color.Argb(250, 22, 26, 36)); bg.SetCornerRadius(Dp(22)); bg.SetStroke(Dp(1), Color.Argb(90, 255, 255, 255));
        panel.Background = bg;

        var title = new TextView(this) { Text = "Copyright" };
        title.SetTextColor(Color.Rgb(240, 200, 120));
        title.SetTextSize(ComplexUnitType.Sp, 30);
        panel.AddView(title);

        var scroll = new ScrollView(this) { Focusable = true, VerticalScrollBarEnabled = true };
        var body = new TextView(this) { Text = CopyrightNotice.FullText };
        body.SetTextColor(Color.Rgb(232, 232, 236));
        body.SetTextSize(ComplexUnitType.Sp, 18);
        body.SetLineSpacing(0, 1.2f);
        body.SetPadding(0, Dp(14), Dp(8), Dp(14));
        scroll.AddView(body);
        panel.AddView(scroll, new LinearLayout.LayoutParams(-1, 0, 1f));

        var spinner = new ProgressBar(this) { Indeterminate = true, Visibility = ViewStates.Gone };
        panel.AddView(spinner, new LinearLayout.LayoutParams(Dp(40), Dp(40)) { Gravity = GravityFlags.CenterHorizontal });

        var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        row.SetGravity(GravityFlags.Center);
        var accept = MakeCopyrightButton("Accept", true);
        var exit = MakeCopyrightButton("Exit", false);
        row.AddView(accept, new LinearLayout.LayoutParams(Dp(220), Dp(56)) { RightMargin = Dp(16) });
        row.AddView(exit, new LinearLayout.LayoutParams(Dp(220), Dp(56)));
        panel.AddView(row, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(12) });

        // D-pad: notice -> Accept -> Exit, and back up
        scroll.Id = View.GenerateViewId(); accept.Id = View.GenerateViewId(); exit.Id = View.GenerateViewId();
        scroll.NextFocusDownId = accept.Id;
        accept.NextFocusUpId = scroll.Id; exit.NextFocusUpId = scroll.Id;
        accept.NextFocusRightId = exit.Id; exit.NextFocusLeftId = accept.Id;
        accept.NextFocusLeftId = accept.Id; exit.NextFocusRightId = exit.Id;

        accept.Click += (_, _) => AcceptCopyright(spinner, accept, exit);
        exit.Click += (_, _) => ExitToHomeChooser();

        int w = Math.Min(Resources!.DisplayMetrics!.WidthPixels - Dp(48), Dp(900));
        overlay.AddView(panel, new FrameLayout.LayoutParams(w, -1, GravityFlags.Center) { TopMargin = Dp(28), BottomMargin = Dp(28) });
        _root.AddView(overlay, new FrameLayout.LayoutParams(-1, -1));
        overlay.Elevation = Dp(32);
        _scroll.DescendantFocusability = DescendantFocusability.BlockDescendants;   // Home rows can't take focus behind the notice
        _copyright = overlay;
        accept.RequestFocus();
    }

    /// <summary>
    /// Summary: A remote-friendly button.
    /// Working: Rounded background that turns bright when focused or hovered; hand pointer for a mouse; focusable in touch mode.
    /// Purpose: Accept and Exit must be easy to see and reach with the D-pad.
    /// </summary>
    Button MakeCopyrightButton(string text, bool primary)
    {
        var b = new Button(this) { Text = text, Focusable = true, FocusableInTouchMode = true, StateListAnimator = null };
        b.SetAllCaps(false);
        b.SetTextSize(ComplexUnitType.Sp, 18);
        GradientDrawable Fill(Color c) { var d = new GradientDrawable(); d.SetColor(c); d.SetCornerRadius(Dp(28)); return d; }
        var normal = primary ? Color.Rgb(176, 136, 64) : Color.Argb(70, 255, 255, 255);
        var focused = primary ? Color.Rgb(250, 200, 110) : Color.Argb(200, 255, 255, 255);
        var states = new StateListDrawable();
        states.AddState(new[] { Android.Resource.Attribute.StateFocused }, Fill(focused));
        states.AddState(new[] { Android.Resource.Attribute.StateHovered }, Fill(focused));
        states.AddState(new[] { Android.Resource.Attribute.StatePressed }, Fill(focused));
        states.AddState(Array.Empty<int>(), Fill(normal));
        b.Background = states;
        b.SetTextColor(new Android.Content.Res.ColorStateList(
            new[] { new[] { Android.Resource.Attribute.StateFocused }, Array.Empty<int>() },
            new int[] { Color.Rgb(16, 16, 20), primary ? Color.Rgb(16, 16, 20) : Color.White }));
        try { b.PointerIcon = PointerIcon.GetSystemIcon(this, PointerIconType.Hand); } catch { }
        return b;
    }

    /// <summary>
    /// Summary: Accept: saves the accepted version, then shows Home.
    /// Working: Disables both buttons and shows the spinner, writes the preference with Commit on a background task, then removes the
    /// overlay, lets Home take focus again and runs the welcome prompt. Errors are logged; the overlay always goes away.
    /// Purpose: Accept never crashes or blocks the Home screen.
    /// </summary>
    void AcceptCopyright(ProgressBar spinner, Button accept, Button exit)
    {
        try
        {
            accept.Enabled = exit.Enabled = false;
            spinner.Visibility = ViewStates.Visible;
            var prefs = Store;
            Task.Run(() =>
            {
                try { prefs.Edit()!.PutInt(CopyrightNotice.PreferenceKey, CopyrightNotice.Version)!.Commit(); }
                catch (Exception ex) { Log.Warn(Tag, "copyright save: " + ex.Message); }
            }).ContinueWith(_ => RunOnUiThread(CloseCopyright));
        }
        catch (Exception ex) { Log.Error(Tag, "copyright accept: " + ex); CloseCopyright(); }
    }

    /// <summary>
    /// Summary: Removes the notice and gives Home back its focus.
    /// Working: Removes the overlay, unblocks the rows, focuses the first tile and runs the welcome prompt.
    /// Purpose: Shared end of Accept (also used when something fails, so Home is never stuck behind the notice).
    /// </summary>
    void CloseCopyright()
    {
        try
        {
            if (_copyright != null) _root.RemoveView(_copyright);
            _copyright = null;
            _scroll.DescendantFocusability = DescendantFocusability.AfterDescendants;
            _tiles.FirstOrDefault()?.RequestFocus();
            WelcomeOnce();
        }
        catch (Exception ex) { Log.Error(Tag, "copyright close: " + ex); }
    }

    /// <summary>
    /// Summary: Exit: hands the choice of Home screen to the system.
    /// Working: If another Home app is installed and enabled, shows the system chooser of Home apps (without TV Home). Otherwise it
    /// opens the Home / default apps settings, or the main Settings. The notice stays up, so TV Home cannot be used until Accept.
    /// Purpose: A launcher cannot simply close (the system would reopen it); the TV must never be left without a Home screen.
    /// </summary>
    void ExitToHomeChooser()
    {
        try
        {
            var home = new Intent(Intent.ActionMain).AddCategory(Intent.CategoryHome);
            var others = PackageManager!.QueryIntentActivities(home, PackageInfoFlags.MatchDefaultOnly)
                .Where(r => r.ActivityInfo?.PackageName != PackageName).ToList();
            if (others.Count > 0)
            {
                var chooser = Intent.CreateChooser(home, "Choose a Home screen")!;
                chooser.PutExtra(Intent.ExtraExcludeComponents, new IParcelable[] { new ComponentName(this, Java.Lang.Class.FromType(typeof(MainActivity))) });
                StartActivity(chooser);
                return;
            }
            foreach (var action in new[] { Settings.ActionHomeSettings, "android.settings.MANAGE_DEFAULT_APPS_SETTINGS", Settings.ActionSettings })
            {
                var i = new Intent(action);
                if (i.ResolveActivity(PackageManager!) == null) continue;
                StartActivity(i);
                Toast.MakeText(this, "No other Home app is enabled on this TV.", ToastLength.Long)?.Show();
                return;
            }
        }
        catch (Exception ex) { Log.Error(Tag, "copyright exit: " + ex); }
    }
}
