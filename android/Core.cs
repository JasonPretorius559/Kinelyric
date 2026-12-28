using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Android.App;
using Android.Content;
using Android.Graphics;
using Android.Media;
using Android.Media.Session;
using Android.OS;

namespace Luma;

/// <summary>Android lets an app see what is playing only while it may also see notifications. Kinelyric needs the first and never reads the second, so there is nothing in here.</summary>
[Service(Name = "io.github.jasonpretorius559.kinelyric.Listener", Label = "Kinelyric", Exported = false, Permission = "android.permission.BIND_NOTIFICATION_LISTENER_SERVICE")]
[IntentFilter(["android.service.notification.NotificationListenerService"])]
public sealed class Listener : Android.Service.Notification.NotificationListenerService;

/// <summary>The song that is playing and its lyrics. Finding them is shared with Windows.</summary>
public partial class Player
{
    internal sealed class Preferences
    {
        public bool Online = true, Clean, Duet = true; public int Second = 3; public string Style = "Lines", Theme = "Cybersigil"; public double Offset;
    }
    internal sealed record Followed(string SourceAppUserModelId);
    internal static readonly string[] Styles = ["Lines", "Poster", "Fisheye"];
    static readonly Context app = Application.Context;
    static string DataFolder => app.FilesDir!.AbsolutePath;
    internal static readonly Cue[] Samples = Parse("[00:00]A little light across the room\n[00:04]Watch the words move with the beat\n[00:08]Keep the music close\n[00:12]Let the morning find us here");
    readonly Cue[] nameLines = [new(0, "")];

    internal readonly Preferences prefs = new(); Followed? watched; Cue[] cues = [];
    internal string title = "", artist = "", message = "Play a song to get started"; internal double duration; internal bool playing, demo; internal Bitmap? art;
    bool online => prefs.Online; int version;
    readonly Handler handler = new(Looper.MainLooper!); readonly ISharedPreferences store = app.GetSharedPreferences("settings", FileCreationMode.Private)!;
    /// <summary>Something other than the position has changed.</summary>
    internal event Action? Changed;

    internal Player()
    {
        SynchronizationContext.SetSynchronizationContext(Application.SynchronizationContext);
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Kinelyric/" + Current);
        prefs.Online = store.GetBoolean("online", true); prefs.Clean = store.GetBoolean("clean", false); prefs.Second = Math.Clamp(store.GetInt("second", 3), 0, 3); prefs.Offset = Math.Clamp(store.GetFloat("offset", 0), -5, 5);
        prefs.Style = store.GetString("look", "") is { } look && Styles.Contains(look) ? look : "Lines"; prefs.Theme = ThemeOf(store.GetString("theme", "Cybersigil")).Name; worn = ThemeOf(prefs.Theme);
        sessionsChanged = new(this); followed = new(this);
    }
    internal static string Current => app.PackageManager!.GetPackageInfo(app.PackageName!, 0)!.VersionName ?? "0";
    internal static Theme ThemeOf(string? name) => BuiltIn.FirstOrDefault(x => x.Name == name) ?? BuiltIn[0];
    internal static Theme[] Themes => BuiltIn;
    internal Theme worn;
    internal void Save()
    {
        store.Edit()!.PutBoolean("online", prefs.Online)!.PutBoolean("clean", prefs.Clean)!.PutInt("second", prefs.Second)!.PutFloat("offset", (float)prefs.Offset)!.PutString("look", prefs.Style)!.PutString("theme", prefs.Theme)!.Apply(); Changed?.Invoke();
    }
    internal void Wear(Theme t) { worn = t; prefs.Theme = t.Name; Save(); }
    internal void SetOnline(bool on) { prefs.Online = on; pending?.Cancel(); version++; Save(); if (cues.Length == 0) Search(); }

