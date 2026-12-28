using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Luma;

/// <summary>Themes people make themselves, and themes that follow the song.</summary>
public partial class Player
{
    // ---- themes as codes ---------------------------------------------------------------------------------------
    const string Mine = "Mine", Draft = "\u0001", CodeMark = "KINE1.";
    static readonly string[] finishes = ["", "Chrome", "Neon", "Pop", "Glitch", "Echo", "Fade", "Riso"];
    static readonly string[] patterns = ["", "Sigil", "Stars", "Rays", "Fans", "Bubbles", "Bars", "Plan", "Rain", "Splat", "Bricks", "Stripes", "Check", "Dots", "Sun", "Scan", "Rule", "Waves", "Leaves", "Petals", "Snow"];
    static string Encode(Theme t) => CodeMark + Convert.ToBase64String(Encoding.UTF8.GetBytes(string.Join('\n', t.Name, t.Face, t.Field, t.Ink, t.Lit, t.Rest, t.Finish, t.Pattern, t.Round ? "1" : "0"))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    /// <summary>Reads a code from anywhere, so every part of it is checked. Nothing comes back when it is not a theme.</summary>
    static Theme? Decode(string? code)
    {
        try
        {
            var found = Regex.Match(code ?? "", @"KINE1\.([A-Za-z0-9_-]{20,900})"); if (!found.Success) return null; string s = found.Groups[1].Value.Replace('-', '+').Replace('_', '/'); var p = Encoding.UTF8.GetString(Convert.FromBase64String(s.PadRight((s.Length + 3) / 4 * 4, '='))).Split('\n');
            bool Colour(string x) => Regex.IsMatch(x, "^[0-9A-Fa-f]{6}$"); if (p.Length != 9 || p[2].Split(' ') is not { Length: 3 } field || !field.All(Colour) || !Colour(p[3]) || !Colour(p[4]) || !Colour(p[5]) || !finishes.Contains(p[6]) || !patterns.Contains(p[7])) return null;
            if (!Regex.IsMatch(p[1], @"^[\p{L}\p{N} .,&'+-]{1,60}$")) return null; return new Theme(Called(p[0]), Mine, p[1], p[2].ToUpperInvariant(), p[3].ToUpperInvariant(), p[4].ToUpperInvariant(), p[5].ToUpperInvariant(), p[6], p[7], p[8] != "0");
        }
        catch (FormatException) { return null; }
    }
    static string Called(string name) { name = Regex.Replace(Regex.Replace(name, @"\p{C}", " "), @"\s+", " ").Trim(); return name == "" ? "My theme" : name.Length > 24 ? name[..24].Trim() : name; }
    void LoadOwn() { prefs.Own ??= []; prefs.ArtistThemes ??= []; Themes = [.. BuiltIn, .. prefs.Own.Select(Decode).OfType<Theme>().DistinctBy(x => x.Name).Where(x => !BuiltIn.Any(b => b.Name == x.Name))]; themeGrid = null; }
    /// <summary>Keeps a theme under a name no other theme has, in place of an earlier version of it.</summary>
    Theme Adopt(Theme t, string? instead = null)
    {
        prefs.Own.RemoveAll(x => Decode(x)?.Name == instead); LoadOwn(); string name = Called(t.Name), asked = name; for (int n = 2; Themes.Any(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase)); n++) name = asked[..Math.Min(asked.Length, 20)].Trim() + " " + n;
        t = t with { Name = name, Kind = Mine }; prefs.Own.Add(Encode(t)); if (instead != null && instead != name) foreach (var x in prefs.ArtistThemes.Where(x => x.Value == instead).ToArray()) prefs.ArtistThemes[x.Key] = name; LoadOwn(); return ThemeOf(name);
    }
    void Forget(Theme t) { prefs.Own.RemoveAll(x => Decode(x)?.Name == t.Name); foreach (var x in prefs.ArtistThemes.Where(x => x.Value == t.Name).ToArray()) prefs.ArtistThemes.Remove(x.Key); if (vibed == t.Name) vibed = null; if (prefs.Theme == t.Name) prefs.Theme = "Classic"; LoadOwn(); kind = "All"; Wear(); Apply(); }

