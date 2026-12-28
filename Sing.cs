using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Luma;

/// <summary>Finds the note in a voice, and the notes in a song.</summary>
static class Pitch
{
    /// <summary>The note someone sings in hertz, or 0 when there is none: noise, breath and silence do not repeat themselves.</summary>
    public static double Of(float[] x, int rate)
    {
        int n = x.Length / 2, low = rate / 750, high = Math.Min(n - 1, rate / 75); var fit = new double[high + 2]; double best = 0;
        for (int lag = low; lag <= high + 1; lag++) { double ab = 0, aa = 1e-9, bb = 1e-9; for (int i = 0; i < n; i++) { double a = x[i], b = x[i + lag]; ab += a * b; aa += a * a; bb += b * b; } fit[lag] = ab / Math.Sqrt(aa * bb); best = Math.Max(best, fit[lag]); }
        if (best < .72) return 0;
        // A voice also repeats every second and third time, so the shortest good fit is the note.
        for (int lag = low + 1; lag <= high; lag++) if (fit[lag] > best * .9 && fit[lag] >= fit[lag - 1] && fit[lag] >= fit[lag + 1]) { double a = fit[lag - 1], b = fit[lag], c = fit[lag + 1], bend = a - 2 * b + c; return rate / (lag + (Math.Abs(bend) < 1e-9 ? 0 : .5 * (a - c) / bend)); }
        return 0;
    }
    /// <summary>How strong each of the twelve notes is, over four octaves.</summary>
    public static double[] Notes(float[] x, int rate)
    {
        var all = new double[12]; for (int note = 48; note < 96; note++)
        {
            double w = Math.Tau * 440 * Math.Pow(2, (note - 69) / 12.0) / rate, k = 2 * Math.Cos(w), a = 0, b = 0; for (int i = 0; i < x.Length; i++) { double s = x[i] * (.5 - .5 * Math.Cos(Math.Tau * i / x.Length)) + k * a - b; b = a; a = s; }
            all[note % 12] += Math.Sqrt(Math.Max(0, a * a + b * b - k * a * b));
        }
        return all;
    }
    /// <summary>0 for a note the song is not playing, 1 for the strongest one it is. Any octave will do.</summary>
    public static double Fits(double[] song, double hertz)
    {
        double top = song.Max(), mean = song.Average(); if (hertz <= 0 || top <= 0 || top - mean < mean * .05) return .5; double at = 69 + 12 * Math.Log2(hertz / 440); int note = (int)Math.Round(at); double near = song[((note % 12) + 12) % 12]; return Ease.Clamp((near - mean * .8) / (top - mean * .8));
    }
}

public partial class Player
{
    /// <summary>Scores singing by the lyrics: was a voice there for each word, and did it fit the song.</summary>
    sealed class Judge
    {
        public sealed class Mark { public string Text = ""; public int Words, Hits, Heard; public double Tune; public double Score => Words == 0 ? 0 : 100 * Hits / (double)Words * (.7 + .3 * Math.Min(1, Heard == 0 ? 0 : Tune / Heard * 1.6)); }
        public readonly List<Mark> Marks = new(); int line = -1; int[] had = [], got = []; Mark? now; double leak;
        /// <summary>One twenty-fifth of a second: how loud the microphone is, the note in it, how loud the song is and the notes in that.</summary>
        public void Hear(Row? row, double at, double voice, double note, double song, double[]? notes)
        {
            if (row == null || row.Index != line) { Close(); if (row != null) { line = row.Index; now = new() { Text = string.Concat(row.Words.Select(x => x.Text)).Trim(), Words = row.Words.Length }; had = new int[row.Words.Length]; got = new int[row.Words.Length]; } }
            int j = row == null ? -1 : Array.FindLastIndex(row.Words, x => x.Start - .1 <= at); bool sung = false, held = false; if (j >= 0) { double next = j + 1 < row!.Words.Length ? row.Words[j + 1].Start : row.End, end = Math.Min(next, row.Words[j].Start + Pace(row.Words[j].Text) + .35); sung = at < end + .1; held = at < end + 1.3; }
            // Between the lines the microphone only picks up the speakers. That much is taken off again while singing. A note held past its word is still singing.
            if (!sung) { if (!held && song > .004) { double ratio = voice / song; leak += (ratio - leak) * (ratio < leak ? .2 : .03); } return; }
            had[j]++; if (voice < Math.Max(.006, leak * song * 1.9) || note <= 0) return; got[j]++; now!.Heard++; now.Tune += notes == null ? .5 : Pitch.Fits(notes, note);
        }
        public void Close() { if (now != null) { now.Words = had.Count(x => x > 0); now.Hits = Enumerable.Range(0, had.Length).Count(i => had[i] > 0 && got[i] >= Math.Max(1, had[i] * .3)); if (now.Words > 0) Marks.Add(now); } now = null; line = -1; }
        public int Total => Marks.Sum(x => x.Words) is > 0 and var all ? (int)Math.Round(Marks.Sum(x => x.Score * x.Words) / all) : 0;
        public Mark? Best => Marks.Where(x => x.Words > 1 && x.Hits > 0).MaxBy(x => x.Score);
    }

