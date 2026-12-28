using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace Luma;

public partial class Player
{
    /// <summary>The longest a word is expected to be sung for, in seconds.</summary>
    static double Pace(string word) => word.Trim().Sum(x => x is >= '\u2E80' and <= '\u9FFF' ? .25 : .06) + .2;
    static Word[] Timings(Cue c, double end)
    {
        if (c.Words is { Length: > 0 }) return c.Words.Where(x => !string.IsNullOrWhiteSpace(x.Text)).ToArray();
        var parts = Regex.Matches(c.Text, @"[\u2E80-\u9FFF]{1,2}[\u3001\u3002]?\s*|[^\s\u2E80-\u9FFF]+\s*").Select(x => x.Value).ToArray();
        // The next line often starts long after this one has been sung, so words keep a natural singing pace instead of filling the gap.
        var pace = parts.Select(Pace).ToArray();
        double total = pace.Sum(), fit = Math.Min(1, (end - c.Time) * .92 / Math.Max(.01, total)), at = c.Time;
        return parts.Select((x, i) => { double start = at; at += pace[i] * fit; return new Word(start, x); }).ToArray();
    }
}
