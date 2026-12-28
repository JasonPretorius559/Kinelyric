using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Luma;

/// <summary>Counts songs and the words that were sung, for a look back at the year. It is one file beside the settings and goes nowhere else.</summary>
public partial class Player
{
    sealed class Yearbook
    {
        public sealed class Song { public string Title { get; set; } = ""; public string Artist { get; set; } = ""; public int Plays { get; set; } public double Seconds { get; set; } }
        public int Year { get; set; } public Dictionary<string, Song> Songs { get; set; } = []; public Dictionary<string, int> Words { get; set; } = []; public Dictionary<string, double> Days { get; set; } = [];
        public double Seconds => Songs.Values.Sum(x => x.Seconds);
        public void Listen(string title, string artist, double time, bool counts, DateTime day)
        {
            string key = NormalizeName(title) + "|" + NormalizeName(artist); if (!Songs.TryGetValue(key, out var x)) Songs[key] = x = new() { Title = title, Artist = artist }; x.Seconds += time; if (counts) x.Plays++; string on = day.ToString("MM-dd", System.Globalization.CultureInfo.InvariantCulture); Days[on] = Days.GetValueOrDefault(on) + time;
        }
        public void Sung(string line) { foreach (Match m in Regex.Matches(line.ToLowerInvariant().Replace('’', '\''), @"[\p{L}\p{M}][\p{L}\p{M}']*")) { string w = m.Value.Trim('\''); if (w.Length is > 1 and < 24 && (Words.Count < 30000 || Words.ContainsKey(w))) Words[w] = Words.GetValueOrDefault(w) + 1; } }
        /// <summary>The words that say something. Those every sentence needs are left out.</summary>
        public (string Word, int Times)[] Top(int n) => Words.Where(x => !common.Contains(x.Key) && x.Key.Length > 2).OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Take(n).Select(x => (x.Key, x.Value)).ToArray();
        static readonly HashSet<string> common = ("the and you that this with for are was were but not have has had your yours they them their there then than what when where who why how all can can't could would should will won't just from out about into over our ours his her hers him she its it's i'm i'll i've i'd you're you'll you've you'd he's she's we're we'll we've they're that's there's what's let's don't doesn't didn't isn't ain't wasn't cause 'cause 'til till gonna wanna gotta got get gets let like some any one more too very been being did does doing done know now here "
            + "yeah yea yah ooh oooh ohh hey huh uhh mmm mhm hmm whoa woah nah ahh aah lala doo hoo oh ah uh eh la na da no so to of in on it is my me we he be do if or as at by up an am us go i a "
            + "que los las por con una para como más pero está les des dans pas pour une est und ich die der das nicht ein ist").Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
    }
    Yearbook book = new() { Year = DateTime.Now.Year }; bool bookDirty; DateTime bookSaved, diaryAt; string diarySong = ""; double diaryTime, diaryPos; int diaryLine = -1;
    static string YearFile(int year) => Path.Combine(DataFolder, $"year-{year}.json");
    static Yearbook ReadYear(string path, int year)
    {
        try { if (JsonSerializer.Deserialize<Yearbook>(File.ReadAllText(path)) is { Songs: not null, Words: not null, Days: not null } x && x.Songs.Values.All(s => s?.Title != null && s.Artist != null)) { x.Year = year; return x; } } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { }
        return new() { Year = year };
    }
    void OpenYear() { book = ReadYear(YearFile(DateTime.Now.Year), DateTime.Now.Year); bookDirty = false; bookSaved = DateTime.UtcNow; }
    void SaveYear()
    {
        if (!bookDirty) return; bookDirty = false; bookSaved = DateTime.UtcNow; string path = YearFile(book.Year);
        try { Directory.CreateDirectory(DataFolder); File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(book)); File.Move(path + ".tmp", path, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { bookDirty = true; }
    }
    /// <summary>Runs with the slow timer while music plays.</summary>
    void Diary()
    {
        var now = DateTime.UtcNow; double step = Math.Clamp((now - diaryAt).TotalSeconds, 0, 1); diaryAt = now; if (bookDirty && (now - bookSaved).TotalSeconds > 60) SaveYear();
        // Adverts, clips and videos without lyrics are no part of anyone's year in music.
        if (!prefs.Diary || !playing || clock.IsRunning || changing || title == "" || artist == "" || message == "Waiting for the song" || cues.Length == 0 && IsBrowser(watched?.SourceAppUserModelId ?? "")) return;
        if (DateTime.Now.Year != book.Year) { SaveYear(); OpenYear(); }
        string song = title + "|" + artist; if (song != diarySong || seconds < 5 && diaryPos > 30) { diarySong = song; diaryTime = 0; diaryLine = -1; } diaryPos = seconds; double was = diaryTime; diaryTime += step; if (diaryTime < 30) return;
        // Half a minute makes it a play, and what came before counts as well.
        book.Listen(title, artist, was < 30 ? diaryTime : step, was < 30, DateTime.Now); bookDirty = true; int line = Array.FindLastIndex(cues, x => x.Time <= seconds); if (line > diaryLine) for (int i = Math.Max(diaryLine + 1, diaryLine < 0 && seconds < 90 ? 0 : line - 3); i <= line; i++) book.Sung(cues[i].Text); diaryLine = line;
    }

    // ---- the page ----------------------------------------------------------------------------------------------
    static string Span(double seconds) => seconds >= 5400 ? $"{seconds / 3600:0} hours" : seconds >= 120 ? $"{seconds / 60:0} minutes" : "a minute";
    static string Times(int n, string one) => n == 1 ? "1 " + one : $"{n:N0} {one}s";
    void YearPage()
    {
        SaveYear(); var songs = book.Songs.Values.Where(x => x.Plays > 0).OrderByDescending(x => x.Plays).ThenByDescending(x => x.Seconds).ToArray(); Heading("Your year in lyrics", songs.Length == 0 ? "It fills up as you listen." : $"{Span(book.Seconds)} of music in {book.Year}, {Times(songs.Length, "song")}, {Times(book.Words.Values.Sum(), "word")} sung to you.");
        if (songs.Length > 0)
        {
            PictureGroup("Share your year", () => YearPicture(cardShapes[cardShape].Width, cardShapes[cardShape].Height), $"My {book.Year} in lyrics", null);
            var words = book.Top(24); if (words.Length > 0) { var g = Group("Words you heard most"); var cloud = Cloud(words, tone.Text, tone.Link, 15, 40); cloud.Margin = new Thickness(18, 14, 18, 16); g.Children.Add(cloud); }
            var top = Group("Songs"); foreach (var x in songs.Take(10)) Entry(top, Said(x.Title), Said(x.Artist), Label(Times(x.Plays, "play"), 14, tone.Sub));
            var by = Group("Artists"); foreach (var x in songs.GroupBy(x => Star(x.Artist)).Select(x => (Name: x.Key, Time: x.Sum(s => s.Seconds))).OrderByDescending(x => x.Time).Take(5)) Entry(by, Said(x.Name), null, Label(Span(x.Time), 14, tone.Sub));
        }
        var keep = Group(null, "The count is one file on this PC. Nothing about it is sent anywhere."); SwitchRow(keep, "Keep count of what I play", null, prefs.Diary, x => prefs.Diary = x);
        if (songs.Length > 0) LinkRow(keep, "Clear this year", () => { if (MessageBox.Show(studio!, "Clear everything counted this year? This can’t be undone.", "Kinelyric", MessageBoxButton.OKCancel) != MessageBoxResult.OK) return; book = new() { Year = DateTime.Now.Year }; bookDirty = true; SaveYear(); RefreshStudio(); });
    }
    WrapPanel Cloud((string Word, int Times)[] words, string ink, string lit, double small, double large)
    {
        var all = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center }; double most = words.Max(x => x.Times), least = words.Min(x => x.Times); int place = 0;
        foreach (var (word, times) in words) { double k = most > least ? Math.Sqrt((times - least) / (most - least)) : .5; var l = Headline(Said(word), small + (large - small) * k, place++ < 3 ? lit : ink); l.TextWrapping = TextWrapping.NoWrap; l.Margin = new Thickness(0, 0, small * .8, small * .1); l.ToolTip = Times(times, "time"); all.Children.Add(l); } return all;
    }
    BitmapSource YearPicture(int width, int height)
    {
        double w = width / 2.0, h = height / 2.0; bool tall = height > width, wide = width > height; string ink = SceneInk(true), soft = "#D0" + ink[1..], lit = worn.Light && !StageCover ? "#" + worn.Lit : Bright; var songs = book.Songs.Values.Where(x => x.Plays > 0).OrderByDescending(x => x.Plays).ThenByDescending(x => x.Seconds).ToArray();
        var head = new StackPanel(); void Add(StackPanel to, UIElement x, double gap) { ((FrameworkElement)x).Margin = new Thickness(0, gap, 0, 0); to.Children.Add(x); } Add(head, Headline($"My {book.Year} in lyrics", tall ? 32 : 30, ink), 0); Add(head, Label($"{Span(book.Seconds)}  ·  {Times(songs.Length, "song")}", 17, soft), 8);
        var words = book.Top(tall ? 22 : wide ? 16 : 14);
        var list = new StackPanel(); Add(list, Label("Most played", 14, soft, true), 0); foreach (var x in songs.Take(tall ? 5 : 3)) { var a = Label(Said(x.Title), 18, ink, true); a.TextWrapping = TextWrapping.NoWrap; a.TextTrimming = TextTrimming.CharacterEllipsis; Add(list, a, 8); var b = Label(Said(x.Artist), 13, soft); b.TextWrapping = TextWrapping.NoWrap; b.TextTrimming = TextTrimming.CharacterEllipsis; Add(list, b, 0); }
        double side = w * .09, foot = tall ? 104 : 40; var body = new Grid { Margin = new Thickness(side, tall ? 120 : 44, side, foot + (wide ? 0 : 46)) };
        if (wide) { body.ColumnDefinitions.Add(new() { Width = new GridLength(1.5, GridUnitType.Star) }); body.ColumnDefinitions.Add(new()); Grid.SetColumn(list, 1); list.Margin = new Thickness(40, 12, 0, 0); } else list.VerticalAlignment = VerticalAlignment.Bottom; body.Children.Add(head); body.Children.Add(list);
        // As many words as there is room for.
        double across = (w - side * 2) * (wide ? .6 : 1), left = h - body.Margin.Top - body.Margin.Bottom - (tall ? 40 : 20); Size Measure(FrameworkElement x, double wd) { x.Measure(new Size(wd, double.PositiveInfinity)); return x.DesiredSize; } left -= Measure(head, across).Height + (wide ? 0 : Measure(list, across).Height + 24);
        for (int n = words.Length; n > 0; n--) { var cloud = Cloud(words[..n], ink, lit, tall ? 18 : 15, tall ? 52 : wide ? 44 : 34); cloud.HorizontalAlignment = HorizontalAlignment.Left; if (Measure(cloud, across).Height > left && n > 3) continue; Add(head, cloud, tall ? 40 : 20); break; }
        return Compose(w, h, body, Signed(ink, w, foot - 14));
    }

    static bool TestYear()
    {
        var b = new Yearbook { Year = 2026 }; b.Listen("Song", "A", 30, true, new(2026, 5, 4)); b.Listen("Song", "A", 70, false, new(2026, 5, 4)); b.Listen("song!", "a", 40, true, new(2026, 5, 5)); b.Sung("Fire, FIRE and the fire’s light. Don't you know"); b.Sung("Light it up");
        string path = Path.Combine(Path.GetTempPath(), "kinelyric-year-" + Guid.NewGuid() + ".json"); try { File.WriteAllText(path, JsonSerializer.Serialize(b)); b = ReadYear(path, 2026); File.WriteAllText(path, "{oops"); if (ReadYear(path, 2026).Songs.Count != 0) return false; } finally { File.Delete(path); }
        return b.Songs.Count == 1 && b.Songs.Values.Single() is { Plays: 2, Seconds: 140 } && b.Top(3) is [("fire", 2), ("light", 2), ("fire's", 1)] && b.Days.Count == 2 && Span(7200) == "2 hours" && Times(1, "song") == "1 song";
    }
}
