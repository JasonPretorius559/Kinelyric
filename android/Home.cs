using System;
using System.Collections.Generic;
using System.Linq;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Provider;
using Android.Views;
using Android.Widget;

namespace Luma;

[Activity(Label = "Kinelyric", MainLauncher = true, Exported = true, LaunchMode = LaunchMode.SingleTask, ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.UiMode | ConfigChanges.Density)]
public sealed class Home : Activity
{
    static Player? shared; Player host = null!; Player.Stage stage = null!; FrameLayout root = null!; LinearLayout head = null!, foot = null!; TextView name = null!, by = null!; Sign play = null!, back = null!, next = null!; Progress bar = null!; View? sheet; LinearLayout? welcome; Handler clock = null!; float dp; int insetTop, insetBottom, insetSide; double touched;

    protected override void OnCreate(Bundle? saved)
    {
        base.OnCreate(saved); dp = Resources!.DisplayMetrics!.Density; host = shared ??= new Player(); clock = new(Looper.MainLooper!); root = new(this); stage = new(this, host) { ContentDescription = "Lyrics", Tapped = () => Bare(controls < 1), Chose = Leap }; root.AddView(stage, new FrameLayout.LayoutParams(-1, -1));
        head = Column(); name = Text("", 17, "Strong"); by = Text("", 13, "Text"); foreach (var x in new[] { name, by }) { x.SetSingleLine(true); x.Ellipsize = Android.Text.TextUtils.TruncateAt.End; head.AddView(x); } root.AddView(head, new FrameLayout.LayoutParams(-1, -2, GravityFlags.Top));
        foot = Column(); bar = new(this); foot.AddView(bar, new LinearLayout.LayoutParams(-1, Px(18))); var line = new LinearLayout(this) { Orientation = Orientation.Horizontal }; line.SetGravity(GravityFlags.CenterVertical);
        back = Button("Back", "Previous song", () => host.Skip(false)); play = Button("Play", "Play", () => { host.Toggle(); }); next = Button("Next", "Next song", () => host.Skip(true)); foreach (var x in new[] { back, play, next }) line.AddView(x, new LinearLayout.LayoutParams(Px(52), Px(52)));
        line.AddView(new Space(this), new LinearLayout.LayoutParams(0, 1, 1)); line.AddView(Button("Looks", "Looks and themes", () => Sheet(false)), new LinearLayout.LayoutParams(Px(52), Px(52))); line.AddView(Button("More", "Settings", () => Sheet(true)), new LinearLayout.LayoutParams(Px(52), Px(52))); foot.AddView(line, new LinearLayout.LayoutParams(-1, -2)); root.AddView(foot, new FrameLayout.LayoutParams(-1, -2, GravityFlags.Bottom)); SetContentView(root);
        if (OperatingSystem.IsAndroidVersionAtLeast(30)) Window!.SetDecorFitsSystemWindows(false); else Window!.DecorView.SystemUiFlags = SystemUiFlags.LayoutStable | SystemUiFlags.LayoutFullscreen | SystemUiFlags.LayoutHideNavigation;
        root.SetOnApplyWindowInsetsListener(new Insets(this)); host.Changed += Refresh; if (OperatingSystem.IsAndroidVersionAtLeast(33)) OnBackInvokedDispatcher.RegisterOnBackInvokedCallback(0, goBack = new(this));
#if DEBUG
        if (Intent?.GetStringExtra("theme") is { } t) host.Wear(Player.ThemeOf(t)); if (Intent?.GetStringExtra("look") is { } l) { host.prefs.Style = l; host.Save(); } if (Intent?.HasExtra("demo") == true) host.Demo(true);
#endif
        Refresh();
    }
    protected override void OnDestroy() { host.Changed -= Refresh; if (OperatingSystem.IsAndroidVersionAtLeast(33) && goBack != null) OnBackInvokedDispatcher.UnregisterOnBackInvokedCallback(goBack); base.OnDestroy(); }
    protected override void OnStart() { base.OnStart(); host.Watch(true); stage.Running = true; stage.Mind(); touched = Player.Wall; ticking = true; Tick(); Refresh(); }
    protected override void OnStop() { base.OnStop(); ticking = stage.Running = false; host.Watch(false); }
    /// <summary>Android 13 and later ask here what the back gesture should do.</summary>
    Back? goBack; sealed class Back(Home home) : Java.Lang.Object, Android.Window.IOnBackInvokedCallback { public void OnBackInvoked() { if (!home.Close()) home.MoveTaskToBack(true); } }
#pragma warning disable CS0672, CA1422 // Still how older versions say it.
    public override void OnBackPressed() { if (!Close()) base.OnBackPressed(); }
#pragma warning restore CS0672, CA1422
    bool Close() { if (sheet == null) return false; root.RemoveView(sheet); sheet = null; return true; }

