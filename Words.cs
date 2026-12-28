using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Luma;

/// <summary>The whole song on a page: click a line to hear it, or make a picture of it.</summary>
public partial class Player
{
    // ---- going to a line ---------------------------------------------------------------------------------------
    (double At, DateTimeOffset When)? jumped; double demoFrom; string jumpNote = "";
    /// <summary>The demo's own clock. It can be moved like a song.</summary>
    double DemoTime => (clock.Elapsed.TotalSeconds + demoFrom) % duration;
    /// <summary>Asks the player to go on from a line. Whether it can is up to the player.</summary>
    async void Jump(double to)
    {
        to = Math.Max(0, to - shift - .15);
        if (clock.IsRunning) { demoFrom = to; clock.Restart(); Draw(); return; }
        if (watched is not { } session) return; bool done = false;
        try { done = session.GetPlaybackInfo().Controls.IsPlaybackPositionEnabled && await session.TryChangePlaybackPositionAsync((long)(to * TimeSpan.TicksPerSecond)); } catch (Exception) { /* The player has closed or does not answer. */ }
        string note = done ? "" : NameOf(session.SourceAppUserModelId) + " doesn’t let other apps move the song."; if (note != jumpNote) { jumpNote = note; if (tab == 6) RefreshStudio(); }
        if (!done) return; jumped = (to, DateTimeOffset.Now); seconds = heldAt = to; sincePoll.Restart(); Draw();
    }
    /// <summary>A player goes on reporting the old position for a moment after a jump, so until it reports a new one the time is counted from the jump.</summary>
    double AfterJump(double at, DateTimeOffset reported, bool moving)
    {
        if (jumped is not { } j) return at; double since = (DateTimeOffset.Now - j.When).TotalSeconds; if (reported >= j.When.AddSeconds(-.05) || since > 5) { jumped = null; return at; } return j.At + (moving ? since : 0);
    }