    // ---- making one --------------------------------------------------------------------------------------------
    Theme? making; string? makingFrom; static Theme? drafted; string codeNote = "";
    void Make(Theme basis, bool change) { making = basis with { Kind = Mine, Name = change ? basis.Name : Called("My " + basis.Name) }; makingFrom = change ? basis.Name : null; RefreshStudio(); scroll?.ScrollToTop(); }
    /// <summary>What stands above the themes: following the song, and themes of one's own.</summary>
    void ThemeTools()
    {
        var g = Group(); SwitchRow(g, "Match the theme to each song", "Picks one from the colours of the cover and how fast the words come", prefs.Vibe, x => { prefs.Vibe = x; vibedFor = ""; if (!x) vibed = null; Vibe(); Soon(); }, "\uE790", "#6A3FC8");
        string by = Star(artist), key = NormalizeName(by);
        if (key != "" && title != "")
        {
            string? held = prefs.ArtistThemes.GetValueOrDefault(key); Entry(g, "Always for " + Said(by), held == null ? "Wear a theme whenever this artist plays" : held + " is worn whenever they play", held == null ? Quiet("Use " + worn.Name, () => { prefs.ArtistThemes[key] = worn.Name; Apply(); RefreshStudio(); }) : Quiet("Stop", () => { prefs.ArtistThemes.Remove(key); vibedFor = ""; vibed = null; Vibe(); Apply(); RefreshStudio(); }), "\uE8D4", "#C2502E");
        }
        Entry(g, "Make a theme", codeNote != "" ? codeNote : "Pick the lettering, colours, background and finish, then share it as a code", Across(8, Quiet("From " + worn.Name, () => Make(worn, false)), Quiet("Paste a code", () => { string text = ""; try { text = Clipboard.GetText(); } catch (Exception) { /* Another app has the clipboard open. */ } Take(text); }), Quiet("Open a file", OpenTheme)), "\uE70F", "#1F5F6B"); codeNote = "";
        if (worn.Kind == Mine) { Button copy = null!; copy = Quiet("Copy its code", () => { try { Clipboard.SetText(Encode(worn)); copy.Content = "Copied"; } catch (Exception) { copy.Content = "Try again"; } }); Entry(g, worn.Name, "Your own theme", Across(8, Quiet("Change", () => Make(worn, true)), copy, Quiet("Save as a file", SaveTheme), Quiet("Delete", () => { if (MessageBox.Show(studio!, $"Delete the theme “{worn.Name}”?", "Kinelyric", MessageBoxButton.OKCancel) == MessageBoxResult.OK) Forget(worn); }))); }
    }
    void Take(string text)
    {
        if (Decode(text) is not { } t) { codeNote = "There is no theme code there. One starts with " + CodeMark; RefreshStudio(); return; }
        if (Themes.FirstOrDefault(x => x.Kind == Mine && Encode(x) == Encode(t)) is { } same) { Choose(same); return; }
        t = Adopt(t); Choose(t); Wear();
    }
    void OpenTheme()
    {
        var file = new Microsoft.Win32.OpenFileDialog { Filter = "Kinelyric theme|*.kinetheme;*.txt" }; if (file.ShowDialog(studio) != true) return;
        try { Take(new FileInfo(file.FileName).Length > 20000 ? "" : File.ReadAllText(file.FileName)); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Take(""); }
    }
    void SaveTheme()
    {
        var file = new Microsoft.Win32.SaveFileDialog { Filter = "Kinelyric theme|*.kinetheme", FileName = string.Concat(worn.Name.Split(Path.GetInvalidFileNameChars())) + ".kinetheme" }; if (file.ShowDialog(studio) != true) return;
        try { File.WriteAllText(file.FileName, Encode(worn)); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { MessageBox.Show(studio!, "The theme could not be saved there."); }
    }
    void MakerPage()
    {
        var t = making!; Heading(makingFrom == null ? "Make a theme" : "Change " + makingFrom, "It works with every look."); drafted = t with { Name = Draft };
        var view = new LyricView { Host = this, Skin = Draft, Tile = prefs.Style, Live = true, ClipToBounds = true, Margin = Inset(prefs.Style) }; var figure = Patterns.Shown(); var both = new Grid(); both.Children.Add(figure); both.Children.Add(view); var art = new Border { Height = 230, Width = 420, Child = both, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 8) }; page!.Children.Add(art); hovered = view; Pace();
        var warn = Label("", 13, tone.Sub); warn.HorizontalAlignment = HorizontalAlignment.Center; warn.Margin = new Thickness(0, 0, 0, 12); page.Children.Add(warn); Show();
        void Show()
        {
            drafted = making! with { Name = Draft }; var look = Dress(Plain.First(x => x.Name == prefs.Style), drafted); art.Background = Wash(look, false); double r = drafted.Round ? 17 : 2; art.Clip = new RectangleGeometry(new Rect(0, 0, 420, 230), r, r); Patterns.Lay(figure, Bare(prefs.Style) ? "" : look.Pattern, Array.IndexOf(Styles, prefs.Style), look.Lit, drafted.Light); view.InvalidateVisual();
            warn.Text = Math.Abs(Glow(Shade(making.Ink)) - Glow(Shade(making.Tones[0]))) < .3 ? "The lyrics are hard to read on this background. Make one of the two lighter or darker." : " ";
        }
        void Set(Theme now) { making = now; Show(); }
        var g = Group("Name and lettering"); var name = new TextBox { Text = t.Name, Width = 220, MaxLength = 24, Foreground = Brush(tone.Text), CaretBrush = Brush(tone.Text), Background = Brushes.Transparent, BorderThickness = new Thickness(0), VerticalContentAlignment = VerticalAlignment.Center, FontSize = 14 }; AutomationProperties.SetName(name, "Theme name"); name.TextChanged += (_, _) => making = making! with { Name = name.Text };
        Entry(g, "Name", null, new Border { Child = name, Background = Brush(tone.Fill), CornerRadius = Cut(8), Height = 32, Padding = new Thickness(9, 0, 4, 0) });
        var font = new ComboBox { Style = (Style)FindResource("Pick"), ItemsSource = Shape.Own.Order().Concat(installed.Result.Append(t.Face).Except(Shape.Own).Distinct().Order()).ToArray(), SelectedItem = t.Face, FontSize = 14, MaxDropDownHeight = 250, Width = 230, Background = Brush(tone.Fill), Foreground = Brush(tone.Text), BorderBrush = Brush(tone.Card) }; AutomationProperties.SetName(font, "Lettering"); font.SelectionChanged += (_, _) => { if (font.SelectedItem is string x) Set(making! with { Face = x }); };
        Entry(g, "Lettering", "The first ones come with Kinelyric and look the same on every PC", font); Entry(g, "Finish", null, Segments(finishes.Select(x => x == "" ? "Plain" : x).ToArray(), Array.IndexOf(finishes, t.Finish), n => { Set(making! with { Finish = finishes[n] }); RefreshStudio(); }));
        var ink = Group("Colours"); void Tone(string title, int n) => ColourRow(ink, title, "#" + making!.Tones[n], v => { var f = making!.Tones; f[n] = v[1..].ToUpperInvariant(); Set(making with { Field = string.Join(' ', f) }); });
        ColourRow(ink, "Lyrics", "#" + t.Ink, v => Set(making! with { Ink = v[1..].ToUpperInvariant() })); ColourRow(ink, "Word being sung", "#" + t.Lit, v => Set(making! with { Lit = v[1..].ToUpperInvariant() })); ColourRow(ink, "Lines around it", "#" + t.Rest, v => Set(making! with { Rest = v[1..].ToUpperInvariant() })); Tone("Background", 0); Tone("Glow in the background", 1); Tone("Deep end of the background", 2);
        var back = Group("Background"); var figureBox = new ComboBox { Style = (Style)FindResource("Pick"), ItemsSource = patterns.Select(x => x == "" ? "None" : x == "Plan" ? "Grid" : x == "Rule" ? "Ruled paper" : x == "Scan" ? "Screen lines" : x).ToArray(), SelectedIndex = Array.IndexOf(patterns, t.Pattern), FontSize = 14, MaxDropDownHeight = 250, Width = 160, Background = Brush(tone.Fill), Foreground = Brush(tone.Text), BorderBrush = Brush(tone.Card) }; AutomationProperties.SetName(figureBox, "Pattern"); figureBox.SelectionChanged += (_, _) => { if (figureBox.SelectedIndex >= 0) Set(making! with { Pattern = patterns[figureBox.SelectedIndex] }); };
        Entry(back, "Pattern", null, figureBox); Entry(back, "Corners", null, Segments(["Round", "Square"], t.Round ? 0 : 1, n => { Set(making! with { Round = n == 0 }); RefreshStudio(); }));
        var done = Across(10, Quiet("Save and wear it", () => { var made = Adopt(making!, makingFrom); making = null; kind = "All"; Choose(made); Wear(); }), Quiet("Cancel", () => { making = null; RefreshStudio(); })); done.HorizontalAlignment = HorizontalAlignment.Center; done.Margin = new Thickness(0, 0, 0, 20); page.Children.Add(done);
    }