    // ---- following the player ------------------------------------------------------------------------------------
    static readonly ComponentName listener = new(app, "io.github.jasonpretorius559.kinelyric.Listener");
    /// <summary>Whether the listener has let Kinelyric see what is playing.</summary>
    internal static bool Allowed => (Android.Provider.Settings.Secure.GetString(app.ContentResolver, "enabled_notification_listeners") ?? "").Split(':').Any(x => ComponentName.UnflattenFromString(x)?.PackageName == app.PackageName);
    MediaSessionManager? manager; MediaController? session; readonly SessionsChanged sessionsChanged; readonly Follower followed; bool watching;
    /// <summary>Only while Kinelyric is on screen. There is nothing to do in the background.</summary>
    internal void Watch(bool on)
    {
        manager ??= (MediaSessionManager)app.GetSystemService(Context.MediaSessionService)!;
        if (watching) { manager.RemoveOnActiveSessionsChangedListener(sessionsChanged); watching = false; } if (!on || !Allowed) { Follow(null); return; }
        try { manager.AddOnActiveSessionsChangedListener(sessionsChanged, listener, handler); watching = true; Pick(); }
        catch (Java.Lang.SecurityException) { /* The permission was taken back a moment ago. */ Follow(null); }
    }
    sealed class SessionsChanged(Player host) : Java.Lang.Object, MediaSessionManager.IOnActiveSessionsChangedListener { public void OnActiveSessionsChanged(IList<MediaController>? controllers) => host.Pick(); }
    sealed class Follower(Player host) : MediaController.Callback
    {
        public override void OnMetadataChanged(MediaMetadata? metadata) => host.Read(); public override void OnPlaybackStateChanged(PlaybackState? state) { if (state?.State != PlaybackStateCode.Playing) host.Pick(); host.Read(); } public override void OnSessionDestroyed() => host.Pick();
    }
    void Pick()
    {
        if (!watching) return; IList<MediaController> all; try { all = manager!.GetActiveSessions(listener); } catch (Java.Lang.SecurityException) { Follow(null); return; }
        bool Plays(MediaController x) => x.PlaybackState?.State is PlaybackStateCode.Playing or PlaybackStateCode.Buffering; bool Named(MediaController x) => Name(x.Metadata, MediaMetadata.MetadataKeyTitle) != "";
        // Whatever plays comes first. The one already followed stays when nothing does, so a pause doesn't change the song.
        var best = all.Where(Named).OrderByDescending(x => (Plays(x) ? 8 : 0) + (session != null && x.SessionToken!.Equals(session.SessionToken) ? 4 : 0) + (IsSpotify(x.PackageName!) ? 2 : IsYouTubeMusic(x.PackageName!) ? 1 : 0)).FirstOrDefault(); Follow(best);
    }
    void Follow(MediaController? next)
    {
        if (next != null && session != null && next.SessionToken!.Equals(session.SessionToken)) { Read(); return; }
        session?.UnregisterCallback(followed); session = next; watched = next == null ? null : new(next.PackageName!); next?.RegisterCallback(followed, handler); Read();
    }
    static string Name(MediaMetadata? data, string key) => data?.GetText(key)?.ToString()?.Trim() ?? "";
    internal string PlayerName { get { if (demo) return "Demo"; if (watched == null) return ""; try { var about = app.PackageManager!.GetApplicationInfo(watched.SourceAppUserModelId, 0); return about.LoadLabel(app.PackageManager!)?.ToString() ?? ""; } catch (Android.Content.PM.PackageManager.NameNotFoundException) { return IsSpotify(watched.SourceAppUserModelId) ? "Spotify" : ""; } } }

    double seconds, speed = 1; long stamp; int artNumber = -1;
    void Read()
    {
        if (demo) return; var data = session?.Metadata; var state = session?.PlaybackState; bool was = playing;
        if (session == null) { if (watching || !Allowed) { if (title != "") { title = artist = album = ""; duration = 0; Fresh(); } } playing = false; message = "Play a song to get started"; Changed?.Invoke(); return; }
        playing = state?.State == PlaybackStateCode.Playing; if (state != null) { seconds = state.Position / 1000.0; speed = state.PlaybackSpeed is > 0 and var s ? s : 1; stamp = state.LastPositionUpdateTime; if (leapt is { } leap && stamp <= leap) { seconds = leapTo; stamp = leap; } else leapt = null; }
        string name = Name(data, MediaMetadata.MetadataKeyTitle), by = Name(data, MediaMetadata.MetadataKeyArtist); if (by == "") by = Name(data, MediaMetadata.MetadataKeyAlbumArtist); double length = Math.Max(0, (data?.GetLong(MediaMetadata.MetadataKeyDuration) ?? 0) / 1000.0);
        // Between two songs a player can have nothing to say for a moment.
        if (name == "") { if (was != playing) Changed?.Invoke(); return; }
        bool other = name != title || by != artist, longer = Math.Abs(length - duration) > 2;
        if (other) { (title, artist) = (name, by); leapt = null; Fresh(); }
        album = Name(data, MediaMetadata.MetadataKeyAlbum); duration = length; if (other || longer && length > 0) Search();
        // The cover often follows a moment after the name.
        var cover = data!.GetBitmap(MediaMetadata.MetadataKeyArt) ?? data.GetBitmap(MediaMetadata.MetadataKeyAlbumArt) ?? data.GetBitmap(MediaMetadata.MetadataKeyDisplayIcon); int number = cover?.GenerationId ?? -1;
        if (number != artNumber && (cover != null || other)) { artNumber = number; art = cover; }
        Changed?.Invoke();
    }
    void Fresh() { pending?.Cancel(); version++; cues = []; art = null; artNumber = -1; detail = ""; message = ""; }
    /// <summary>The name, the length and the cover of a song arrive one after another. Waiting a moment saves asking twice.</summary>
    void Search() { int id = ++version; pending?.Cancel(); handler.PostDelayed(() => { if (id == version && !demo) { cues = []; Lookup(); Changed?.Invoke(); } }, 250); }

