using System;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;

namespace Luma;

// Shared with Android, like Lyrics.cs, Sites.cs, Voices.cs, Clean.cs, Timings.cs and Wardrobe.cs. Nothing in these files may need Windows.
public partial class Player
{
    internal record Cue(double Time, string Text, Word[]? Words = null)
    {
        /// <summary>Who sings it: 0 for the first singer, 1 for the second, 2 for everyone.</summary>
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public int Voice { get; init; }
        /// <summary>The line in the listener's language.</summary>
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public string? Meaning { get; init; }
        /// <summary>The line as it is said, in Latin letters.</summary>
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public string? Sound { get; init; }
    }
    internal record Word(double Start, string Text);
    static Cue[] Parse(string data)
    {
        var offset = Regex.Match(data, @"\[offset:([+-]?\d+)\]", RegexOptions.IgnoreCase);
        double.TryParse(offset.Groups[1].Value, out var ms);
        var stamp = new Regex(@"\[(\d{1,4}):([0-5]\d(?:[.:]\d{1,3})?)\]");
        Cue Build(double at, string line)
        {
            var marks = Regex.Matches(line, @"<(\d{1,4}):([0-5]\d(?:\.\d{1,3})?)>([^<]*)");
            if (marks.Count == 0) return new Cue(at, line);
            var parts = marks.Select(m => new Word(60 * int.Parse(m.Groups[1].Value) + double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) - ms / 1000, m.Groups[3].Value))
                .Where(x => x.Text.Length > 0).ToArray();
            return new Cue(at, Regex.Replace(line, @"<\d{1,4}:[0-5]\d(?:\.\d{1,3})?>", "").Trim(), marks[0].Index == 0 ? parts : null);
        }
        return data.Split('\n').SelectMany(row => stamp.Matches(row).Select(m => Build(
            60 * int.Parse(m.Groups[1].Value) + double.Parse(m.Groups[2].Value.Replace(':', '.'), CultureInfo.InvariantCulture) - ms / 1000,
            stamp.Replace(row, "").Trim()))).OrderBy(c => c.Time).ToArray();
    }
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(12), MaxResponseContentBufferSize = 4000000 };
}