    // ---- the stage ---------------------------------------------------------------------------------------------
    Booth? booth;
    void OpenBooth()
    {
        if (booth != null) { booth.Front(); return; } if (Lyrics.Length == 0) return;
        booth = new(this); DropStage(); booth.Open(); Pace();
    }
    sealed class Booth
    {
        readonly Player host; readonly Window window; readonly Vista scene = new(); readonly TextBlock total, song, note, empty; readonly Border card, plate; readonly Button microphone; Ear? voice; Judge judge = new(); string playing = ""; bool closed, finished;
        readonly ConcurrentQueue<(long When, double Level, double Note, double Song, double[]? Notes)> heard = new();
        public LyricView Words => scene.Lyrics; public bool Scoring => voice != null;
        public Booth(Player host)
        {
            this.host = host; var view = scene.Lyrics; view.Host = host; view.Sing = view.Sample = true; view.Wall = false; view.VerticalAlignment = VerticalAlignment.Stretch; view.Margin = new Thickness(60, 70, 60, 110);
            string ink = host.SceneInk(true); song = host.Label("", 16, ink, true); song.HorizontalAlignment = HorizontalAlignment.Left; song.VerticalAlignment = VerticalAlignment.Top; song.Margin = new Thickness(34, 28, 400, 0); song.TextWrapping = TextWrapping.NoWrap; song.TextTrimming = TextTrimming.CharacterEllipsis;
            total = host.Headline("", 46, ink); total.HorizontalAlignment = HorizontalAlignment.Right; total.VerticalAlignment = VerticalAlignment.Top; total.Margin = new Thickness(0, 14, 40, 0); empty = host.Headline("", 34, ink); empty.HorizontalAlignment = HorizontalAlignment.Center;
            note = host.Label("", 13, "#FFFFFF"); note.MaxWidth = 460; microphone = host.Flat("", Listen, "#33FFFFFF", "#FFFFFF", 13, 42); var leave = host.Flat("Close", () => Close(), "#33FFFFFF", "#FFFFFF", 13, 42); foreach (var b in new[] { microphone, leave }) b.Padding = new Thickness(16, 0, 16, 0);
            plate = new Border { Child = Across(14, microphone, note, leave), Background = host.Brush("#D9101216"), CornerRadius = Cut(20), Padding = new Thickness(12), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 26) };
            card = new Border { Visibility = Visibility.Collapsed, Background = host.Brush("#F2101216"), CornerRadius = Cut(26), Padding = new Thickness(46, 34, 46, 34), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 720 };
            foreach (UIElement x in new UIElement[] { song, total, empty, plate, card }) scene.Children.Add(x);
            window = new Window { Title = "Kinelyric Sing", WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, Background = Brushes.Black, Content = scene, FontFamily = Shape.Sans, UseLayoutRounding = true, WindowStartupLocation = WindowStartupLocation.Manual, Width = 900, Height = 600 };
            window.KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); }; window.Closed += (_, _) => Over(); Button();
        }
        public void Open()
        {
            var at = host.studio is { } s ? System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(s).Handle) : System.Windows.Forms.Screen.PrimaryScreen!; var handle = new System.Windows.Interop.WindowInteropHelper(window).EnsureHandle(); Dress(); Tick();
            // Twice, because arriving on a display with other scaling makes Windows resize the window.
            for (int pass = 0; pass < 2; pass++) SetWindowPos(handle, IntPtr.Zero, at.Bounds.X, at.Bounds.Y, at.Bounds.Width, at.Bounds.Height, 0x14); window.Show(); window.Activate();
        }
        public void Front() => window.Activate();
        public void Close() { if (!closed) window.Close(); }
        void Over() { closed = true; voice?.Dispose(); voice = null; scene.Lyrics.Host = null; host.booth = null; host.Pace(); host.UpdateSource(); }
        public void Dress()
        {
            bool cover = host.StageCover; scene.Show(cover ? host.coverScene! : host.Sky(host.activeIndex), !cover ? worn.Light ? 0 : .32 : worn.Classic ? .24 + .42 * host.coverLight : .5 + .26 * host.coverLight); var look = LookOf("Lines"); scene.Mark(cover ? "" : look.Pattern, host.activeIndex, look.Lit, worn.Light);
            string ink = host.SceneInk(true); foreach (var x in new[] { song, total, empty }) x.Foreground = host.Brush(ink);
        }
        void Button()
        {
            bool on = voice != null; microphone.Content = Across(9, host.Glyph("\uE720", 16), host.Label(on ? "Scoring, click to stop" : "Score my singing", 14, on ? "#111214" : "#FFFFFF", true)); microphone.Background = host.Brush(on ? "#FFFFFF" : "#33FFFFFF"); AutomationProperties.SetName(microphone, on ? "Stop scoring" : "Score my singing with the microphone");
            note.Text = on ? "Headphones give the fairest score. The microphone is measured and forgotten: nothing is recorded or sent." : "Uses your microphone while this is on."; total.Text = on ? "0" : "";
        }
        void Listen()
        {
            if (voice != null) { voice.Dispose(); voice = null; judge = new(); Button(); return; }
            judge = new(); heard.Clear(); var one = new Slices(1024, 640); voice = new(true, (sound, count, rate) => one.Take(sound, count, rate, (x, slow) => { double level = Loud(x); heard.Enqueue((Stopwatch.GetTimestamp(), level, level > .004 ? Pitch.Of(x, slow) : 0, songLevel, songNotes)); while (heard.Count > 200) heard.TryDequeue(out _); })); Button();
        }
        static double Loud(float[] x) { double sum = 0; foreach (float v in x) sum += v * v; return Math.Sqrt(sum / x.Length); }
        readonly Slices music = new(4096, 1600); volatile float songLoud; volatile double[]? songNotes; double songLevel => songLoud;
        /// <summary>Comes in on the thread that listens to the PC.</summary>
        public void HearSong(float[] sound, int count, int rate) { if (voice == null) return; music.Take(sound, count, rate, (x, slow) => { songLoud = (float)Loud(x[^1024..]); songNotes = Pitch.Notes(x, slow); }); }

        public void Tick()
        {
            if (closed) return; var rows = host.Lyrics; string key = host.title + "|" + host.artist; bool words = rows.Length > 0;
            if (key != playing) { if (playing != "" && !finished) Finish(); playing = key; if (card.Visibility != Visibility.Visible) { judge = new(); finished = false; } song.Text = host.title == "" ? "" : host.Said(host.title) + (host.artist == "" ? "" : "  ·  " + host.Said(host.artist)); }
            scene.Lyrics.Visibility = words ? Visibility.Visible : Visibility.Hidden; empty.Text = words ? "" : host.title == "" ? "Play a song to sing" : host.pending != null ? "Finding lyrics…" : "No timed lyrics for this song"; if (!host.drawing) scene.Lyrics.InvalidateVisual();
            if (voice is { Failed: true } gone) { voice = null; gone.Dispose(); Button(); note.Text = gone.Refused ? "Windows is keeping the microphone from apps. Turn it on under Settings, Privacy & security, Microphone, with “Let desktop apps access your microphone”." : "No microphone was found."; }
            if (voice == null || !words) return; double live = host.Moving ? host.LiveTime() - host.Lag + host.shift : double.NaN; long mark = Stopwatch.GetTimestamp(); int before = judge.Marks.Count;
            while (heard.TryDequeue(out var x))
            {
                if (double.IsNaN(live) || finished) continue; double at = live - Stopwatch.GetElapsedTime(x.When, mark).TotalSeconds; int i = Array.FindLastIndex(rows, r => r.Time - .1 <= at); judge.Hear(host.RowAt(rows, i, host.duration), at, x.Level, x.Note, x.Song, x.Notes);
            }
            if (judge.Marks.Count != before) total.Text = judge.Total.ToString();
            if (!finished && rows[^1].Time + 5 is var end && live > (host.duration > 0 ? Math.Min(end, host.duration - 1.5) : end) && judge.Marks.Count > 0) Finish(); else if (finished && live < rows[0].Time && live < 5) { finished = false; judge = new(); total.Text = "0"; }
        }
        void Finish()
        {
            judge.Close(); finished = true; if (voice == null || judge.Marks.Count < 3) return; Show(judge.Total, judge.Best?.Text ?? "");
        }
        internal void Show(int score, string best)
        {
            var all = new StackPanel(); void Say(string text, double size, bool bold, double gap) { var l = bold ? host.Headline(text, size, "#FFFFFF") : host.Label(text, size, "#D9FFFFFF"); l.HorizontalAlignment = HorizontalAlignment.Center; l.TextAlignment = TextAlignment.Center; l.Margin = new Thickness(0, gap, 0, 0); all.Children.Add(l); }
            int stars = score >= 90 ? 5 : score >= 75 ? 4 : score >= 55 ? 3 : score >= 30 ? 2 : 1; Say(score.ToString(), 84, true, 0); var row = Across(6, Enumerable.Range(0, 5).Select(i => (UIElement)host.Glyph(i < stars ? "\uE735" : "\uE734", 26, i < stars ? Bright : "#66FFFFFF")).ToArray()); row.HorizontalAlignment = HorizontalAlignment.Center; row.Margin = new Thickness(0, 4, 0, 6); AutomationProperties.SetName(row, stars + " of 5 stars"); all.Children.Add(row);
            Say(stars switch { 5 => "Sing it again, everyone", 4 => "That was really good", 3 => "Nicely done", 2 => "Warming up", _ => "Louder next time" }, 22, true, 6); if (best != "") Say("Best line: “" + best + "”", 15, false, 8);
            var again = host.Flat("Keep singing", () => { card.Visibility = Visibility.Collapsed; judge = new(); total.Text = voice == null ? "" : "0"; }, "#FFFFFF", "#111214", 13, 42); again.Padding = new Thickness(20, 0, 20, 0); again.HorizontalAlignment = HorizontalAlignment.Center; again.Margin = new Thickness(0, 22, 0, 0); all.Children.Add(again); card.Child = all; card.Visibility = Visibility.Visible;
        }
        internal Vista Scene => scene;
    }
    /// <summary>Cuts sound into overlapping pieces at a third of its rate, which holds everything a voice needs.</summary>
    sealed class Slices(int size, int step)
    {
        readonly float[] held = new float[size]; int fresh, part; float sum;
        public void Take(float[] sound, int count, int rate, Action<float[], int> give)
        {
            int by = Math.Max(1, (int)Math.Round(rate / 16000.0));
            for (int i = 0; i < count; i++) { sum += sound[i]; if (++part < by) continue; ring[at++ % size] = sum / by; sum = 0; part = 0; if (++fresh < step) continue; fresh = 0; for (int n = 0; n < size; n++) held[n] = ring[(at + n) % size]; give(held, rate / by); }
        }
        readonly float[] ring = new float[size]; int at;
    }

    static bool TestJudge()
    {
        const int rate = 16000; float[] Tone(double hertz, int n, double noise = 0) { var r = new Random(4); return Enumerable.Range(0, n).Select(i => { double t = i / (double)rate; return (float)(.2 * Math.Sin(Math.Tau * hertz * t) + .12 * Math.Sin(Math.Tau * 2 * hertz * t) + .07 * Math.Sin(Math.Tau * 3 * hertz * t) + noise * (r.NextDouble() - .5)); }).ToArray(); }
        foreach (double hertz in new[] { 98.0, 147, 220, 392, 587 }) if (Math.Abs(12 * Math.Log2(Pitch.Of(Tone(hertz, 1024, .05), rate) / hertz)) > .4) return false; var hiss = new Random(1); if (Pitch.Of(Enumerable.Range(0, 1024).Select(_ => (float)(hiss.NextDouble() - .5)).ToArray(), rate) != 0 || Pitch.Of(new float[1024], rate) != 0) return false;
        var chord = Tone(261.63, 4096).Zip(Tone(329.63, 4096), (a, b) => a + b).Zip(Tone(392, 4096), (a, b) => a + b).ToArray(); var notes = Pitch.Notes(chord, rate); if (Pitch.Fits(notes, 130.8) < .5 || Pitch.Fits(notes, 277.18) > .25) return false;
        // The same song sung, sung off key, only heard through the speakers, and not sung at all.
        int Sing(Func<double, bool, (double, double)> mic) { var j = new Judge(); var rows = Enumerable.Range(0, 5).Select(i => new Row(i, 4 + i * 4, 8 + i * 4, [new(4 + i * 4, "one "), new(4.5 + i * 4, "two "), new(5 + i * 4, "three")], 0)).ToArray(); for (double t = 0; t < 24; t += .04) { var row = rows.LastOrDefault(x => x.Time - .1 <= t); bool on = row != null && row.Words.Any(w => t >= w.Start && t < w.Start + .45); var (level, note) = mic(t, on); j.Hear(row, t, level, note, .2, notes); } j.Close(); return j.Total; }
        int good = Sing((_, on) => on ? (.15, 261.63) : (.02, 0)), off = Sing((_, on) => on ? (.15, 277.18) : (.02, 0)), speakers = Sing((_, _) => (.05, 261.63)), silent = Sing((_, _) => (.001, 0));
        return good > 90 && off < good - 15 && off > 40 && speakers < 10 && silent == 0;
    }
}