    bool ticking; string shown = ""; float controls = 1;
    void Tick()
    {
        if (!ticking) return; if (host.duration > 0) bar.At = (float)(host.Position() / host.duration); else bar.At = 0; string now = host.Status.Message + host.Status.Detail + host.Rows().Length; if (now != shown) { shown = now; stage.Mind(); }
        if (host.playing && host.Rows().Length > 0 && sheet == null && controls == 1 && Player.Wall - touched > 6 && !Exploring) Bare(false); clock.PostDelayed(Tick, 250);
    }
    /// <summary>With a screen reader the buttons stay.</summary>
    bool Exploring => ((Android.Views.Accessibility.AccessibilityManager)GetSystemService(AccessibilityService)!).IsTouchExplorationEnabled;
    void Bare(bool show)
    {
        touched = Player.Wall; controls = show ? 1 : 0; stage.Open = !show; foreach (var x in new View[] { head, foot }) { if (show) x.Visibility = ViewStates.Visible; var view = x; x.Animate()!.Alpha(show ? 1 : 0)!.SetDuration(show ? 160 : 420)!.WithEndAction(new Java.Lang.Runnable(() => { if (controls == 0) view.Visibility = ViewStates.Invisible; }))!.Start(); }
    }
    /// <summary>The first tap only brings the buttons back, so nobody skips by accident.</summary>
    bool Leap(Player.Row row) { if (controls < 1) return false; touched = Player.Wall; if (host.Jump(row.Time)) return true; Toast.MakeText(this, "This player doesn't let other apps move the song.", ToastLength.Short)!.Show(); return true; }

    void Refresh()
    {
        var dress = Player.DressOf(host.worn, host.prefs.Style); bool light = dress.Light; Color ink = light ? dress.Ink : Color.White; name.Text = host.Said2(host.title); by.Text = host.Said2(host.artist); name.SetTextColor(ink); by.SetTextColor(Player.Clear(ink, .72)); foreach (var x in signs) x.Ink = ink; bar.Tone = (light ? Player.Sink(dress.Lit, .5) : Player.Lift(dress.Lit, .5), Player.Clear(ink, .25));
        play.Kind = host.playing ? "Pause" : "Play"; play.ContentDescription = host.playing ? "Pause" : "Play"; bool on = host.Following || host.demo; play.Visibility = on ? ViewStates.Visible : ViewStates.Gone; back.Visibility = next.Visibility = host.Following && !host.demo ? ViewStates.Visible : ViewStates.Gone; bar.Visibility = on ? ViewStates.Visible : ViewStates.Invisible;
        if (host.playing) Window!.AddFlags(WindowManagerFlags.KeepScreenOn); else Window!.ClearFlags(WindowManagerFlags.KeepScreenOn); if (!host.playing && controls == 0) Bare(true);
        if (OperatingSystem.IsAndroidVersionAtLeast(30)) { int flags = (int)(WindowInsetsControllerAppearance.LightStatusBars | WindowInsetsControllerAppearance.LightNavigationBars); Window!.InsetsController?.SetSystemBarsAppearance(light ? flags : 0, flags); }
        Welcome(); stage.Mind();
    }

