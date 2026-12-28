using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;

namespace Luma;

// The sites lyrics come from. None of them needs an account.
public partial class Player
{
    record Site(string Name, Func<Track, CancellationToken, Task<Cue[]>> Ask);
    /// <summary>Sites in one group are asked at the same time, and the first in the list wins. The next group is asked only when the one before has nothing.</summary>
    static readonly Site[][] Sites = [[new("Better Lyrics", BetterLyrics), new("LRCLIB", Library)], [new("NetEase", NetEase), new("Kugou", Kugou), new("QQ Music", QQMusic)]];
    const string SiteNames = "Better Lyrics, LRCLIB, NetEase, Kugou and QQ Music";

    static async Task<(Cue[] Rows, string Status)> AskSite(Site site, Track[] asked, CancellationToken token)
    {
        try
        {
            foreach (var ask in asked) if (await site.Ask(ask, token) is { Length: > 0 } rows) return (rows, "found");
            return ([], "no timed match");
        }
        catch (HttpRequestException e) when (e.HttpRequestError == HttpRequestError.SecureConnectionError) { return ([], Blocked); }
        catch (OperationCanceledException) { return ([], "timed out"); }
        catch (Exception) { return ([], "unavailable"); }
    }

    // ---- Better Lyrics ---------------------------------------------------------------------------------------
    /// <summary>Times every word. It answers only for a song it knows by exactly this name, artist and length, and asks for a key otherwise.</summary>
    static async Task<Cue[]> BetterLyrics(Track track, CancellationToken token)
    {
        if (track.Duration <= 0 || track.Artist == "") return [];
        try
        {
            var data = await Fetch("https://api.betterlyrics.org/getLyrics?s=" + Uri.EscapeDataString(track.Title) + "&a=" + Uri.EscapeDataString(track.Artist) + "&d=" + (int)Math.Round(track.Duration), token);
            return data.TryGetProperty("ttml", out var text) && text.ValueKind == JsonValueKind.String ? ParseTtml(text.GetString()!, track.Duration) : [];
        }
        catch (HttpRequestException e) when ((int?)e.StatusCode is 401 or 404 or 422) { return []; }
    }
    static double Clock(string? text)
    {
        double total = 0; foreach (string part in (text ?? "").TrimEnd('s').Split(':')) total = double.TryParse(part, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double x) ? total * 60 + x : double.NaN;
        return total;
    }
    static Cue[] ParseTtml(string text, double length, string? language = null)
    {
        using var reader = XmlReader.Create(new StringReader(text)); var page = XDocument.Load(reader, LoadOptions.PreserveWhitespace); var body = page.Descendants().FirstOrDefault(x => x.Name.LocalName == "body");
        if (body == null || Clock((string?)body.Attribute("dur")) is > 0 and var full && Math.Abs(full - length) > 5) return [];
        var rows = new List<Cue>(); var singers = new List<string>(); string Of(XElement x, string name) => (string?)x.Attributes().FirstOrDefault(a => a.Name.LocalName == name) ?? "";
        // Translations and readings are kept apart from the lines, under the number of each one.
        language ??= System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName; Dictionary<string, string> Beside(string kind, Func<string, bool> fits) => page.Descendants().Where(x => x.Name.LocalName == kind && fits(Of(x, "lang"))).Take(1).SelectMany(x => x.Descendants().Where(t => t.Name.LocalName == "text"))
            .GroupBy(x => Of(x, "for")).ToDictionary(x => x.Key, x => Regex.Replace(x.First().Value, @"\s+", " ").Trim());
        var means = Beside("translation", x => x.StartsWith(language, StringComparison.OrdinalIgnoreCase)); if (means.Count == 0) means = Beside("translation", x => x.StartsWith("en", StringComparison.OrdinalIgnoreCase)); var said = Beside("transliteration", x => x.Contains("Latn", StringComparison.OrdinalIgnoreCase));
        foreach (var line in body.Descendants().Where(x => x.Name.LocalName == "p"))
        {
            double at = Clock((string?)line.Attribute("begin")); if (double.IsNaN(at) || line.Attribute("begin") == null) continue; var words = new List<Word>(); string plain = ""; bool open = false;
            foreach (var node in line.Nodes())
            {
                // The backing singers have a line inside the line, at times of its own.
                if (node is XElement e && e.Attributes().Any(x => x.Name.LocalName == "role")) continue;
                string part = node is XText t ? t.Value : node is XElement x2 ? x2.Value : ""; if (part == "") continue; plain += part;
                if (node is XElement span && Clock((string?)span.Attribute("begin")) is var start && !double.IsNaN(start) && span.Attribute("begin") != null)
                {
                    // Syllables come one by one and belong together until a space.
                    if (open) words[^1] = words[^1] with { Text = words[^1].Text + part }; else words.Add(new(start, part));
                    open = !char.IsWhiteSpace(part[^1]);
                }
                else if (words.Count > 0) { words[^1] = words[^1] with { Text = words[^1].Text + part }; open &= !char.IsWhiteSpace(part[^1]); }
            }
            plain = Regex.Replace(plain, @"\s+", " ").Trim(); if (plain == "") continue;
            string number = Of(line, "key"); singers.Add(Of(line, "agent")); rows.Add(new(at, plain, words.Count > 0 ? words.ToArray() : null) { Meaning = means.GetValueOrDefault(number) is { Length: > 0 } m ? m : null, Sound = said.GetValueOrDefault(number) is { Length: > 0 } s ? s : null });
        }
        var groups = page.Descendants().Where(x => x.Name.LocalName == "agent" && Of(x, "type") == "group").Select(x => Of(x, "id")).ToHashSet(); var sides = Sides(singers.ToArray(), groups);
        return rows.Select((x, i) => x with { Voice = sides[i] }).OrderBy(x => x.Time).ToArray();
    }

