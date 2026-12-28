using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Luma;

/// <summary>What some lyrics carry besides the words: who sings a line, what it means, and how it is said.</summary>
public partial class Player
{
    /// <summary>The first two people to sing get a side each. Everyone together, or more people than sides, stand in the middle.</summary>
    static int[] Sides(string[] singers, HashSet<string> groups)
    {
        var people = singers.Where(x => x != "" && !groups.Contains(x)).Distinct().ToArray(); if (people.Length < 2) return new int[singers.Length];
        return singers.Select(x => x == "" ? 0 : groups.Contains(x) || Array.IndexOf(people, x) > 1 ? 2 : Array.IndexOf(people, x)).ToArray();
    }
    /// <summary>Adds what another copy of the song knows to the lines that are already there. The words and their times stay.</summary>
    static Cue[] Join(Cue[] rows, Cue[] other)
    {
        if (other.Length == 0 || rows.Length == 0) return rows; int voices = other.Max(x => x.Voice); int from = 0;
        return rows.Select(x =>
        {
            if (string.IsNullOrWhiteSpace(x.Text)) return x; Cue? best = null; string name = NormalizeName(x.Text);
            for (int i = from; i < other.Length && other[i].Time < x.Time + 3; i++) if (Math.Abs(other[i].Time - x.Time) < 3 && NormalizeName(other[i].Text) == name) { best = other[i]; from = i; break; }
            best ??= other.Where(o => Math.Abs(o.Time - x.Time) < .7 && o.Text != "").MinBy(o => Math.Abs(o.Time - x.Time)); if (best == null) return x;
            return x with { Voice = voices > 0 ? best.Voice : x.Voice, Meaning = x.Meaning ?? best.Meaning, Sound = x.Sound ?? best.Sound };
        }).ToArray();
    }
    static bool Extra(Cue[] rows) => rows.Any(x => x.Voice > 0 || x.Meaning != null || x.Sound != null);
    /// <summary>Japanese is written with signs whose sound depends on the word, so only a site can say how a line is read.</summary>
    static bool Unread(Cue[] rows) => rows.Any(x => x.Text.Any(Kana)) && !rows.Any(x => x.Sound != null);
    static bool Kana(char c) => c is >= '\u3041' and <= '\u30FE';

    /// <summary>Songs saved before Kinelyric knew about singers and meanings are asked about once more. What is on screen meanwhile stays.</summary>
    async void Enrich(Track track, Track[] asked, Cue[] rows, bool all)
    {
        int id = version; if (!online || track.Duration <= 0) return; var found = rows;
        try
        {
            using var limit = new CancellationTokenSource(12000);
            if (all) foreach (var ask in asked) if (await BetterLyrics(ask, limit.Token) is { Length: > 0 } more) { found = Join(found, more); break; }
            if (Unread(found)) foreach (var ask in asked) if (await NetEase(ask, limit.Token) is { Length: > 0 } more) { found = Join(found, more); break; }
        }
        catch (Exception) { return; /* Asked again the next time the song plays. */ }
        if (all || !ReferenceEquals(found, rows)) Keep(LyricsFolder, track, found); if (id != version || !ReferenceEquals(cues, rows) || !Extra(found)) return; cues = found;
    }