    // ---- first steps ---------------------------------------------------------------------------------------------
    void Welcome()
    {
        bool needed = !host.demo && !host.Following; if (!needed) { if (welcome != null) { root.RemoveView(welcome); welcome = null; } stage.Alpha = 1; return; }
        bool allowed = Player.Allowed; string state = allowed + host.worn.Name; if (welcome?.Tag?.ToString() == state) return; if (welcome != null) root.RemoveView(welcome); welcome = Column(); welcome.Tag = state; welcome.SetPadding(Px(24), Px(22), Px(24), Px(18)); welcome.Background = Round(Color.Argb(242, 17, 18, 22), 22); welcome.Clickable = true; stage.Alpha = .35f;
        void Say(string text, float size, string face, double alpha, int below) { var x = Text(text, size, face); x.SetTextColor(Player.Clear(Color.White, alpha)); x.SetPadding(0, 0, 0, Px(below)); welcome!.AddView(x); }
        if (allowed) { Say("Play a song", 22, "Inter", 1, 8); Say("Start something in Spotify, YouTube Music or another player, then come back here.", 15, "Text", .8, 16); }
        else
        {
            Say("See what's playing", 22, "Inter", 1, 8); Say("Kinelyric needs to know which song is on. Android files that under notification access. Kinelyric doesn't read your notifications.", 15, "Text", .8, 16); welcome.AddView(Wide("Allow access", true, Ask));
            // Files installed by hand need one more switch from Android 13 on.
            if (OperatingSystem.IsAndroidVersionAtLeast(33)) { Say("If the switch is greyed out, try it once, then open App info, tap the three dots and choose Allow restricted settings.", 13, "Text", .62, 8); welcome.AddView(Wide("App info", false, () => Open(new Intent(Settings.ActionApplicationDetailsSettings, Android.Net.Uri.Parse("package:" + PackageName))))); }
        }
        welcome.AddView(Wide("Try a demo", false, () => host.Demo(true))); var at = new FrameLayout.LayoutParams(Math.Min(Px(420), Resources!.DisplayMetrics!.WidthPixels - Px(40)), -2, GravityFlags.Center); root.AddView(welcome, root.IndexOfChild(foot), at);
    }
    void Ask()
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(30) && Open(new Intent(Settings.ActionNotificationListenerDetailSettings).PutExtra(Settings.ExtraNotificationListenerComponentName, new ComponentName(this, "io.github.jasonpretorius559.kinelyric.Listener").FlattenToString()))) return; Open(new Intent(Settings.ActionNotificationListenerSettings));
    }
    bool Open(Intent what) { try { StartActivity(what); return true; } catch (ActivityNotFoundException) { return false; } }

    // ---- looks, themes and settings --------------------------------------------------------------------------------
    void Sheet(bool settings)
    {
        Close(); touched = Player.Wall; var shade = new FrameLayout(this) { Clickable = true, ContentDescription = "Close" }; shade.SetBackgroundColor(Color.Argb(settings ? 90 : 0, 0, 0, 0)); shade.Click += (_, _) => { Close(); touched = Player.Wall; }; var box = Column(); box.Clickable = true; box.Background = Round(Color.Argb(246, 17, 18, 22), 24, true); box.SetPadding(Px(18), Px(16), Px(18), insetBottom + Px(10));
        var size = Resources!.DisplayMetrics!; bool wide = size.WidthPixels > size.HeightPixels; int most = (int)((settings ? .8 : wide ? .8 : .46) * size.HeightPixels);
        if (settings) box.AddView(Scrolled(SettingsList(), most)); else { box.AddView(Looks()); box.AddView(ThemeList(wide ? 5 : 3, most - Px(70)), new LinearLayout.LayoutParams(-1, most - Px(70))); }
        shade.AddView(box, new FrameLayout.LayoutParams(wide && settings ? Px(460) : -1, -2, GravityFlags.Bottom | GravityFlags.CenterHorizontal)); root.AddView(shade, new FrameLayout.LayoutParams(-1, -1)); sheet = shade; box.TranslationY = Px(60); box.Alpha = 0; box.Animate()!.TranslationY(0)!.Alpha(1)!.SetDuration(180)!.Start();
    }
    View Scrolled(View inside, int most) { var s = new Tall(this, most); s.AddView(inside); return s; }
    sealed class Tall(Context c, int most) : ScrollView(c) { protected override void OnMeasure(int w, int h) => base.OnMeasure(w, MeasureSpec.MakeMeasureSpec(most, MeasureSpecMode.AtMost)); }
    View Looks()
    {
        var line = new LinearLayout(this); var all = new List<TextView>(); line.SetPadding(0, 0, 0, Px(12)); foreach (string look in Player.Styles) { var x = Text(look, 15, "Strong"); x.Gravity = GravityFlags.Center; x.Click += (_, _) => { host.prefs.Style = look; host.Save(); Mark(); }; all.Add(x); line.AddView(x, new LinearLayout.LayoutParams(0, Px(46), 1) { LeftMargin = all.Count > 1 ? Px(8) : 0 }); } Mark(); return line;
        void Mark() { foreach (var x in all) { bool on = x.Text == host.prefs.Style; x.SetTextColor(on ? Color.Black : Color.White); x.Background = Round(on ? Color.White : Color.Argb(30, 255, 255, 255), 14); x.Selected = on; } }
    }
    View ThemeList(int across, int tall)
    {
        var grid = new GridView(this) { NumColumns = across, Adapter = new Cards(this), VerticalScrollBarEnabled = false }; grid.SetVerticalSpacing(Px(8)); grid.SetHorizontalSpacing(Px(8)); grid.SetSelector(Android.Resource.Color.Transparent); grid.ItemClick += (_, e) => { host.Wear(Player.Themes[e.Position]); ((BaseAdapter)grid.Adapter!).NotifyDataSetChanged(); }; int at = Array.IndexOf(Player.Themes, host.worn); if (at > across * 2) grid.SetSelection(at - across); return grid;
    }
    /// <summary>Every theme as its name in its own lettering and colours.</summary>
    sealed class Cards(Home home) : BaseAdapter
    {
        public override int Count => Player.Themes.Length; public override Java.Lang.Object? GetItem(int position) => null; public override long GetItemId(int position) => position;
        public override View GetView(int position, View? old, ViewGroup? parent)
        {
            var t = Player.Themes[position]; var d = Player.DressOf(t, "Lines"); var x = old as TextView ?? home.Text("", 17, "Text"); x.Text = t.Name; x.SetTypeface(Faces.Of(d.Face), TypefaceStyle.Normal); x.SetTextSize(Android.Util.ComplexUnitType.Dip, 18 * Faces.Fit(d.Face)); x.SetTextColor(d.Light ? d.Ink : d.Lit); x.Gravity = GravityFlags.Center; x.SetHeight(home.Px(62)); x.SetPadding(home.Px(4), 0, home.Px(4), 0); x.SetMaxLines(2);
            var back = new GradientDrawable(GradientDrawable.Orientation.TrBl, [Ease.Mix(d.Low, d.Mid, .8), d.Low.ToArgb(), d.Low.ToArgb()]); back.SetCornerRadius(home.Px(t.Round ? 14 : 3)); bool on = ReferenceEquals(t, home.host.worn); back.SetStroke(home.Px(on ? 3 : 1), on ? Color.White : Color.Argb(40, 255, 255, 255)); x.Background = back; x.ContentDescription = t.Name + (on ? ", selected" : ""); return x;
        }
    }
    View SettingsList()
    {
        var list = Column(); var h = Text("Settings", 22, "Inter"); h.SetPadding(0, 0, 0, Px(8)); list.AddView(h);
        TextView value = Text("", 15, "Strong"); value.Gravity = GravityFlags.Center; void Say() => value.Text = host.prefs.Offset.ToString("+0.0 s;-0.0 s;0.0 s", System.Globalization.CultureInfo.InvariantCulture); Say(); void Move(double by) { host.prefs.Offset = Math.Clamp(Math.Round(host.prefs.Offset + by, 1), -5, 5); host.Save(); Say(); } var timing = new LinearLayout(this); timing.AddView(Small("−", "Lyrics later", () => Move(-.1)), new LinearLayout.LayoutParams(Px(46), Px(44))); timing.AddView(value, new LinearLayout.LayoutParams(Px(68), Px(44))); timing.AddView(Small("+", "Lyrics earlier", () => Move(.1)), new LinearLayout.LayoutParams(Px(46), Px(44)));
        Line("Timing", "With Bluetooth the sound arrives late. Use − until the words match.", timing); Turn("Pronunciation underneath", "For songs in Korean, Japanese, Russian or Greek", (host.prefs.Second & 1) != 0, on => host.prefs.Second = host.prefs.Second & ~1 | (on ? 1 : 0)); Turn("Meaning underneath", "When the lyric site has a translation", (host.prefs.Second & 2) != 0, on => host.prefs.Second = host.prefs.Second & ~2 | (on ? 2 : 0)); Turn("Hide strong language", "English only", host.prefs.Clean, on => host.prefs.Clean = on);
        Turn("Find lyrics online", "Sends the song's name, artist and length to the lyric sites. Lyrics found once stay on this phone.", host.prefs.Online, host.SetOnline); list.AddView(Wide("Notification access", false, Ask)); list.AddView(Wide(host.demo ? "Stop the demo" : "Try a demo", false, () => { Close(); host.Demo(!host.demo); })); var about = Text("Kinelyric for Android " + Player.Current + ", a test version", 13, "Text"); about.SetTextColor(Color.Argb(150, 255, 255, 255)); about.SetPadding(0, Px(10), 0, Px(4)); about.Gravity = GravityFlags.Center; list.AddView(about, new LinearLayout.LayoutParams(-1, -2)); return list;
        LinearLayout Line(string title, string note, View end) { var row = new LinearLayout(this); row.SetGravity(GravityFlags.CenterVertical); row.SetPadding(0, Px(8), 0, Px(8)); row.SetMinimumHeight(Px(56)); var words = Column(); words.AddView(Text(title, 16, "Strong")); var n = Text(note, 13, "Text"); n.SetTextColor(Color.Argb(170, 255, 255, 255)); words.AddView(n); row.AddView(words, new LinearLayout.LayoutParams(0, -2, 1) { RightMargin = Px(12) }); row.AddView(end); list.AddView(row); return row; }
        void Turn(string title, string note, bool on, Action<bool> set) { var s = new Switch(this) { Checked = on, ContentDescription = title }; s.CheckedChange += (_, e) => { set(e.IsChecked); host.Save(); }; Line(title, note, s).Click += (_, _) => s.Toggle(); }
        View Small(string text, string said, Action act) { var x = Text(text, 20, "Strong"); x.Gravity = GravityFlags.Center; x.ContentDescription = said; x.Background = Round(Color.Argb(30, 255, 255, 255), 12); x.Click += (_, _) => act(); return x; }
    }

    // ---- pieces ----------------------------------------------------------------------------------------------------
    internal int Px(double x) => (int)Math.Round(x * dp);
    LinearLayout Column() => new(this) { Orientation = Orientation.Vertical };
    TextView Text(string text, float size, string face) { var x = new TextView(this) { Text = text }; x.SetTextSize(Android.Util.ComplexUnitType.Sp, size); x.SetTypeface(Faces.Of(face), TypefaceStyle.Normal); x.SetTextColor(Color.White); return x; }
    GradientDrawable Round(Color c, double r, bool top = false) { var x = new GradientDrawable(); x.SetColor(c); float q = Px(r); if (top) x.SetCornerRadii([q, q, q, q, 0, 0, 0, 0]); else x.SetCornerRadius(q); return x; }
    View Wide(string text, bool bright, Action act) { var x = Text(text, 16, "Strong"); x.Gravity = GravityFlags.Center; x.SetTextColor(bright ? Color.Black : Color.White); x.Background = Round(bright ? Color.White : Color.Argb(30, 255, 255, 255), 14); x.Click += (_, _) => act(); x.LayoutParameters = new LinearLayout.LayoutParams(-1, Px(48)) { BottomMargin = Px(10) }; return x; }
    readonly List<Sign> signs = new(); Sign Button(string kind, string said, Action act) { var x = new Sign(this) { Kind = kind, ContentDescription = said }; x.Click += (_, _) => { touched = Player.Wall; act(); }; signs.Add(x); return x; }
    sealed class Insets(Home home) : Java.Lang.Object, View.IOnApplyWindowInsetsListener
    {
        public WindowInsets OnApplyWindowInsets(View v, WindowInsets all)
        {
            int left, right; if (OperatingSystem.IsAndroidVersionAtLeast(30)) { var x = all.GetInsets(WindowInsets.Type.SystemBars() | WindowInsets.Type.DisplayCutout()); (home.insetTop, home.insetBottom, left, right) = (x.Top, x.Bottom, x.Left, x.Right); }
#pragma warning disable CA1422
            else (home.insetTop, home.insetBottom, left, right) = (all.SystemWindowInsetTop, all.SystemWindowInsetBottom, all.SystemWindowInsetLeft, all.SystemWindowInsetRight);
#pragma warning restore CA1422
            home.insetSide = Math.Max(left, right); int side = home.insetSide; home.head.SetPadding(home.Px(22) + side, home.insetTop + home.Px(10), home.Px(22) + side, home.Px(8)); home.foot.SetPadding(home.Px(14) + side, 0, home.Px(14) + side, home.insetBottom + home.Px(4)); home.stage.Above = home.insetTop + home.Px(64); home.stage.Below = home.insetBottom + home.Px(82); home.stage.Mind(); return all;
        }
    }

    /// <summary>A button drawn as a sign.</summary>
    sealed class Sign : View
    {
        readonly Paint p = new(PaintFlags.AntiAlias); string kind = ""; public string Kind { get => kind; set { if (kind == value) return; kind = value; Invalidate(); } }
        public Color Ink { set { p.Color = value; Invalidate(); } }
        public Sign(Context c) : base(c) { Clickable = Focusable = true; var v = new Android.Util.TypedValue(); c.Theme!.ResolveAttribute(Android.Resource.Attribute.SelectableItemBackgroundBorderless, v, true); SetBackgroundResource(v.ResourceId); }
        protected override void OnDraw(Canvas c)
        {
            float u = Width / 52f, m = Width / 2f, n = Height / 2f; using var o = new Path(); void Wedge(float x, int way) { o.MoveTo(m + x * u, n - 9 * u); o.LineTo(m + (x + 13 * way) * u, n); o.LineTo(m + x * u, n + 9 * u); o.Close(); } void Bar(float x, float y, float w, float h, float r = 1) => c.DrawRoundRect(m + x * u, n + y * u, m + (x + w) * u, n + (y + h) * u, r * u, r * u, p);
            switch (kind)
            {
                case "Play": o.MoveTo(m - 8 * u, n - 12 * u); o.LineTo(m + 12 * u, n); o.LineTo(m - 8 * u, n + 12 * u); o.Close(); break; case "Pause": Bar(-9, -11, 6, 22, 1.5f); Bar(3, -11, 6, 22, 1.5f); break;
                case "Next": Wedge(-9, 1); Bar(5, -9, 3, 18); break; case "Back": Wedge(9, -1); Bar(-8, -9, 3, 18); break; case "More": foreach (int y in new[] { -8, 0, 8 }) c.DrawCircle(m, n + y * u, 2.3f * u, p); break;
                case "Looks": Bar(-11, -9, 22, 4, 2); p.Alpha = 150; Bar(-11, -2, 15, 4, 2); p.Alpha = 90; Bar(-11, 5, 18, 4, 2); p.Alpha = 255; break;
            }
            c.DrawPath(o, p);
        }
    }
    sealed class Progress(Context c) : View(c)
    {
        readonly Paint p = new(PaintFlags.AntiAlias); (Color On, Color Off) tone = (Color.White, Color.Gray); float at; public (Color On, Color Off) Tone { set { tone = value; Invalidate(); } } public float At { set { if (Math.Abs(at - value) * Math.Max(1, Width) < .5) return; at = Math.Clamp(value, 0, 1); Invalidate(); } }
        protected override void OnDraw(Canvas c) { float d = Resources!.DisplayMetrics!.Density, y = Height / 2f, l = 8 * d, r = Width - 8 * d; p.Color = tone.Off; c.DrawRoundRect(l, y - 1.5f * d, r, y + 1.5f * d, 2 * d, 2 * d, p); p.Color = tone.On; c.DrawRoundRect(l, y - 1.5f * d, l + (r - l) * at, y + 1.5f * d, 2 * d, 2 * d, p); }
    }
}
