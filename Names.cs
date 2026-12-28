using System;
using System.Collections.Generic;
using System.Linq;

namespace Luma;

/// <summary>What plays when a song has no lyrics: its own name, artist and album, in the chosen look.</summary>
public partial class Player
{
    /// <summary>The lines on screen: the lyrics, or the song's name when there are none.</summary>
    Cue[] Shown => cues.Length > 0 ? Lyrics : Named ? NameLines() : cues;
    /// <summary>A quick search should not flash the name before the lyrics, so it waits for the answer, or three seconds. Adverts are left alone.</summary>
    bool Named => prefs.Names && title != "" && !changing && !local && !clock.IsRunning && message != "Waiting for the song" && (pending == null && message != "Next song" || sinceTitle.Elapsed.TotalSeconds > 3);

    (string Title, string Artist, string Album, bool Clean) namedFor; Cue[] nameLines = []; double nameSpan = 1;
    Cue[] NameLines()
    {
        if (namedFor == (title, artist, album, prefs.Clean) && nameLines.Length > 0) return nameLines;
        namedFor = (title, artist, album, prefs.Clean); (nameLines, nameSpan) = Introduce(title, artist, album, IsBrowser(titledBy)); if (prefs.Clean) nameLines = nameLines.Select(Mask).ToArray(); return nameLines;
    }
    /// <summary>The time within the lines on screen. The name comes round again for as long as the song lasts.</summary>
    double Within(Cue[] rows, double at) => rows.Length > 0 && ReferenceEquals(rows, nameLines) && at >= 0 ? at % nameSpan : at;

    static (Cue[] Lines, double Span) Introduce(string title, string artist, string album, bool browser)
    {
        // A music video often has the artist in its title and a channel for an artist.
        var asked = Asked(new Track(title, artist, 0), browser); var song = browser && asked[^1].Title != asked[0].Title ? asked[^1] : asked[0];
        var parts = new List<(string Text, double Stay)> { (song.Title.Trim(), 9) };
        if (song.Artist.Trim() != "") parts.Add((song.Artist.Trim(), 7));
        if (album.Trim() != "" && NormalizeName(BareTitle(album)) != NormalizeName(song.Title)) parts.Add((album.Trim(), 7));
        var lines = new List<Cue>(); double at = 0;
        for (int round = 0; round < 6; round++) foreach (var (text, stay) in parts)
        {
            // Unhurried, but a long title still finishes well before the next line.
            var words = Timings(new Cue(0, text), 1000); double step = Math.Min(.55, stay * .55 / Math.Max(1, words.Length)), from = at + .3;
            lines.Add(new Cue(at, text, words.Select((x, i) => new Word(from + i * step, x.Text)).ToArray())); at += stay;
        }
        return (lines.ToArray(), at);
    }
    static bool TestIntroduce()
    {
        var (lines, span) = Introduce("Song (feat. B)", "A", "Record", false); var video = Introduce("Rick Astley - Never Gonna Give You Up (Official Video)", "RickAstleyVEVO", "", true).Lines;
        return lines.Length == 18 && lines[0].Text == "Song" && lines[1].Text == "A" && lines[2].Text == "Record" && lines[3].Time == 23 && span == 138 && video[0].Text == "Never Gonna Give You Up" && video[1].Text == "Rick Astley" &&
            Introduce("Same", "A", "Same", false).Lines.Length == 12 && Introduce("Alone", "", "", false).Lines.Length == 6 && lines.All(x => x.Words!.Length > 0);
    }
}
