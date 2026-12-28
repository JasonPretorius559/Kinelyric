using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Luma;

/// <summary>A look decides how the words move. A theme decides what everything is made of: lettering, colours, pattern and finish.</summary>
public partial class Player
{
    /// <summary>The ones that come with the app, and after them the ones made here.</summary>
    static Theme[] Themes = BuiltIn;
    static string[] ThemeKinds => ["All", .. Themes.Select(x => x.Kind).Distinct()];
    static Theme ThemeOf(string? name) => (name == Draft ? drafted : null) ?? Themes.FirstOrDefault(x => x.Name == name) ?? Themes[0];

    // ---- dressing ----------------------------------------------------------------------------------------------
    static Theme worn = Themes[0];
    static Look[] Looks = Plain.Select(x => Dress(x, Themes[0])).ToArray();
    static Look Dress(Look look, Theme t)
    {
        // The editor has a page and colours of its own, whatever is around it.
        if (look.Name == "Code") return look with { Face = "Mono", Round = t.Round };
        if (t.Classic) return look with { Face = look.Name switch { "Sigil" => "Blade", "Tag" => "Spray", _ => "Inter" }, Finish = look.Name == "Sigil" ? "Chrome" : "" };
        if (t.Name == "Cybersigil" && Sharp.TryGetValue(look.Name, out var s))
            return look with { Card = "#" + s.Card, Ink = "#" + t.Ink, Lit = "#" + s.Lit, Rest = "#" + t.Rest, Field = [s.Card, Hex(Ease.Mix(Colors.Black, Shade(s.Lit), .36))[1..], "030304"], Face = s.Face, Finish = s.Metal ? "Chrome" : "", Pattern = t.Pattern, Round = false };
        return look with { Card = "#" + t.Tones[0], Ink = "#" + t.Ink, Lit = "#" + t.Lit, Rest = "#" + t.Rest, Field = t.Tones, Face = t.Face, Finish = t.Finish, Pattern = t.Pattern, Round = t.Round };
    }
    /// <summary>Cybersigil gives every look lettering and a colour of its own.</summary>
    static readonly Dictionary<string, (string Face, bool Metal, string Card, string Lit)> Sharp = new()
    {
        ["Sigil"] = ("Blade", true, "08090B", "DCE6F2"), ["Tag"] = ("Spray", false, "0B0B0C", "B8FF2E"), ["Lines"] = ("Blade", true, "0A0B0E", "B8FF2E"), ["Verse"] = ("Brush", false, "0D0A12", "C9A6FF"), ["Sweep"] = ("Spray", false, "0B0D0A", "B8FF2E"),
        ["Haze"] = ("Brush", false, "0C0E11", "CFE0F0"), ["Tide"] = ("Drip", false, "08101A", "39C6FF"), ["Thread"] = ("Spray", false, "0B0B0D", "B8FF2E"), ["Skyline"] = ("Blade", false, "0D0A0F", "FF3B5C"), ["Departures"] = ("Spray", false, "08080A", "FFC21F"),
        ["Labels"] = ("Spray", false, "0D0D0B", "B8FF2E"), ["Poster"] = ("Brush", false, "0E0506", "FF2A3D"), ["Marquee"] = ("Blade", true, "08090D", "8FE3FF"), ["Embers"] = ("Brush", false, "0E0705", "FF6A1F"), ["Fisheye"] = ("Blade", true, "07080B", "B8FF2E"),
        ["Warp"] = ("Spray", false, "0C060D", "FF4FC3"), ["Lens"] = ("Blade", true, "07100F", "5CF0D0"), ["Fishbowl"] = ("Spray", false, "0A0D0C", "39C6FF"), ["Slots"] = ("Blade", false, "0E0608", "FF2A3D"), ["Vinyl"] = ("Drip", false, "0B0A09", "FF6A1F"), ["Rose"] = ("Blade", false, "100509", "FF2A55"),
        ["Constellation"] = ("Blade", true, "070812", "C6D4FF"), ["Branches"] = ("Brush", false, "070B07", "9BE15D"), ["Web"] = ("Blade", true, "08090A", "E8EEF5"), ["Flash"] = ("Drip", false, "0B0C06", "D7FF2E"), ["Moments"] = ("Spray", false, "0A0812", "A56BFF")
    };
    static Color Shade(string hex) { int v = Convert.ToInt32(hex.TrimStart('#'), 16); return Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v); }
    static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
    static double Glow(Color c) => (.3 * c.R + .59 * c.G + .11 * c.B) / 255;
    static Color Lift(Color c, double least) { for (int n = 0; n < 30 && Glow(c) < least; n++) c = Ease.Mix(c, Colors.White, .1); return c; }
    static Color Sink(Color c, double most) { for (int n = 0; n < 30 && Glow(c) > most; n++) c = Ease.Mix(c, Colors.Black, .1); return c; }

    /// <summary>Puts a theme on everything: the looks, the window, the tray panel and the small player.</summary>
    void Wear()
    {
        worn = ThemeOf(Dressed); Looks = Plain.Select(x => Dress(x, worn)).ToArray(); lookGrid = null; Color low = Shade(worn.Tones[0]), ink = Shade(worn.Ink);
        if (worn.Classic) (room, glassy) = (null, Glass);
        else
        {
            string M(Color a, Color b, double k) => Hex(Ease.Mix(a, b, k)); bool light = worn.Light; var page = light ? Ease.Mix(low, Colors.White, .45) : Ease.Mix(low, Colors.Black, .35); var text = light ? Sink(ink, .25) : Lift(ink, .8); var link = light ? Sink(Shade(worn.Lit), .36) : Lift(Shade(worn.Lit), .5);
            room = new(Hex(page), M(page, light ? low : Colors.Black, light ? .6 : .3), light ? M(page, Colors.White, .6) : M(page, Colors.White, .05), M(page, text, .15), Hex(text), M(page, text, light ? .72 : .64), "#26" + Hex(link)[1..], M(page, text, .1), light ? "#FFFFFF" : M(page, text, .24), Hex(link));
            var night = Ease.Mix(light ? ink : low, Colors.Black, light ? .55 : .5); glassy = Glass with { Side = "#C8" + Hex(night)[1..], Chosen = "#33" + Hex(Lift(Shade(worn.Lit), .5))[1..] };
        }
        if (Application.Current is { } app)
        {
            var r = app.Resources; foreach (int n in new[] { 9, 10, 12, 14, 17, 26, 27, 28 }) r["R" + n] = Cut(n); r["Knob"] = new CornerRadius(worn.Round ? 12 : 1); r["RingRadius"] = worn.Round ? 11.0 : 2.0; r["PressRadius"] = worn.Round ? 16.0 : 2.0;
            r["Lit"] = Brush(worn.Classic ? "#1E8E4E" : room!.Link); r["Ring"] = Brush(worn.Classic ? "#0A84FF" : room!.Link); r["Quiet"] = Brush(worn.Classic ? "#C4D0D5" : Hex(Lift(Shade(worn.Rest), .6))); r["Off"] = Brush(worn.Classic ? "#8E8E93" : Hex(Ease.Mix(Shade(room!.Page), Shade(room.Text), .4)));
            r["Mark1"] = worn.Classic ? Shade("F2A65A") : Lift(Shade(worn.Lit), .3); r["Mark2"] = worn.Classic ? Shade("1F5F6B") : Ease.Mix(low, Colors.Black, .3);
        }
        if (studio == null) return;
        Corners(); double at = scroll?.VerticalOffset ?? 0; Build(); if (tab == 0) return; scroll!.UpdateLayout(); scroll.ScrollToVerticalOffset(at);
    }
    static Tones? room; static Tones glassy = Glass;
    static Tones Glassy => glassy;
    /// <summary>Some themes are cut nearly square.</summary>
    static CornerRadius Cut(double wanted) => new(worn.Round ? wanted : Math.Min(wanted, 2));
    /// <summary>The colour of whatever is chosen, and the writing on it.</summary>
    static string Acid => room?.Link ?? "#0A6CDB";
    static string AcidInk => room == null ? "#FFFFFF" : Glow(Shade(Acid)) > .5 ? "#0B0B0E" : "#FFFFFF";
    /// <summary>The same over the lyrics, where it is always dark.</summary>
    static string Bright => worn.Classic ? "#FFFFFF" : Hex(Lift(Shade(worn.Lit), .5));
    static string Tinted(string hex) => worn.Classic ? hex : Hex(Ease.Mix(Shade(worn.Tones[0]), worn.Light ? Shade(worn.Ink) : Colors.White, worn.Light ? .7 : .14));
    static readonly Color Panelled = Shade("12262E");
    static Color PanelColour => worn.Classic ? Panelled : Ease.Mix(worn.Light ? Shade(worn.Ink) : Shade(worn.Tones[0]), Colors.Black, .35);
    TextBlock Headline(string text, double size, string hex)
    {
        var x = Label(text, size, hex, true); if (worn.Classic || worn.Face == "Inter") { x.FontWeight = FontWeights.Bold; return x; }
        x.FontWeight = FontWeights.Normal; x.FontFamily = Shape.Named(worn.Face); x.FontSize = size * 1.35 * Shape.Fit(worn.Face); return x;
    }
    void Choose(Theme t)
    {
        // A theme brings its own colours and scene, so ones picked earlier step aside. Classic goes back to the album's.
        var fresh = new Preferences(); prefs.Theme = t.Name; if (vibed != null) { vibed = t.Name; vibedFor = title + "|" + artist; } prefs.Font = fresh.Font; (prefs.Text, prefs.Accent, prefs.Secondary) = (fresh.Text, fresh.Accent, fresh.Secondary); prefs.Auto = t.Classic; if (prefs.Backdrop < 2) prefs.Backdrop = t.Classic ? 1 : 0;
        Apply();
    }

    // ---- where the theme's own scene is on show ----------------------------------------------------------------
    bool StageCover => coverScene != null && (worn.Classic || prefs.Backdrop == 1);
    bool OnSky(LyricView v) => v.Sample ? !StageCover : v.Wall && (prefs.Backdrop == 0 || prefs.Backdrop == 1 && coverScene == null);
    /// <summary>Writing laid straight on the scene, such as the clock of the lock view.</summary>
    string SceneInk(bool stage) => worn.Light && (stage ? !StageCover : prefs.Backdrop == 0 || prefs.Backdrop == 1 && coverScene == null) ? "#" + worn.Ink : "#FFFFFF";

    // ---- picker ------------------------------------------------------------------------------------------------
    string kind = "All"; UniformGridOf? themeGrid;
    sealed class UniformGridOf : System.Windows.Controls.Primitives.UniformGrid { public readonly List<Action> Fresh = new(); public int Made; }
    void ThemesPage()
    {
        if (making != null) { MakerPage(); return; }
        var kinds = ThemeKinds; if (!kinds.Contains(kind)) kind = "All"; Heading("Themes", Themes.Length + " themes. Each one works with every look.", Segments(kinds, Array.IndexOf(kinds, kind), n => { kind = kinds[n]; RefreshStudio(); })); ThemeTools();
        var grid = themeGrid ??= new() { Columns = 3, Margin = new Thickness(-11, 0, -11, 0) }; if (grid.Parent is System.Windows.Controls.Panel p) p.Children.Remove(grid); page!.Children.Add(grid);
        foreach (var fresh in grid.Fresh) fresh(); More();
        // A few cards at a time, so the page opens at once.
        void More()
        {
            for (int n = 0; (n < 6 || !Glide.On) && grid.Made < Themes.Length; n++) AddTheme(grid, Themes[grid.Made++]);
            if (grid.Made < Themes.Length) After(12, () => { if (studio != null && themeGrid == grid && tab == 5) More(); });
        }
    }
    void AddTheme(UniformGridOf grid, Theme t)
    {
        var view = new LyricView { Host = this, ClipToBounds = true, Skin = t.Name }; var figure = Patterns.Shown(); var both = new Grid(); both.Children.Add(figure); both.Children.Add(view); var art = new Border { Height = 150, Child = both };
        art.SizeChanged += (_, _) => { double r = t.Round ? 17 : 2; art.Clip = new RectangleGeometry(new Rect(art.RenderSize), r, r); };
        var ring = new Border { Child = art, BorderThickness = new Thickness(3), CornerRadius = new CornerRadius(t.Round ? 23 : 4), Padding = new Thickness(3) }; var name = Label(t.Name, 16, "#FFFFFF", true); name.Margin = new Thickness(8, 6, 8, 0);
        if (t.Face != "Inter") { name.FontFamily = Shape.Named(t.Face); name.FontWeight = FontWeights.Normal; name.FontSize = 21 * Shape.Fit(t.Face); } name.TextWrapping = TextWrapping.NoWrap;
        var line = new Border { Height = 32, Child = name }; var stack = new StackPanel(); stack.Children.Add(ring); stack.Children.Add(line);
        var card = Flat(stack, () => Choose(t), "#00FFFFFF", "#FFFFFF", 24, double.NaN); card.HorizontalContentAlignment = HorizontalAlignment.Stretch; card.Padding = new Thickness(0, 0, 0, 6);
        var cell = new Grid { Margin = new Thickness(5, 0, 5, 10) }; cell.Children.Add(card); grid.Children.Add(cell);
        cell.MouseEnter += (_, _) => Hover(true); cell.MouseLeave += (_, _) => Hover(false); grid.Fresh.Add(Fresh); Fresh();
        void Hover(bool on) { if (on) hovered = view; else if (hovered == view) hovered = null; view.Live = on; view.InvalidateVisual(); Pace(); }
        void Fresh()
        {
            bool on = worn == t; cell.Visibility = kind == "All" || t.Kind == kind ? Visibility.Visible : Visibility.Collapsed; ring.BorderBrush = on ? Brush(Acid) : Brushes.Transparent; name.Foreground = Brush(tone.Text); card.BorderBrush = Glow(Shade(tone.Text)) > .5 ? Brushes.White : Brushes.Black;
            AutomationProperties_SetName(card, t.Name + (on ? ", selected" : "")); if (view.Tile == prefs.Style && !view.Live) return; view.Live = false;
            var look = Dress(Plain.First(x => x.Name == prefs.Style), t); view.Tile = prefs.Style; view.Margin = Inset(prefs.Style); art.Background = Wash(look, t.Classic); Patterns.Lay(figure, Bare(prefs.Style) ? "" : look.Pattern, Array.IndexOf(Styles, prefs.Style), look.Lit, t.Light); view.InvalidateVisual();
        }
    }
    static void AutomationProperties_SetName(DependencyObject x, string name) => System.Windows.Automation.AutomationProperties.SetName(x, name);
    static bool Bare(string style) => style is "Sigil" or "Fisheye" or "Warp" or "Web" or "Branches" or "Code";
    static Thickness Inset(string style) => new(style is "Poster" or "Tide" or "Marquee" or "Fishbowl" or "Fisheye" or "Warp" or "Sigil" ? 0 : 14, 0, style is "Poster" or "Tide" or "Marquee" or "Fishbowl" or "Fisheye" or "Warp" or "Sigil" ? 0 : 14, 0);
    /// <summary>A small likeness of the scene for a card.</summary>
    static Brush Wash(Look look, bool plain)
    {
        var low = Shade(look.Card); if (plain) { var flat = new SolidColorBrush(low); flat.Freeze(); return flat; }
        var b = new RadialGradientBrush(Ease.Mix(low, Shade(look.Field[1]), .82), low) { Center = new(.88, .1), GradientOrigin = new(.88, .1), RadiusX = .62, RadiusY = .8 }; b.Freeze(); return b;
    }
}