    // ---- Kugou and QQ Music ------------------------------------------------------------------------------------
    /// <summary>These sites part the names of artists with their own marks. A name such as AC/DC is tried whole first.</summary>
    static bool Fits(Track track, string name, string by, double length) => Matches(track, name, by, length) || Matches(track, name, by.Replace('、', ',').Replace('/', ','), length);
    static async Task<Cue[]> Kugou(Track track, CancellationToken token)
    {
        if (track.Duration <= 0) return [];
        var found = await Fetch("https://krcs.kugou.com/search?ver=1&man=yes&client=mobi&hash=&keyword=" + Uri.EscapeDataString((track.Artist + " - " + track.Title).Trim(' ', '-')) + "&duration=" + (int)(track.Duration * 1000), token);
        foreach (var (id, key) in KugouSongs(found, track))
        {
            var data = await Fetch("https://lyrics.kugou.com/download?ver=1&client=pc&fmt=lrc&charset=utf8&id=" + Uri.EscapeDataString(id) + "&accesskey=" + Uri.EscapeDataString(key), token);
            if (Read(data, "content") is { Length: > 0 } packed && Sung(Parse(System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(packed))), track) is { Length: > 0 } rows) return rows;
        }
        return [];
    }
    static (string Id, string Key)[] KugouSongs(JsonElement data, Track track) =>
        data.TryGetProperty("candidates", out var all) && all.ValueKind == JsonValueKind.Array ? all.EnumerateArray().Where(x => x.TryGetProperty("duration", out var ms) && ms.TryGetDouble(out double length) && Fits(track, Read(x, "song"), Read(x, "singer"), length / 1000))
            .Select(x => (Read(x, "id"), Read(x, "accesskey"))).Take(2).ToArray() : [];

    static async Task<Cue[]> QQMusic(Track track, CancellationToken token)
    {
        var found = await Fetch("https://c.y.qq.com/splcloud/fcgi-bin/smartbox_new.fcg?format=json&key=" + Uri.EscapeDataString((track.Title + " " + track.Artist).Trim()), token);
        var ids = QQSongs(found, track); if (ids.Length == 0) return [];
        // The search leaves out how long the songs are, which tells versions apart.
        var ask = ids.Select((id, i) => (id, i)).ToDictionary(x => "s" + x.i, x => new { module = "music.pf_song_detail_svr", method = "get_song_detail_yqq", param = new { song_mid = x.id } });
        var facts = await Fetch("https://u.y.qq.com/cgi-bin/musicu.fcg?format=json&data=" + Uri.EscapeDataString(JsonSerializer.Serialize(ask)), token);
        for (int i = 0; i < ids.Length; i++)
        {
            if (!(facts.TryGetProperty("s" + i, out var one) && one.TryGetProperty("data", out var about) && about.TryGetProperty("track_info", out var song) && song.TryGetProperty("interval", out var length) && length.TryGetDouble(out double seconds)) || track.Duration > 0 && Math.Abs(seconds - track.Duration) > 5) continue;
            var data = await Fetch("https://c.y.qq.com/lyric/fcgi-bin/fcg_query_lyric_new.fcg?format=json&nobase64=1&songmid=" + Uri.EscapeDataString(ids[i]), token);
            if (Sung(Parse(WebUtility.HtmlDecode(Read(data, "lyric"))), track) is { Length: > 0 } rows) return rows;
        }
        return [];
    }
    static string[] QQSongs(JsonElement data, Track track) =>
        data.TryGetProperty("data", out var all) && all.ValueKind == JsonValueKind.Object && all.TryGetProperty("song", out var songs) && songs.TryGetProperty("itemlist", out var list) ? list.EnumerateArray()
            .Where(x => Fits(track with { Duration = 0 }, Read(x, "name"), Read(x, "singer"), 0)).Select(x => Read(x, "mid")).Where(x => x != "").Take(3).ToArray() : [];
    static string Read(JsonElement x, string name) => x.TryGetProperty(name, out var v) ? v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : v.ValueKind == JsonValueKind.Number ? v.ToString() : "" : "";

    static readonly Regex credit = new(@"^\s*(?:(?:lyrics?|words|music|composed|written|produced|arranged|mixed|mastered|recorded|engineered|performed|vocals?|guitars?|bass|drums|keyboards?|programm(?:ed|ing))(?:\s*(?:and|&|/)\s*\w+)*\s+by\s*[:：]|(?:producers?|composers?|lyricists?|arrangers?|(?:mixing|mastering|recording)\s+engineers?)\s*[:：]|[\p{IsCJKUnifiedIdeographs}/ ]{0,8}(?:作词|作曲|编曲|制作|混音|母带|录音|监制|出品|发行|和声|词|曲)[\p{IsCJKUnifiedIdeographs}/ ]{0,6}\s*[:：])", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    /// <summary>What is sung, without the title and the credits these sites put in as lines. A song without words has a single line that says so.</summary>
    static Cue[] Sung(Cue[] rows, Track track)
    {
        if (rows.Any(x => x.Text.Contains("纯音乐"))) return [];
        string name = NormalizeName(BareTitle(track.Title)); var artists = Artists(track.Artist).Select(NormalizeName).Where(x => x != "").ToArray();
        bool Heading(Cue x) => x.Text.Contains(" - ") && NormalizeName(x.Text) is var text && name != "" && text.Contains(name) && artists.Any(text.Contains);
        int skip = rows.TakeWhile(x => x.Text.Trim() == "").Count(); if (skip < rows.Length && Heading(rows[skip])) rows = rows[(skip + 1)..];
        rows = rows.Where(x => !credit.IsMatch(x.Text)).ToArray(); return rows.Count(x => x.Text.Trim() != "") < 2 ? [] : rows;
    }

    static bool TestSites()
    {
        var t = new Track("Test Song", "Artist", 180); JsonElement J(string s) => JsonSerializer.Deserialize<JsonElement>(s);
        const string page = """<tt xmlns="http://www.w3.org/ns/ttml" xmlns:ttm="http://www.w3.org/ns/ttml#metadata"><head/><body dur="3:01.5"><div><p begin="1:05.250" end="1:08"><span begin="1:05.250">Long</span> <span begin="1:06">e</span><span begin="1:06.2">nough</span> <span begin="1:07">now</span><span ttm:role="x-bg"><span begin="1:07.5">(ooh)</span></span></p><p begin="1:09">Plain &amp; simple</p></div></body></tt>""";
        if (ParseTtml(page, 180) is not [{ Time: 65.25, Text: "Long enough now", Words: [{ Text: "Long " }, { Start: 66, Text: "enough " }, { Start: 67, Text: "now" }] }, { Time: 69, Text: "Plain & simple", Words: null }] || ParseTtml(page, 200).Length != 0) return false;
        const string duet = """<tt xmlns:ttm="m" xmlns:i="i"><head><ttm:agent type="person" xml:id="v1"/><ttm:agent type="person" xml:id="v2"/><ttm:agent type="group" xml:id="v1000"/><translations><translation xml:lang="en-US"><text for="L2">Hello</text></translation></translations><transliterations><transliteration xml:lang="ko-Latn"><text for="L2"><span>an</span><span>nyeong</span></text></transliteration></transliterations></head><body><p begin="1" i:key="L1" ttm:agent="v1">One</p><p begin="2" i:key="L2" ttm:agent="v2">안녕</p><p begin="3" i:key="L3" ttm:agent="v1000">All</p></body></tt>""";
        if (ParseTtml(duet, 0, "af") is not [{ Voice: 0, Meaning: null }, { Voice: 1, Meaning: "Hello", Sound: "annyeong" }, { Voice: 2 }]) return false;
        if (KugouSongs(J("""{"candidates":[{"id":"1","accesskey":"K","singer":"Artist、Guest","song":"Test Song (Explicit)","duration":181000},{"id":"2","accesskey":"L","singer":"Artist","song":"Test Song","duration":260000},{"id":"3","accesskey":"M","singer":"Other","song":"Test Song","duration":180000}]}"""), t) is not [("1", "K")] || KugouSongs(J("{}"), t).Length != 0) return false;
        if (QQSongs(J("""{"data":{"song":{"itemlist":[{"mid":"a","name":"Test Song","singer":"Artist/Guest"},{"mid":"b","name":"Test Song (Live)","singer":"Artist"},{"mid":"c","name":"Test Song","singer":"Other"}]}}}"""), t) is not ["a"] || QQSongs(J("""{"data":""}"""), t).Length != 0 || !Fits(new("Song", "AC/DC", 100), "Song", "AC/DC", 100)) return false;
        var sung = Sung(Parse("[00:00.00]Test Song (Clean) - Artist\n[00:01.00]Lyrics by：A/B\n[00:02.00]作词：甲\n[00:03.00]Composed by: C\n[00:10.00]Stand by me\n[00:12.00]She said: words and music\n[00:14.00]Test Song"), t);
        return sung.Select(x => x.Text).SequenceEqual(["Stand by me", "She said: words and music", "Test Song"]) && Sung(Parse("[00:00.00]Test Song - Artist\n[00:05.00]此歌曲为没有填词的纯音乐，请您欣赏"), t).Length == 0;
    }
}