    // ---- following the song ------------------------------------------------------------------------------------
    /// <summary>The theme picked for this song. The one chosen by hand comes back when there is none.</summary>
    string? vibed; string vibedFor = ""; (Color Colour, double Strength)? coverTone; static string Star(string by) => Artists(by).FirstOrDefault()?.Trim() ?? "";
    string Dressed => vibed ?? prefs.Theme;
    /// <summary>Runs with the slow timer. Waits for the cover and the lyrics, but not for long.</summary>
    void Vibe()
    {
        if (clock.IsRunning || changing || title == "") return; string song = title + "|" + artist; if (song == vibedFor) return;
        string? pick = prefs.ArtistThemes.GetValueOrDefault(NormalizeName(Star(artist))); if (pick != null && ThemeOf(pick).Name != pick) pick = null;
        if (pick == null && prefs.Vibe) { if (sinceTitle.Elapsed.TotalSeconds < 6 && (coverTone == null || pending != null)) return; pick = Suit(Themes, coverTone, coverLight, Rush(cues), song).Name; }
        vibedFor = song; if (pick == vibed) return; vibed = pick; if (worn.Name != Dressed) Apply();
    }
    /// <summary>How fast the words come, 0 to 1. A song without any counts as neither slow nor fast.</summary>
    static double Rush(Cue[] rows)
    {
        double words = 0, time = 0; for (int i = 0; i + 1 < rows.Length; i++) { double span = rows[i + 1].Time - rows[i].Time; if (span is <= .2 or > 12 || string.IsNullOrWhiteSpace(rows[i].Text)) continue; words += Timings(rows[i], rows[i + 1].Time).Length; time += Math.Min(span, 7); }
        return time < 20 ? .45 : Math.Clamp((words / time - .9) / 2.6, 0, 1);
    }
    static double Energy(Theme t) => Math.Clamp(t.Kind switch { "Classic" => .3, "Paper" => .4, "Nature" => .3, "Sweet" => .45, "Glow" => .6, "Retro" => .55, "Street" => .8, "Dark" => .85, _ => .5 } + (t.Finish is "Glitch" or "Pop" ? .1 : t.Finish is "Fade" ? -.1 : 0), 0, 1);
    static Theme Suit(Theme[] choice, (Color Colour, double Strength)? cover, double light, double rush, string song)
    {
        (double Hue, double Strength) Of(Color c) { var d = System.Drawing.Color.FromArgb(c.R, c.G, c.B); double top = Math.Max(c.R, Math.Max(c.G, c.B)), low = Math.Min(c.R, Math.Min(c.G, c.B)); return (d.GetHue(), (top - low) / 255); }
        double Miss(Theme t)
        {
            // Themes that suit about as well take turns, so an album does not wear one theme from start to end.
            double miss = .55 * Math.Abs(Energy(t) - rush) + .1 * (Math.Abs(Hash(song + t.Name)) % 1000 / 1000.0); if (cover is not { } c) return miss; var (hue, _) = Of(c.Colour); double best = 1, vivid = 0;
            foreach (string x in new[] { t.Tones[1], t.Tones[0], t.Lit }) { var (h, s) = Of(Shade(x)); vivid = Math.Max(vivid, x == t.Lit ? s * .6 : s); if (s < .12) continue; double off = Math.Abs(h - hue); best = Math.Min(best, Math.Min(off, 360 - off) / 180 + (x == t.Lit ? .12 : 0)); }
            return miss + 1.5 * c.Strength * best + .5 * (1 - c.Strength) * vivid + .5 * Math.Abs((t.Light ? .85 : .25) - light);
        }
        return choice.Where(x => !x.Classic).MinBy(Miss)!;
    }
    static int Hash(string text) { unchecked { int h = 17; foreach (char c in text) h = h * 31 + c; return h & 0x7FFFFFFF; } }
    /// <summary>The colour a cover is remembered by, and how strongly it is one.</summary>
    static (Color, double) CoverTone(BitmapSource bitmap)
    {
        var src = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0); var buf = new byte[src.PixelWidth * src.PixelHeight * 4]; src.CopyPixels(buf, src.PixelWidth * 4, 0); var bins = new (double Sum, double R, double G, double B)[24]; double all = 0;
        for (int i = 0; i < buf.Length; i += 4) { double b = buf[i], g = buf[i + 1], r = buf[i + 2], top = Math.Max(r, Math.Max(g, b)), vivid = (top - Math.Min(r, Math.Min(g, b))) / 255; all++; if (vivid < .12) continue; int bin = (int)(System.Drawing.Color.FromArgb((int)r, (int)g, (int)b).GetHue() / 15) % 24; ref var x = ref bins[bin]; x = (x.Sum + vivid, x.R + r * vivid, x.G + g * vivid, x.B + b * vivid); }
        var most = bins.MaxBy(x => x.Sum); if (most.Sum < all * .01) return (Colors.Gray, 0); return (Color.FromRgb((byte)(most.R / most.Sum), (byte)(most.G / most.Sum), (byte)(most.B / most.Sum)), Math.Clamp(most.Sum / all * 3, 0, 1));
    }

    static bool TestMaker()
    {
        if (BuiltIn.Any(t => !finishes.Contains(t.Finish) || !patterns.Contains(t.Pattern) || Decode("look: " + Encode(t) + " enjoy") is not { } back || back with { Kind = t.Kind } != t)) return false;
        string Raw(string s) => CodeMark + Convert.ToBase64String(Encoding.UTF8.GetBytes(s)).TrimEnd('='); foreach (string bad in new[] { "", "KINE1.", "hello", Raw("a\nInter\n111111 222222\nFFFFFF\nFFFFFF\nFFFFFF\n\n\n1"), Raw("a\nhttp://x/#y\n111111 222222 333333\nFFFFFF\nFFFFFF\nFFFFFF\n\n\n1"), Raw("a\nInter\n111111 222222 333333\nFFFFFF\nFFFFFF\nFFFFFF\nBoom\n\n1") }) if (Decode(bad) != null) return false;
        var p = new Player(); try { var a = p.Adopt(BuiltIn[7]); var b = p.Adopt(a with { Ink = "FFFFFF" }, a.Name); if (a.Name != BuiltIn[7].Name + " 2" || b.Name != a.Name || p.prefs.Own.Count != 1 || ThemeOf(a.Name).Ink != "FFFFFF") return false; } finally { Themes = BuiltIn; }
        var red = Suit(BuiltIn, (Color.FromRgb(190, 20, 30), 1), .15, .9, "x"); var pale = Suit(BuiltIn, (Color.FromRgb(240, 170, 200), .8), .85, .2, "y"); var sea = Suit(BuiltIn, (Color.FromRgb(20, 140, 170), 1), .3, .2, "z"); var r = Shade(red.Tones[1]);
        return r.R > r.B && !red.Light && pale.Light && Shade(sea.Tones[1]).R < Shade(sea.Tones[1]).B && Rush([]) == .45;
    }
}