/// <summary>Still patterns to lie behind the lyrics, drawn on a field 320 by 180.</summary>
static class Patterns
{
    static readonly Dictionary<string, Geometry> made = new();
    public static System.Windows.Shapes.Path Shown() => new() { IsHitTestVisible = false, CacheMode = new BitmapCache() };
    public static void Lay(System.Windows.Shapes.Path path, string kind, int figure, string colour, bool light)
    {
        path.Visibility = kind == "" ? Visibility.Collapsed : Visibility.Visible; if (kind == "") return;
        bool sigil = kind == "Sigil"; path.Stretch = sigil ? Stretch.Uniform : Stretch.UniformToFill; path.Margin = new Thickness(sigil ? 8 : 0); path.HorizontalAlignment = HorizontalAlignment.Center; path.VerticalAlignment = VerticalAlignment.Center;
        path.Data = sigil ? Sigils.Of(figure + 40, figure % 3 == 1).Outline : Of(kind); if (sigil) { path.Fill = Sigils.Steel(.17); return; }
        double strength = kind is "Stars" or "Snow" ? .55 : kind is "Splat" or "Petals" or "Leaves" ? .2 : kind is "Rule" or "Plan" ? .24 : kind == "Scan" ? .09 : .13; var c = (Color)ColorConverter.ConvertFromString(colour); if (light) strength *= .8; c.A = (byte)(255 * strength); var b = new SolidColorBrush(c); b.Freeze(); path.Fill = b;
    }
    static Geometry Of(string kind)
    {
        if (made.TryGetValue(kind, out var held)) return held;
        var random = new Random(kind.Sum(x => x * 31)); double R(double a, double b) => a + (b - a) * random.NextDouble(); var g = new StreamGeometry { FillRule = FillRule.Nonzero };
        using (var o = g.Open())
        {
            void Shape(params Point[] p) { o.BeginFigure(p[0], true, true); o.PolyLineTo(p.Skip(1).ToArray(), false, false); }
            void Bar(double x, double y, double w, double h) => Shape(new(x, y), new(x + w, y), new(x + w, y + h), new(x, y + h));
            void Disc(double x, double y, double r) { o.BeginFigure(new(x - r, y), true, true); o.ArcTo(new(x + r, y), new(r, r), 0, false, SweepDirection.Clockwise, false, false); o.ArcTo(new(x - r, y), new(r, r), 0, false, SweepDirection.Clockwise, false, false); }
            void Stroke(Func<double, Point> at, double thick, int steps = 48)
            {
                var a = new List<Point>(); var b = new List<Point>(); for (int i = 0; i <= steps; i++) { double u = i / (double)steps; var p = at(u); var v = at(u + .001) - at(u - .001); v.Normalize(); var n = new Vector(-v.Y, v.X) * thick / 2; a.Add(p + n); b.Add(p - n); }
                b.Reverse(); Shape(a.Concat(b).ToArray());
            }
            void Leaf(double x, double y, double size, double turn, double fat) { Vector d = new(Math.Cos(turn) * size, Math.Sin(turn) * size), n = new(-d.Y * fat, d.X * fat); var p = new Point(x, y); o.BeginFigure(p, true, true); o.QuadraticBezierTo(p + d * .45 + n, p + d, false, true); o.QuadraticBezierTo(p + d * .45 - n, p, false, true); }
            // The corners hold every pattern to the same field.
            Bar(0, 0, .01, .01); Bar(319.99, 179.99, .01, .01);
            switch (kind)
            {
                case "Sun":
                    for (int i = 0; i < 9; i++) { double top = 30 + i * 9.6, tall = 9.6 - i * .85; Stripe(top, tall); }
                    void Stripe(double y, double h) { var l = new List<Point>(); var r = new List<Point>(); for (int n = 0; n <= 5; n++) { double yy = y + h * n / 5, dx = Math.Sqrt(Math.Max(0, 48 * 48 - (yy - 78) * (yy - 78))); l.Add(new(214 - dx, yy)); r.Add(new(214 + dx, yy)); } r.Reverse(); Shape(l.Concat(r).ToArray()); }
                    for (int i = 0; i < 9; i++) { double y = 118 + 62 * Math.Pow(i / 9.0, 1.9); Bar(0, y, 320, .35 + i * .09); }
                    for (int i = -16; i <= 16; i++) { double x = 160 + i * 11, far = 160 + i * 52; Shape(new(x - .2, 118), new(x + .2, 118), new(far + .9, 180), new(far - .9, 180)); }
                    break;
                case "Dots": for (int y = 0; y < 23; y++) for (int x = 0; x < 41; x++) { double px = x * 8 + (y % 2) * 4, py = y * 8, r = 3.4 * Math.Clamp((px / 320 + py / 180) / 2 * 1.5 - .5, 0, 1); if (r > .25) Disc(px, py, r); } break;
                case "Stars": for (int i = 0; i < 130; i++) Disc(R(0, 320), R(0, 180), .22 + .55 * Math.Pow(R(0, 1), 4)); for (int i = 0; i < 7; i++) { double x = R(20, 300), y = R(15, 165), s = R(2, 5); Shape(new(x, y - s), new(x + s * .1, y - s * .1), new(x + s, y), new(x + s * .1, y + s * .1), new(x, y + s), new(x - s * .1, y + s * .1), new(x - s, y), new(x - s * .1, y - s * .1)); } break;
                case "Snow": for (int i = 0; i < 120; i++) Disc(R(0, 320), R(0, 180), .3 + 1.5 * Math.Pow(R(0, 1), 5)); break;
                case "Scan": for (int y = 0; y < 180; y += 2) Bar(0, y, 320, .9); break;
                case "Rays": for (int i = 0; i < 24; i += 2) { double a = i * Math.Tau / 24, b = (i + 1) * Math.Tau / 24; Shape(new(235, 60), new(235 + 700 * Math.Cos(a), 60 + 700 * Math.Sin(a)), new(235 + 700 * Math.Cos(b), 60 + 700 * Math.Sin(b))); } break;
                case "Waves": for (int i = 0; i < 11; i++) { double y = 96 + i * 8.4, tall = 3 + i * .7, phase = i * 1.1; Stroke(u => new(u * 340 - 10, y + Math.Sin(u * (9 + i * .4) + phase) * tall), .5 + i * .13); } break;
                case "Petals": for (int i = 0; i < 34; i++) { double x = R(0, 320), y = R(0, 180), s = R(5, 14), t = R(0, 6.28); Leaf(x, y, s, t, .5); if (i % 5 == 0) for (int n = 1; n < 5; n++) Leaf(x, y, s, t + n * Math.Tau / 5, .5); } break;
                case "Leaves": for (int i = 0; i < 9; i++) { double x = R(0, 320), y = R(110, 190), lean = R(-.5, .5), tall = R(50, 110); Point At(double u) => new(x + lean * tall * u * u, y - tall * u); Stroke(At, .9, 20); for (int n = 1; n < 9; n++) foreach (int side in new[] { -1, 1 }) { var p = At(n / 9.0); Leaf(p.X, p.Y, 13 * (1.1 - n / 11.0), -Math.PI / 2 + lean + side * .9, .3); } } break;
                case "Splat":
                    for (int i = 0; i < 8; i++)
                    {
                        double x = R(0, 320), y = R(0, 180), r = R(6, 22); int n = 90; var bumps = Enumerable.Range(0, 11).Select(_ => (At: R(0, 6.28), Out: R(.15, .95), Wide: R(.07, .2))).ToArray(); double k = R(0, 9);
                        Shape(Enumerable.Range(0, n).Select(q => { double a = q * Math.Tau / n, d = .62 + .06 * Math.Sin(a * 3 + k); foreach (var b in bumps) { double off = Math.Abs(Math.IEEERemainder(a - b.At, Math.Tau)) / b.Wide; d += b.Out * .6 * Math.Exp(-off * off); } return new Point(x + r * d * Math.Cos(a), y + r * d * Math.Sin(a)); }).ToArray());
                        foreach (var b in bumps) { double d = r * (1 + b.Out * R(.7, 1.6)); Disc(x + d * Math.Cos(b.At), y + d * Math.Sin(b.At), r * R(.03, .12)); }
                        for (int q = 0; q < 14; q++) { double a = R(0, 6.28), d = r * R(1.2, 3); Disc(x + d * Math.Cos(a), y + d * Math.Sin(a), R(.2, 1)); }
                    }
                    break;
                case "Rule": for (int y = 24; y < 180; y += 12) Bar(0, y, 320, .45); Bar(30, 0, .6, 180); Bar(32, 0, .3, 180); break;
                case "Plan": for (int x = 0; x <= 320; x += 8) Bar(x, 0, x % 40 == 0 ? .5 : .16, 180); for (int y = 0; y <= 180; y += 8) Bar(0, y, 320, y % 40 == 0 ? .5 : .16); break;
                case "Check": for (int y = 0; y < 4; y++) for (int x = 0; x < 27; x++) if ((x + y) % 2 == 0) { Bar(x * 12, 132 + y * 12, 12, 12); } break;
                case "Bubbles": for (int i = 0; i < 20; i++) { double x = R(0, 320), y = R(0, 180), r = R(3, 22); Stroke(u => new(x + r * Math.Cos(u * Math.Tau), y + r * Math.Sin(u * Math.Tau)), Math.Max(.7, r * .09)); Stroke(u => new(x + r * .7 * Math.Cos(3.5 + u), y + r * .7 * Math.Sin(3.5 + u)), Math.Max(.6, r * .1), 12); } break;
                case "Fans": for (int y = 0; y < 6; y++) for (int x = -1; x < 9; x++) { double px = x * 40 + (y % 2) * 20 + 20, py = 30 + y * 30; for (int n = 1; n <= 4; n++) { double r = n * 5; Stroke(u => new(px - r * Math.Cos(u * Math.PI), py - r * Math.Sin(u * Math.PI)), .5, 20); } } break;
                case "Stripes": for (int i = 0; i < 5; i++) { double lift = i * 11; Stroke(u => new(u * 340 - 10, 176 - lift - 74 / (1 + Math.Exp(-(u - .55) * 16))), 6.5); } break;
                case "Rain": for (int i = 0; i < 150; i++) { double x = R(0, 330), y = R(-10, 180), l = R(4, 18), t = R(.12, .5); Shape(new(x, y), new(x + t, y), new(x + t - l * .12, y + l), new(x - l * .12, y + l)); } break;
                case "Bars": for (int i = 0; i < 46; i++) Bar(R(-20, 300), R(0, 180), R(8, 90), Math.Pow(R(0, 1), 3) * 7 + .4); break;
                case "Bricks": for (int y = 0; y < 13; y++) { Bar(0, y * 14, 320, .7); for (int x = 0; x < 11; x++) Bar(x * 32 + (y % 2) * 16, y * 14, .7, 14); } break;
            }
        }
        // Trimmed to the field, so that one long line cannot shrink all the rest.
        g.Freeze(); var cut = Geometry.Combine(g, new RectangleGeometry(new Rect(0, 0, 320, 180)), GeometryCombineMode.Intersect, null); cut.Freeze(); return made[kind] = cut;
    }
}