    // ---- the page ----------------------------------------------------------------------------------------------
    readonly List<(int Index, Button Row, TextBlock Text)> wordRows = new(); (Cue[]? Rows, string Title, string Message) wordsFor; int wordAt = -2, cardAt = -1, cardLines = 1, cardShape; DateTime scrolledByHand;
    void LyricsPage()
    {
        var rows = Lyrics; wordsFor = (rows, title, message); wordRows.Clear(); wordAt = -2; if (cardAt >= rows.Length) cardAt = -1;
        var sing = Quiet("Sing along", OpenBooth); sing.IsEnabled = rows.Length > 0; sing.Opacity = rows.Length > 0 ? 1 : .45; Heading(title == "" ? "Lyrics" : Said(title), title == "" ? "The words of the song that is playing." : rows.Length == 0 ? Said(artist) : jumpNote != "" ? jumpNote : artist == "" ? "Click a line to go to it." : Said(artist) + ". Click a line to go to it.", sing);
        if (cardAt >= 0) SharePart(rows);
        if (rows.Length == 0) { Entry(Group(), title == "" ? "Nothing is playing" : pending != null ? "Finding lyrics…" : "No timed lyrics for this song", title == "" ? "Play a song and its lyrics show up here." : null, title == "" && !clock.IsRunning ? Quiet("Try a demo", () => { PreviewSong(this, new RoutedEventArgs()); RefreshStudio(); }) : null); return; }
        bool duet = Duet(rows); int unders = Unders(rows); string partner = room == null ? tone == Night ? "#FFB38A" : "#B4501E" : Hex(Ease.Mix(Shade(tone.Text), Shade(tone.Link), .55));
        for (int i = 0; i < rows.Length; i++)
        {
            var line = rows[i]; if (string.IsNullOrWhiteSpace(line.Text)) continue; int n = i; var side = !duet || line.Voice == 0 ? HorizontalAlignment.Left : line.Voice == 1 ? HorizontalAlignment.Right : HorizontalAlignment.Center;
            var text = Label(line.Text, 20, tone.Sub, true); text.HorizontalAlignment = side; text.TextAlignment = side == HorizontalAlignment.Right ? TextAlignment.Right : side == HorizontalAlignment.Center ? TextAlignment.Center : TextAlignment.Left; text.Tag = duet && line.Voice == 1 ? partner : tone.Text;
            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 7, 0, 7) }; words.Children.Add(text); foreach (string below in unders > 0 ? Under(line) : []) { var l = Label(below, 13, tone.Sub); l.HorizontalAlignment = side; l.TextAlignment = text.TextAlignment; words.Children.Add(l); }
            var row = Flat(words, () => Jump(line.Time), "#00FFFFFF", tone.Text, 12, double.NaN); row.HorizontalContentAlignment = HorizontalAlignment.Stretch; row.Padding = new Thickness(14, 0, 54, 0); row.MinHeight = 42; row.ToolTip = TimeLabel(line.Time); AutomationProperties.SetName(row, "Go to " + line.Text);
            var share = Flat(Glyph("\uE72D", 15), () => { cardAt = n; RefreshStudio(); scroll!.ScrollToTop(); }, tone.Fill, tone.Text, 10, 32); share.Width = 36; share.Padding = new Thickness(0); share.HorizontalAlignment = HorizontalAlignment.Right; share.Margin = new Thickness(0, 0, 8, 0); share.VerticalAlignment = VerticalAlignment.Center; share.Opacity = 0; share.ToolTip = "Make a picture of this line"; AutomationProperties.SetName(share, "Share " + line.Text);
            var cell = new Grid(); cell.Children.Add(row); cell.Children.Add(share); page!.Children.Add(cell); wordRows.Add((i, row, text));
            cell.MouseEnter += (_, _) => share.To(OpacityProperty, 1, .12); cell.MouseLeave += (_, _) => share.To(OpacityProperty, share.IsKeyboardFocused ? 1 : 0, .16); share.GotKeyboardFocus += (_, _) => share.Opacity = 1; share.LostKeyboardFocus += (_, _) => share.To(OpacityProperty, cell.IsMouseOver ? 1 : 0, .16);
        }
        FollowWords();
    }
    /// <summary>Runs with the slow timer while the page is open: lights the line being sung and keeps it in view, unless the page was scrolled by hand just now.</summary>
    void FollowWords()
    {
        if (tab != 6 || studio == null || scroll == null) return; var rows = Lyrics;
        if (!ReferenceEquals(wordsFor.Rows, rows) || wordsFor.Title != title || rows.Length == 0 && wordsFor.Message != message) { cardAt = -1; jumpNote = ""; RefreshStudio(); return; }
        int now = Array.FindLastIndex(rows, x => x.Time <= seconds + (playing ? Math.Min(1.2, sincePoll.Elapsed.TotalSeconds) : 0) - Lag + shift + Early); while (now > 0 && string.IsNullOrWhiteSpace(rows[now].Text)) now--; if (now == wordAt) return; wordAt = now;
        foreach (var (i, row, text) in wordRows)
        {
            bool on = i == now; text.Foreground = Brush(on ? (string)text.Tag : tone.Sub); text.Opacity = on ? 1 : i < now ? .62 : .86;
            if (!on || cardAt >= 0 || (DateTime.UtcNow - scrolledByHand).TotalSeconds < 5 || !row.IsLoaded) continue;
            double at = row.TranslatePoint(new Point(0, row.ActualHeight / 2), scroll).Y + scroll.VerticalOffset - scroll.ViewportHeight * .42; scroll.To(Glide.OffsetProperty, Math.Clamp(at, 0, scroll.ScrollableHeight), .55, scroll.VerticalOffset);
        }
    }

    // ---- pictures ----------------------------------------------------------------------------------------------
    static readonly (string Name, int Width, int Height)[] cardShapes = [("Story", 1080, 1920), ("Square", 1080, 1080), ("Wide", 1600, 900)];
    void SharePart(Cue[] rows)
    {
        var chosen = rows.Skip(cardAt).Where(x => !string.IsNullOrWhiteSpace(x.Text)).Take(cardLines).ToArray(); if (chosen.Length == 0) { cardAt = -1; return; }
        PictureGroup("Share this line", () => CardPicture(chosen, cardShapes[cardShape].Width, cardShapes[cardShape].Height), "Lyric", () => { cardAt = -1; RefreshStudio(); },
            ("Lines", Segments(["1", "2", "3", "4"], cardLines - 1, n => { cardLines = n + 1; RefreshStudio(); })));
    }
    /// <summary>A picture with its shape, and what can be done with it.</summary>
    void PictureGroup(string name, Func<BitmapSource> make, string file, Action? close, params (string Title, UIElement Control)[] more)
    {
        BitmapSource shot; try { shot = make(); } catch (Exception e) { Report(e); Entry(Group(name), "This picture could not be made", null, null); return; }
        var g = Group(name); var frame = new Border { Height = 330, Width = 330.0 * shot.PixelWidth / shot.PixelHeight, CornerRadius = Cut(14), Background = new ImageBrush(shot) { Stretch = Stretch.Uniform }, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(18) }; if (frame.Width > 560) { frame.Height *= 560 / frame.Width; frame.Width = 560; } RenderOptions.SetBitmapScalingMode(frame, BitmapScalingMode.HighQuality); AutomationProperties.SetName(frame, name); g.Children.Add(frame);
        Entry(g, "Shape", null, Segments(cardShapes.Select(x => x.Name).ToArray(), cardShape, n => { cardShape = n; RefreshStudio(); })); foreach (var (title, control) in more) Entry(g, title, null, control);
        Button copy = null!; copy = Quiet("Copy", () => { try { Clipboard.SetImage(shot); copy.Content = "Copied"; } catch (Exception) { copy.Content = "Try again"; /* Another app has the clipboard open. */ } }); var save = Quiet("Save…", () =>
        {
            var to = new Microsoft.Win32.SaveFileDialog { Filter = "Picture|*.png", FileName = file + ".png" }; if (to.ShowDialog(studio) != true) return;
            try { var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(shot)); using var stream = File.Create(to.FileName); png.Save(stream); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { MessageBox.Show(studio!, "The picture could not be saved there."); }
        });
        Entry(g, "The picture", "Nothing is posted for you. Paste or attach it wherever you like.", close == null ? Across(8, copy, save) : Across(8, copy, save, Quiet("Close", close)));
    }
    /// <summary>The lines in the lettering and on the scene of the theme, with the song underneath.</summary>
    BitmapSource CardPicture(Cue[] lines, int width, int height)
    {
        var view = new LyricView { Host = this, Own = lines, Sample = true }; double w = width / 2.0, h = height / 2.0, foot = height > width ? 104 : 40; string ink = SceneInk(true); view.Margin = new Thickness(w * .09, height > width ? 120 : 44, w * .09, foot + 92);
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; foreach (var (text, size, bold) in new[] { (Said(title), 17.0, true), (Said(artist), 14.0, false) }) { var l = Label(text, size, bold ? ink : "#D0" + ink[1..], bold); l.TextWrapping = TextWrapping.NoWrap; l.TextTrimming = TextTrimming.CharacterEllipsis; l.MaxWidth = w * .5; l.HorizontalAlignment = HorizontalAlignment.Left; words.Children.Add(l); }
        var song = Cover.Background is ImageBrush art ? Across(13, new Border { Width = 54, Height = 54, CornerRadius = Cut(11), Background = art }, words) : Across(0, words); song.HorizontalAlignment = HorizontalAlignment.Left; song.VerticalAlignment = VerticalAlignment.Bottom; song.Margin = new Thickness(w * .09, 0, 0, foot);
        return Compose(w, h, view, song, Signed(ink, w, foot));
    }
    TextBlock Signed(string ink, double w, double foot) { var x = Headline("Kinelyric", 15, "#B4" + ink[1..]); x.TextWrapping = TextWrapping.NoWrap; x.HorizontalAlignment = HorizontalAlignment.Right; x.VerticalAlignment = VerticalAlignment.Bottom; x.Margin = new Thickness(0, 0, w * .09, foot + 14); return x; }
    /// <summary>Lays parts on the theme's scene and takes a picture at twice their size.</summary>
    BitmapSource Compose(double w, double h, params UIElement[] parts)
    {
        var g = new Grid { Width = w, Height = h, ClipToBounds = true, Background = StageCover ? coverScene : Sky(activeIndex) }; TextElement(g);
        if (StageCover) g.Children.Add(new Border { Background = Brushes.Black, Opacity = worn.Classic ? .24 + .42 * coverLight : .5 + .26 * coverLight });
        else if (LookOf("Lines") is { Pattern: not "" } look) { var figure = Patterns.Shown(); figure.CacheMode = null; Patterns.Lay(figure, look.Pattern, activeIndex, look.Lit, worn.Light); g.Children.Add(figure); }
        // Words lie all over the scene here, also where it is brightest.
        if (!worn.Light && !StageCover) g.Children.Add(new Border { Background = Brushes.Black, Opacity = .34 });
        foreach (var x in parts) g.Children.Add(x); g.Measure(new Size(w, h)); g.Arrange(new Rect(0, 0, w, h)); g.UpdateLayout();
        var shot = new RenderTargetBitmap((int)(w * 2), (int)(h * 2), 192, 192, PixelFormats.Pbgra32); shot.Render(g); shot.Freeze(); return shot;
        static void TextElement(Grid x) => System.Windows.Documents.TextElement.SetFontFamily(x, Shape.Sans);
    }
    static bool TestWords()
    {
        var p = new Player { jumped = (30, DateTimeOffset.Now) }; bool ok = Math.Abs(p.AfterJump(100, DateTimeOffset.Now.AddSeconds(-20), true) - 30) < .2 && p.AfterJump(31, DateTimeOffset.Now.AddSeconds(1), true) == 31 && p.jumped == null && p.AfterJump(7, default, true) == 7; return ok;
    }
}
