namespace Luma;

/// <summary>The themes that come with Kinelyric, on Windows and on Android.</summary>
public partial class Player
{
    /// <summary>Field is the base, glow and deep colour of the backdrop. Every theme can be worn by every look.</summary>
    internal sealed record Theme(string Name, string Kind, string Face, string Field, string Ink, string Lit, string Rest, string Finish = "", string Pattern = "", bool Round = true)
    {
        public bool Classic => Name == "Classic";
        public string[] Tones => Field.Split(' ');
        public bool Light => Glow(Shade(Tones[0])) > .5;
    }
    static Theme[]? builtIn;
    /// <summary>Made when first asked for, because the fields of the other files are filled in first.</summary>
    static Theme[] BuiltIn => builtIn ??= [
        new("Classic", "Classic", "Inter", "14505D A8623A 0B2F3A", "FFFFFF", "FFFFFF", "A9C6CB"),
        new("Swiss", "Classic", "Inter", "F2F0EC FFFFFF DAD6CE", "141414", "E3120B", "8A8680", Round: false),
        new("Mono", "Classic", "Inter", "0C0C0C 2E2E2E 000000", "FFFFFF", "FFFFFF", "7A7A7A", Round: false),
        new("Midnight", "Classic", "Inter", "0D1430 34489A 060916", "F2F5FF", "8FB4FF", "7C88B4", "", "Stars"),
        new("Noir", "Classic", "Limelight", "121110 4A443C 050505", "F1EBDD", "E8C77A", "857E72", "", "Rays", false),
        new("Royal", "Classic", "Abril", "23104A 7A3BB0 100624", "FFF4DC", "F4C95D", "A08BC4", "Chrome", "Fans"),

        new("Cybersigil", "Dark", "Blade", "0A0B0E 42600F 030304", "EEF2F7", "B8FF2E", "7E8490", "", "Sigil", false),
        new("Chrome", "Dark", "Blade", "0B0C0F 4A5564 030304", "E6ECF4", "FFFFFF", "747C8A", "Chrome", "Sigil", false),
        new("Acid", "Dark", "Glitch", "0C1204 6F9A00 040600", "F2FFD6", "C6FF00", "7F9152", "", "Bubbles", false),
        new("Glitch", "Dark", "Glitch", "0B0A12 34206A 040308", "F4F4FF", "00F0FF", "7C7A96", "Glitch", "Bars", false),
        new("Cyberpunk", "Dark", "Audio", "0E0B1C 7A1150 05040C", "F6F1FF", "FCEE0A", "8A7FA8", "Glitch", "Plan", false),
        new("Matrix", "Dark", "Terminal", "020A04 0B4A1C 000300", "B6FFC4", "2BFF5E", "3E8A50", "Neon", "Rain", false),
        new("Necro", "Dark", "Jacquard", "0B0B0C 34343C 020202", "DAD6CC", "F2EFE6", "716D66", "", "Sigil", false),
        new("Vampire", "Dark", "Pirata", "14060A 6E0C1E 060103", "F3E4E0", "FF2440", "8C6668", "", "Sigil", false),
        new("Metalhead", "Dark", "Metal", "0C0D0F 6B2A12 030304", "EDE9E2", "FF7A1A", "84807A", "Chrome", "Rays", false),
        new("Horror", "Dark", "Creepster", "0A100A 2F5A22 030503", "E4F2DA", "8CFF5A", "6F8468", "", "Splat"),

        new("Graffiti", "Street", "Spray", "121214 5A2A8A 060607", "FFFFFF", "FF3DB4", "8A8894", "", "Splat", false),
        new("Tagger", "Street", "Spray", "0B0B0C 42600F 030304", "F4F6F0", "B8FF2E", "84887C", "", "Bricks", false),
        new("Wildstyle", "Street", "Knewave", "10204A 2E7BE0 081028", "FFFFFF", "FFD21F", "8FA3D0", "Pop", "Splat"),
        new("Subway", "Street", "Bungee", "15181C 3A4450 08090B", "F7F7F2", "FFB400", "828A92", "Pop", "Stripes", false),
        new("Wet Paint", "Street", "Drip", "14080E B01E4A 080306", "FFF0F4", "FF3B6B", "A07884", "", "Splat"),
        new("Stencil", "Street", "Stencil", "2A2D22 5D6446 14160F", "EDEBD8", "E8A33A", "96977F", "", "Check", false),
        new("Sticker Bomb", "Street", "Chunky", "4B1FA8 FF5C8A 230B5C", "FFFFFF", "FFE14A", "B9A4EE", "Pop", "Dots"),
        new("Wheatpaste", "Street", "Brush", "E2D9C6 F4EEE0 BBAF98", "1B1714", "D12B1F", "857B6A", "", "Bricks", false),

        new("Vaporwave", "Retro", "Script", "2B1055 FF6AD5 140630", "FFF1FF", "5CF6FF", "B79BD8", "Fade", "Sun"),
        new("Synthwave", "Retro", "Audio", "160A30 E0218A 08031A", "F4E9FF", "FF4FD8", "8C78B8", "Chrome", "Sun", false),
        new("Arcade", "Retro", "Pixel", "0A0A1E 2A2A8C 020208", "FFFFFF", "FFE600", "7A7AC0", "Pop", "Check", false),
        new("Terminal", "Retro", "Terminal", "07100A 124A2A 020503", "9DF5B4", "D8FFE2", "3F8A58", "", "Scan", false),
        new("Amber", "Retro", "Terminal", "120A02 6A3A06 060300", "FFB84A", "FFE2A8", "94641E", "Neon", "Scan", false),
        new("Seventies", "Retro", "Shrikhand", "5A2413 E08A2E 2C0F08", "FFEFD2", "FFB52E", "C79A74", "Echo", "Stripes"),
        new("Disco", "Retro", "Righteous", "2A0A3C C22AA0 12041C", "FFEFFC", "FF7AE0", "A67CB4", "Neon", "Rays"),
        new("Diner", "Retro", "Script", "0E3A40 D8483A 06191C", "FFF6E4", "FF7A66", "86AEB0", "Neon", "Check"),
        new("Saloon", "Retro", "Western", "3A2010 A86A2E 1A0D06", "F6E3BE", "E8A23C", "A88862", "", "Rays", false),
        new("Gatsby", "Retro", "Limelight", "0C1614 2E5A4C 040807", "F4E4B4", "E8C25A", "8A8460", "Chrome", "Fans", false),
        new("Y2K", "Retro", "Audio", "A9C4E8 F2F7FF 7E9CCB", "12284E", "1B4FE0", "56709C", "", "Bubbles"),
        new("Cassette", "Retro", "Righteous", "2B2A33 D2603A 131218", "F7EEDC", "F2A541", "938E96", "Echo", "Stripes"),

        new("Newsprint", "Paper", "Abril", "E8E3D6 F7F3E8 CFC8B6", "17140F", "A8201A", "7C7566", "", "Dots", false),
        new("Comic", "Paper", "Comic", "FFD93B FFF3A0 F2A81E", "16130C", "E4202C", "8A6A10", "Pop", "Rays", false),
        new("Manga", "Paper", "Comic", "F6F6F6 FFFFFF DCDCDC", "0C0C0C", "0C0C0C", "8E8E8E", "", "Rays", false),
        new("Riso", "Paper", "Chunky", "F3EADB FFF8EC E4D5BE", "1F3FA8", "FF4B3E", "8790B0", "Riso", "Dots"),
        new("Typewriter", "Paper", "Typewriter", "EDE6D4 F9F4E6 D8CDB4", "26211A", "8C1C13", "6E6554", "", "", false),
        new("Notebook", "Paper", "Spray", "F5F4EE FFFFFF E0DFD4", "20386E", "D8303A", "8B94AA", "", "Rule", false),
        new("Kraft", "Paper", "Stencil", "B98F5E D8B486 8E6A40", "2A1B0C", "FFF6E6", "6C5030", "", "", false),
        new("Blueprint", "Paper", "Typewriter", "12418C 2A66C0 0A2A60", "EAF3FF", "FFFFFF", "B4CEF4", "", "Plan", false),

        new("Ocean", "Nature", "Righteous", "06364E 1C9AA8 031A28", "EAFBFF", "5CF0E0", "76A6B4", "", "Waves"),
        new("Sunset", "Nature", "Abril", "5A1F4A FF8A4A 2A0E2C", "FFF0E0", "FFC36A", "C898A0", "Fade", "Sun"),
        new("Forest", "Nature", "Western", "14301E 4E8A3C 081710", "F0F4DE", "B4E06A", "82A080", "", "Leaves"),
        new("Aurora", "Nature", "Inter", "07162A 1FBF8F 040A18", "F0FFFA", "7CFFCB", "7298A8", "Fade", "Waves"),
        new("Lava", "Nature", "Brush", "1C0806 D83A0C 0A0302", "FFE9D8", "FF6A1F", "A07464", "Fade", "Splat"),
        new("Sakura", "Nature", "Script", "FBE3EA FFF6F8 F0C2D0", "5A2338", "D83A74", "B08494", "", "Petals"),
        new("Frost", "Nature", "Abril", "D6E8F2 F8FDFF AECBDC", "143A54", "0E7FB8", "6E90A4", "", "Snow"),
        new("Desert", "Nature", "Shrikhand", "8A4A26 F0B05A 4E2614", "FFF2DA", "FFD37A", "D8A880", "", "Waves"),
        new("Storm", "Nature", "Stencil", "1E2730 566A7C 0E1318", "EEF4F8", "9FD4FF", "8494A2", "", "Rain", false),
        new("Meadow", "Nature", "Chunky", "DDEDC4 F8FCE8 BBD69A", "24421A", "D9480F", "76906A", "", "Leaves"),

        new("Pastel", "Sweet", "Chunky", "E6DDFB FFF1F8 CDE4F8", "3F3566", "E0568F", "9A90BE", "", "Bubbles"),
        new("Bubblegum", "Sweet", "Chunky", "FF86BE FFD0E6 E0569A", "5A0A38", "FFFFFF", "A83A74", "Pop", "Bubbles"),
        new("Peach", "Sweet", "Script", "FFD9C2 FFF3EA F8B898", "6A2A1C", "D8452A", "B07E6C", "", "Petals"),
        new("Lavender", "Sweet", "Abril", "DCD2F4 F6F1FF BBAAE4", "322456", "7A3FD0", "8A7CB0", "", "Leaves"),
        new("Mint", "Sweet", "Righteous", "C8F0E0 F2FFF9 9ADCC4", "0E4438", "0A8A6A", "66A090", "", "Dots"),
        new("Candy", "Sweet", "Shrikhand", "D81E5A FF7AA8 9A0E3C", "FFFFFF", "FFE27A", "F4A0BE", "Pop", "Stripes"),

        new("Neon", "Glow", "Righteous", "0A0818 5A1A8C 04030C", "FFFFFF", "FF38C8", "7E74A4", "Neon", "Bricks"),
        new("Tokyo", "Glow", "Bungee", "0C0A1E C01C5C 040310", "F4F6FF", "36E8FF", "7C80AC", "Neon", "Rain", false),
        new("Galaxy", "Glow", "Audio", "0C0824 6A2AC0 040210", "F4F0FF", "B08CFF", "7C74A8", "Fade", "Stars"),
        new("Gold Leaf", "Glow", "Abril", "14100A 7A5A1C 060402", "FFF2CC", "F6C945", "94835C", "Chrome", "Fans"),
        new("Ember", "Glow", "Brush", "120807 9A3410 060202", "FFE7D1", "FF8A3D", "967260", "Fade", "Snow"),
        new("Ice", "Glow", "Blade", "061420 2A8CC0 020810", "EAF8FF", "7AE0FF", "6A92AA", "Chrome", "Snow", false),
        new("Blood Moon", "Glow", "Pirata", "120304 B0201A 050101", "FFE6DE", "FF4A38", "966460", "Fade", "Stars", false)
    ];
}