    // ---- time ----------------------------------------------------------------------------------------------------
    static readonly Stopwatch motion = Stopwatch.StartNew(); double live, liveStamp, demoFrom; long? leapt; double leapTo;
    internal static double Wall => motion.Elapsed.TotalSeconds;
    /// <summary>Where the song is. The player says so now and then; in between the lyrics run on a clock of their own that is eased towards it.</summary>
    internal double Position()
    {
        double wall = Wall, dt = wall - liveStamp; liveStamp = wall; if (demo) return live = (wall - demoFrom) % 16;
        double target = seconds + (playing && stamp > 0 ? Math.Max(0, SystemClock.ElapsedRealtime() - stamp) / 1000.0 * speed : 0); if (duration > 0) target = Math.Min(target, duration); if (playing) live += dt * speed; double miss = target - live;
        return live = Math.Abs(miss) > .35 || dt > .3 ? target : live + miss * (1 - Math.Exp(-dt * 4));
    }
    /// <summary>Words take a moment to spring in, so they set off just before they are sung.</summary>
    internal double LyricTime() => Position() + prefs.Offset + .1;
    internal bool CanJump => demo || session?.PlaybackState is { } s && (s.Actions & PlaybackState.ActionSeekTo) != 0;
    internal bool Jump(double to)
    {
        to = Math.Max(0, to - prefs.Offset); if (demo) { demoFrom = Wall - to; return true; } if (!CanJump) return false;
        session!.GetTransportControls().SeekTo((long)(to * 1000)); leapt = stamp = SystemClock.ElapsedRealtime(); leapTo = seconds = to; return true;
    }
    internal void Toggle() { if (demo) { Demo(false); return; } if (playing) session?.GetTransportControls().Pause(); else session?.GetTransportControls().Play(); }
    internal void Skip(bool on) { if (on) session?.GetTransportControls().SkipToNext(); else session?.GetTransportControls().SkipToPrevious(); }
    internal bool Following => session != null;
    internal void Demo(bool on)
    {
        if (demo == on) return; pending?.Cancel(); version++; demo = on; if (on) { (title, artist, duration) = ("First light", "Kinelyric demo", 16); cues = Samples; art = null; artNumber = -1; playing = true; demoFrom = Wall; }
        else { title = artist = ""; duration = 0; Fresh(); playing = false; message = "Play a song to get started"; Read(); } Changed?.Invoke();
    }

    // ---- for the lyrics on screen --------------------------------------------------------------------------------
    /// <summary>A line with the times of its words and the time the next one begins.</summary>
    internal sealed record Row(int Index, double Time, double End, Word[] Words, int Voice, string[] Under);
    (Cue[]? From, double End, int Second, Row[] Rows) rowsFor;
    internal Row[] Rows()
    {
        var all = Lyrics; if (ReferenceEquals(rowsFor.From, all) && rowsFor.End == duration && rowsFor.Second == prefs.Second) return rowsFor.Rows; bool duet = Duet(all); Unders(all); var rows = new List<Row>();
        for (int i = 0; i < all.Length; i++)
        {
            var cue = all[i]; if (string.IsNullOrWhiteSpace(cue.Text)) continue; double end = i + 1 < all.Length ? all[i + 1].Time : duration > cue.Time ? duration : cue.Time + 4;
            if (Timings(cue, end) is { Length: > 0 } words) rows.Add(new(rows.Count, cue.Time, end, words, duet ? cue.Voice : 0, prefs.Second == 0 || demo ? [] : Under(cue)));
        }
        rowsFor = (all, duration, prefs.Second, rows.ToArray()); return rowsFor.Rows;
    }
    internal string Said2(string text) => Said(text);
    /// <summary>What to say while there are no lyrics.</summary>
    internal (string Message, string Detail) Status => (message, detail.Replace("  ·  Open LRC", "").Replace("  ·  ", "\n"));
}
