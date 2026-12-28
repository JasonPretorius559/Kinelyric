using System;
using System.IO;

namespace Luma;

/// <summary>The app was called Luma Lyrics up to version 2.8. This brings its settings and saved lyrics along.</summary>
public partial class Player
{
    // Worked out when asked for: other files need it while the class is still being set up.
    static string DataFolder => LocalFolder("Kinelyric");
    static string OldDataFolder => LocalFolder("LumaLyrics");
    static string LocalFolder(string name) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), name);

    /// <summary>Moves the old folder to its new name once. True when it did.</summary>
    static bool BringData(string to, string from)
    {
        if (Directory.Exists(to) || !Directory.Exists(from)) return false;
        try { Directory.Move(from, to); return true; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        // Something is holding the folder open. A copy does just as well, and the old one stays.
        try
        {
            foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories)) { string next = Path.Combine(to, Path.GetRelativePath(from, file)); Directory.CreateDirectory(Path.GetDirectoryName(next)!); File.Copy(file, next, true); }
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }
    void TellName() => tray?.ShowBalloonTip(8000, "Luma is now called Kinelyric", "It is the same app, with your settings and saved lyrics.", System.Windows.Forms.ToolTipIcon.None);

    static bool TestBringData()
    {
        string root = Directory.CreateTempSubdirectory("kinelyric-test-").FullName, from = Path.Combine(root, "old"), to = Path.Combine(root, "new");
        try
        {
            if (BringData(to, from) || Directory.Exists(to)) return false;
            Directory.CreateDirectory(Path.Combine(from, "lyrics")); File.WriteAllText(Path.Combine(from, "settings.json"), "a"); File.WriteAllText(Path.Combine(from, "lyrics", "song.json"), "b");
            // With a file held open the folder can't be moved, but it can be copied.
            using (File.Open(Path.Combine(from, "settings.json"), FileMode.Open, FileAccess.Read, FileShare.Read)) if (!BringData(to, from) || File.ReadAllText(Path.Combine(to, "lyrics", "song.json")) != "b") return false;
            File.WriteAllText(Path.Combine(to, "settings.json"), "c"); if (BringData(to, from) || File.ReadAllText(Path.Combine(to, "settings.json")) != "c") return false;
            Directory.Delete(to, true); if (Directory.Exists(from) && !BringData(to, from)) return false;
            return File.ReadAllText(Path.Combine(to, "settings.json")) == "a" && !Directory.Exists(from);
        }
        finally { Directory.Delete(root, true); }
    }
}