    // ---- how it is said ----------------------------------------------------------------------------------------
    static readonly string[] opening = "g kk n d tt r m b pp s ss  j jj ch k t p h".Split(' '), vowel = "a ae ya yae eo e yeo ye o wa wae oe yo u wo we wi yu eu ui i".Split(' '),
        ending = " k k k n n n t l k m l l l p l m p p t t ng t t k t p ".Split(' '), carried = " g kk gs n nj n d r lg lm lb ls lt lp r m b ps s ss ng j ch k t p ".Split(' ');
    const string Russian = "а a б b в v г g д d е e ё yo ж zh з z и i й y к k л l м m н n о o п p р r с s т t у u ф f х kh ц ts ч ch ш sh щ shch ъ  ы y ь  э e ю yu я ya і i ї yi є ye ґ g ў u ђ dj ј j љ lj њ nj ћ c џ dz";
    const string Greek = "α a ά a β v γ g δ d ε e έ e ζ z η i ή i θ th ι i ί i ϊ i ΐ i κ k λ l μ m ν n ξ x ο o ό o π p ρ r σ s ς s τ t υ y ύ y ϋ y ΰ y φ f χ ch ψ ps ω o ώ o";
    const string Hiragana = "あ a い i う u え e お o か ka き ki く ku け ke こ ko が ga ぎ gi ぐ gu げ ge ご go さ sa し shi す su せ se そ so ざ za じ ji ず zu ぜ ze ぞ zo た ta ち chi つ tsu て te と to だ da ぢ ji づ zu で de ど do な na に ni ぬ nu ね ne の no は ha ひ hi ふ fu へ he ほ ho ば ba び bi ぶ bu べ be ぼ bo ぱ pa ぴ pi ぷ pu ぺ pe ぽ po ま ma み mi む mu め me も mo や ya ゆ yu よ yo ら ra り ri る ru れ re ろ ro わ wa ゐ i ゑ e を o ん n ゔ vu ゎ wa";
    static readonly Dictionary<char, string> letters = new[] { Russian, Greek, Hiragana }.SelectMany(x => { var p = x.Split(' '); return Enumerable.Range(0, p.Length / 2).Select(i => (p[i * 2][0], p[i * 2 + 1])); }).ToDictionary(x => x.Item1, x => x.Item2);
    /// <summary>Korean, Russian, Greek and plain Japanese in Latin letters. Nothing when the line needs none, or when part of it can't be told.</summary>
    static string? Romanise(string text)
    {
        if (!text.Any(c => c is >= '\uAC00' and <= '\uD7A3' or >= '\u0370' and < '\u0530' || Kana(c))) return null; var b = new StringBuilder(); bool twice = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c is >= '\uAC00' and <= '\uD7A3')
            {
                int n = c - 0xAC00, end = n % 28; char next = i + 1 < text.Length ? text[i + 1] : ' '; b.Append(opening[n / 588]).Append(vowel[n / 28 % 21]);
                // The last sound of a syllable moves over when the next one begins with a vowel.
                b.Append((next is >= '\uAC00' and <= '\uD7A3' && (next - 0xAC00) / 588 == 11 ? carried : ending)[end]); continue;
            }
            char low = char.ToLowerInvariant(c); if (low is >= '\u30A1' and <= '\u30F6') low = (char)(low - 0x60); if (low is 'っ') { twice = true; continue; }
            if (low == 'ー') { if (b.Length > 0 && "aeiou".Contains(b[^1])) b.Append(b[^1]); continue; }
            if (low is 'ゃ' or 'ゅ' or 'ょ' && b.Length > 1 && b[^1] == 'i') { b.Length--; string v = low == 'ゃ' ? "a" : low == 'ゅ' ? "u" : "o"; b.Append(b[^1] is 'h' or 'j' ? v : "y" + v); continue; }
            if (low is 'ぁ' or 'ぃ' or 'ぅ' or 'ぇ' or 'ぉ') { if (b.Length > 0 && b[^1] is 'u' or 'e' or 'i') b.Length--; b.Append(low switch { 'ぁ' => "a", 'ぃ' => "i", 'ぅ' => "u", 'ぇ' => "e", _ => "o" }); continue; }
            if (letters.TryGetValue(low, out var said))
            {
                if (twice && said != "") b.Append(said[0] == 'c' ? 't' : said[0]); twice = false; b.Append(c != low && c is < '\u3000' && said != "" ? char.ToUpperInvariant(said[0]) + said[1..] : said); continue;
            }
            if (char.IsLetter(c) && c >= '\u0370') return null; b.Append(c switch { '、' or '，' => ", ", '。' => ". ", '「' or '『' => " “", '」' or '』' => "” ", '　' => ' ', '？' => "? ", '！' => "! ", _ => c.ToString() });
        }
        return System.Text.RegularExpressions.Regex.Replace(b.ToString(), @"\s+", " ").Trim();
    }

    // ---- which lines to draw under the lyrics ------------------------------------------------------------------
    readonly ConditionalWeakTable<Cue, string[]> under = new(); (Cue[]? Rows, int Mode, bool Clean, int Most) underFor;
    /// <summary>Second is 0 for none, 1 for how it is said, 2 for what it means and 3 for both.</summary>
    string[] Under(Cue row) => under.GetValue(row, x =>
    {
        string? said = x.Sound ?? Romanise(x.Text), means = x.Meaning; bool Same(string? a) => a == null || NormalizeName(a) == NormalizeName(x.Text) || a.Trim() == "";
        var parts = new List<string>(); if ((prefs.Second & 1) != 0 && !Same(said)) parts.Add(said!); if ((prefs.Second & 2) != 0 && !Same(means)) parts.Add(means!); return parts.Select(p => prefs.Clean ? Mask(p) : p).ToArray();
    });
    /// <summary>How many lines this song needs under its lyrics. The room is kept for the whole song, so nothing jumps from line to line.</summary>
    int Unders(Cue[] rows)
    {
        if (prefs.Second == 0 || ReferenceEquals(rows, nameLines) || ReferenceEquals(rows, Samples)) return 0;
        if (!ReferenceEquals(underFor.Rows, rows) || underFor.Mode != prefs.Second || underFor.Clean != prefs.Clean) { under.Clear(); underFor = (rows, prefs.Second, prefs.Clean, rows.Select(x => Under(x).Length).DefaultIfEmpty().Max()); }
        return underFor.Most;
    }
    (Cue[]? Rows, bool Is) duetFor;
    bool Duet(Cue[] rows) { if (!prefs.Duet) return false; if (!ReferenceEquals(duetFor.Rows, rows)) duetFor = (rows, rows.Any(x => x.Voice > 0)); return duetFor.Is; }

    static bool TestVoices()
    {
        if (!Sides(["v1", "v2", "all", "v1", "v3"], ["all"]).SequenceEqual([0, 1, 2, 0, 2]) || Sides(["v1", "all", "v1"], ["all"]).Any(x => x != 0)) return false;
        if (Romanise("사랑해 baby") != "saranghae baby" || Romanise("음악이") != "eumagi" || Romanise("Привет, мир") != "Privet, mir" || Romanise("きゃっち ミュージック") != "kyatchi myuujikku" || Romanise("夜に駆ける") != null || Romanise("Hello") != null || Romanise("Αγάπη") != "Agapi") return false;
        Cue[] own = [new(1, "Hello there"), new(5, "Again"), new(9, "")], more = [new(1.4, "Hello there") { Voice = 0, Meaning = "Hallo daar" }, new(5.2, "Again!") { Voice = 1, Sound = "a" }]; var both = Join(own, more);
        return both is [{ Meaning: "Hallo daar", Time: 1 }, { Voice: 1, Sound: "a", Text: "Again" }, { Text: "" }];
    }
}
