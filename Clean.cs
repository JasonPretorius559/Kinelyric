using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Luma;

/// <summary>Hides strong language while drawing. Saved lyrics and searches keep the original words.</summary>
public partial class Player
{
    // English only. "*" after an entry allows any ending, before it any beginning. Words that also live inside harmless ones are listed whole.
    const string Strong = "*fuck* fuk fukin fuking fukn fck* fcuk* fkn fkin fking wtf stfu " +
        "shit shits shitty shittin shitting shitted shitter shithead* shithole* shitshow* shitface* shitload* shitless shitlist* bullshit* horseshit dipshit* batshit apeshit dogshit chickenshit " +
        "bitch* biatch* *nigga* nigger* niggah* nigguh* cunt* pussy pussies pussys pussyhole* twat twats dick dicks dickhead* dickin dicksuck* cock cocks cocksuck* " +
        "ass asses asshole* assholes *badass *dumbass *jackass *fatass *punkass *bitchass *brokeass smartass lameass arse arsehole* tits titty titties cum cums cummin cumming cumshot* jizz* " +
        "slut* whore* hoe hoes hoe's thot thots bastard* wank* bollocks piss pissed pissin pissing motherf* fag fags faggot* retard retards retarded kike* spic spics tranny trannies";
    static readonly Regex strong = new(@"(?<![\p{L}\p{N}])(?:" + string.Join("|", Strong.Split(' ').Select(Spelled)) + @")(?![\p{L}\p{N}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    /// <summary>A word as it may be written: with letters drawn out, or with signs in their place.</summary>
    static string Spelled(string word) => string.Concat(word.Select(x => x switch
    {
        '*' => @"[\p{L}\p{N}]*?", '\'' => "['’]", 'a' => "[a@4]+", 'i' => "[i1!]+", 's' => "[s$5]+", 'o' => "[o0]+", 'e' => "[e3]+", 't' => "[t7]+", _ => x + "+"
    }));
    /// <summary>Keeps the first letter and the length, so timing and layout stay as they were.</summary>
    static string Mask(string text) => strong.Replace(text, x => x.Value[..1] + Regex.Replace(x.Value[1..], @"[^'’\s-]", "*"));
    static Cue Mask(Cue line)
    {
        string text = Mask(line.Text); if (line.Words is not { Length: > 0 } words) return text == line.Text ? line : line with { Text = text };
        // A sung word can come in syllables, so the line is judged as a whole and dealt out again.
        string all = string.Concat(words.Select(x => x.Text)), clean = Mask(all); if (clean == all && text == line.Text) return line;
        int at = 0; return line with { Text = text, Words = words.Select(x => { string part = clean.Substring(at, x.Text.Length); at += x.Text.Length; return x with { Text = part }; }).ToArray() };
    }

    Cue[] cleanFrom = [], clean = [];
    /// <summary>The lyrics as they may be shown. Worked out once per song.</summary>
    Cue[] Lyrics
    {
        get
        {
            if (!prefs.Clean || cues.Length == 0) return cues;
            if (!ReferenceEquals(cleanFrom, cues)) (cleanFrom, clean) = (cues, cues.Select(Mask).ToArray());
            return clean;
        }
    }
    /// <summary>A title or a name as it may be shown.</summary>
    string Said(string text) => prefs.Clean ? Mask(text) : text;

    static bool TestClean()
    {
        var hidden = new Dictionary<string, string>
        {
            ["What the fuck, man"] = "What the f***, man", ["Motherfuckers"] = "M************", ["Fuckin' right"] = "F*****' right", ["Shiiit"] = "S*****", ["a$$ and $hit"] = "a** and $***", ["Bad-ass bitches"] = "Bad-a** b******", ["FUCK"] = "F***", ["Ho, hoes!"] = "Ho, h***!"
        };
        const string fine = "Class of glass, pass the assassin grass. Scunthorpe cocktail peacock, Dickens, hello shell, shiitake, circumstance, document, shoes, title, Hancock, raccoon, Assume, pussycat, snigger, as if, his hit, Basshunter, who're, prickly spice, whole, Shitsurei";
        var sung = Mask(new Cue(1, "Oh fuckin hell", [new(1, "Oh "), new(2, "fuc"), new(3, "kin "), new(4, "hell")]));
        return hidden.All(x => Mask(x.Key) == x.Value) && Mask(fine) == fine && sung.Text == "Oh f***** hell" && sung.Words!.Select(x => x.Text).SequenceEqual(["Oh ", "f**", "*** ", "hell"]) && sung.Words![2].Start == 3;
    }
}
