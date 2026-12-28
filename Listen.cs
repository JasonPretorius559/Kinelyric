using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace Luma;

/// <summary>Takes the sound this PC is playing, or the microphone, in small steps. The sound is measured and dropped: nothing is stored or sent.</summary>
sealed class Ear : IDisposable
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEnumerator { [PreserveSig] int List(int flow, int mask, out IntPtr all); [PreserveSig] int Default(int flow, int role, out IDevice device); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice { [PreserveSig] int Activate(in Guid iid, int context, IntPtr with, [MarshalAs(UnmanagedType.IUnknown)] out object made); }
    [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IClient
    {
        [PreserveSig] int Initialize(int share, uint flags, long buffer, long period, IntPtr format, IntPtr session); [PreserveSig] int Size(out uint frames); [PreserveSig] int Latency(out long time); [PreserveSig] int Padding(out uint frames);
        [PreserveSig] int Supported(int share, IntPtr format, out IntPtr closest); [PreserveSig] int MixFormat(out IntPtr format); [PreserveSig] int Period(out long usual, out long least);
        [PreserveSig] int Start(); [PreserveSig] int Stop(); [PreserveSig] int Reset(); [PreserveSig] int Event(IntPtr handle); [PreserveSig] int Service(in Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object made);
    }
    [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICapture { [PreserveSig] int Get(out IntPtr data, out uint frames, out uint flags, out ulong at, out ulong clock); [PreserveSig] int Release(uint frames); [PreserveSig] int Next(out uint frames); }

    readonly Thread thread; volatile bool over;
    /// <summary>Set once listening has ended by itself: no device, no permission, or the device has gone.</summary>
    public volatile bool Failed; public volatile bool Refused, Running;
    /// <param name="hear">Gets one channel of sound and its rate, on a thread of its own.</param>
    public Ear(bool microphone, Action<float[], int, int> hear)
    {
        thread = new(() => { try { Run(microphone, hear); } catch (Exception) { /* Lyrics do without. */ } finally { Running = false; if (!over) Failed = true; } }) { IsBackground = true, Name = "Kinelyric ear" }; thread.Start();
    }
    void Ok(int result) { if (result >= 0) return; Refused = result == unchecked((int)0x80070005); Marshal.ThrowExceptionForHR(result); }
    unsafe void Run(bool microphone, Action<float[], int, int> hear)
    {
        var all = (IEnumerator)new Enumerator(); Ok(all.Default(microphone ? 1 : 0, microphone ? 1 : 0, out var device)); Ok(device.Activate(typeof(IClient).GUID, 23, IntPtr.Zero, out var made)); var client = (IClient)made; IntPtr format = IntPtr.Zero;
        try
        {
            Ok(client.MixFormat(out format)); int channels = Marshal.ReadInt16(format, 2), rate = Marshal.ReadInt32(format, 4), bits = Marshal.ReadInt16(format, 14); if (channels < 1 || rate < 8000 || bits is not (16 or 32)) return;
            Ok(client.Initialize(0, microphone ? 0 : 0x20000u, 2000000, 0, format, IntPtr.Zero)); Ok(client.Service(typeof(ICapture).GUID, out var service)); var capture = (ICapture)service; Ok(client.Start()); Running = true; var one = new float[rate];
            while (!over)
            {
                Thread.Sleep(10);
                while (!over)
                {
                    Ok(capture.Next(out uint waiting)); if (waiting == 0) break;
                    int got = capture.Get(out var data, out uint frames, out uint flags, out _, out _); if (got == 0x08890001) break; Ok(got); int count = (int)Math.Min(frames, one.Length);
                    if ((flags & 2) != 0) Array.Clear(one, 0, count);
                    else if (bits == 32) { float* p = (float*)data; for (int i = 0; i < count; i++) { float sum = 0; for (int c = 0; c < channels; c++) sum += *p++; one[i] = sum / channels; } }
                    else { short* p = (short*)data; for (int i = 0; i < count; i++) { float sum = 0; for (int c = 0; c < channels; c++) sum += *p++; one[i] = sum / channels / 32768; } }
                    Ok(capture.Release(frames)); hear(one, count, rate);
                }
            }
            client.Stop();
        }
        finally { if (format != IntPtr.Zero) Marshal.FreeCoTaskMem(format); Marshal.ReleaseComObject(client); }
    }
    public void Dispose() => over = true;
}

/// <summary>Finds the drum and follows the bass. Everything is measured against how loud the song itself is, so a quiet player works as well as a loud one.</summary>
sealed class Drum
{
    const int Kept = 256; const double Step = .01;
    readonly float[] kick = new float[Kept], bass = new float[Kept]; int at; long stamp; readonly object gate = new();
    double low1, low2, low3, slow, mid1, mid2, last; readonly double[] sum = new double[3], peak = new double[3]; readonly double[,] sums = new double[3, 3], before = new double[3, 6]; int filled, since = 99, step; double hit, level, usual;
    public void Hear(float[] sound, int count, int rate)
    {
        double a = 1 - Math.Exp(-Math.Tau * 115 / rate), b = 1 - Math.Exp(-Math.Tau * 32 / rate), c = 1 - Math.Exp(-Math.Tau * 250 / rate); int hop = (int)(rate * Step);
        for (int i = 0; i < count; i++)
        {
            // The bass, the body of the drum above it, and the snap at the very top.
            double x = sound[i]; low1 += (x - low1) * a; low2 += (low1 - low2) * a; low3 += (low2 - low3) * a; slow += (low3 - slow) * b; mid1 += (x - mid1) * c; mid2 += (mid1 - mid2) * c; double bass = low3 - slow, body = mid2 - low3, snap = x - last; last = x;
            sum[0] += bass * bass; sum[1] += body * body; sum[2] += snap * snap; if (++filled < hop) continue; Beat(); Array.Clear(sum); filled = 0;
        }
        lock (gate) stamp = Stopwatch.GetTimestamp();
    }
    void Beat()
    {
        double rise = 0, now = 0; since++;
        for (int b = 0; b < 3; b++)
        {
            // One wave of a deep note is longer than a step, so three steps count together. Otherwise every wave of it would look like a drum.
            sums[b, step % 3] = sum[b] / filled; double loud = Math.Sqrt((sums[b, 0] + sums[b, 1] + sums[b, 2]) / 3); peak[b] = Math.Max(loud, peak[b] * .9994); double part = peak[b] < .0015 ? 0 : loud / peak[b], floor = 1;
            for (int n = 0; n < 6; n++) floor = Math.Min(floor, before[b, n]); before[b, step % 6] = part; rise += Math.Max(0, part - floor) * (b == 0 ? 1 : b == 1 ? .4 : .5); if (b == 0) now = part;
        }
        // A beat stands out from the rises around it, and two never come closer together than this.
        if (since > 22 && rise > Math.Max(.3, usual * 2.2)) { hit = Math.Clamp(rise * .9, .3, 1); since = 0; } else hit *= .915;
        step++; usual += (rise - usual) * .012; level += (now - level) * (now > level ? .34 : .07);
        lock (gate) { at = (at + 1) % Kept; kick[at] = (float)hit; bass[at] = (float)level; }
    }
    /// <summary>The beat as it was a moment ago, which is what headphones with a delay are playing now.</summary>
    public (double Hit, double Bass) Ago(double seconds)
    {
        lock (gate)
        {
            if (stamp == 0) return (0, 0); double old = Stopwatch.GetElapsedTime(stamp).TotalSeconds; if (old > .25) return (0, 0);
            int back = (int)((seconds + old) / Step); if (back >= Kept) return (0, 0); int n = (at - back + Kept) % Kept; return (kick[n], bass[n]);
        }
    }
}

public partial class Player
{
    Ear? ear; readonly Drum drum = new(); DateTime heardLast, earFrom; internal (double, double)? beatNow;
    /// <summary>Runs with the slow timer. The sound is only followed while lyrics move to it.</summary>
    void Hearken()
    {
        bool wanted = booth != null && booth.Scoring || prefs.Beat && prefs.Motion && quality < 2 && drawing && playing && !clock.IsRunning; if (wanted) heardLast = DateTime.UtcNow;
        if (ear is { Failed: true }) { ear.Dispose(); ear = null; earFrom = DateTime.UtcNow.AddSeconds(5); }
        if (wanted && ear == null && DateTime.UtcNow > earFrom) ear = new(false, (sound, count, rate) => { drum.Hear(sound, count, rate); booth?.HearSong(sound, count, rate); });
        else if (!wanted && ear != null && (DateTime.UtcNow - heardLast).TotalSeconds > 5) Deafen();
    }
    void Deafen() { ear?.Dispose(); ear = null; }
    /// <summary>How hard the drum hits right now and how strong the bass is, both 0 to 1.</summary>
    (double Hit, double Bass) Beat()
    {
        if (!prefs.Beat) return (0, 0); if (beatNow is { } set) return set; if (frozen != null) return (0, 0);
        // The demo makes no sound, so it brings a beat of its own.
        if (clock.IsRunning) { double u = clock.Elapsed.TotalSeconds % .5, x = Math.Exp(-u / .11); return (x * (clock.Elapsed.TotalSeconds % 1 < .5 ? .9 : .5), .25 + .6 * x); }
        if (!playing || ear == null) return (0, 0); var (hit, bass) = drum.Ago(Math.Min(2, Lag)); return (hit < .03 ? 0 : hit, Math.Round(bass * 32) / 32);
    }

    static bool TestDrum()
    {
        // A held bass note and a voice, with a drum twice a second. Each hit has to be found soon after it falls, and nothing in between.
        const int rate = 48000; foreach (double loud in new[] { .02, .8 })
        {
            var d = new Drum(); var found = new List<double>(); var block = new float[480]; double last = 0;
            for (int n = 0; n < 800; n++)
            {
                for (int i = 0; i < 480; i++) { double t = (n * 480 + i) / (double)rate, u = t % .5; block[i] = (float)(loud * (.12 * Math.Sin(Math.Tau * 55 * t) + .25 * Math.Sin(Math.Tau * 440 * t) + .6 * Math.Exp(-u / .06) * Math.Sin(Math.Tau * 62 * u))); }
                d.Hear(block, 480, rate); var (hit, _) = d.Ago(0); if (hit > last + .1) found.Add(n * .01); last = hit;
            }
            var late = found.Where(x => x > 2).ToArray(); if (late.Length is < 11 or > 13 || late.Any(x => x % .5 is > .06 and < .49)) return false;
        }
        var quiet = new Drum(); quiet.Hear(new float[4800], 4800, rate); return quiet.Ago(0) == (0, 0) && quiet.Ago(5) == (0, 0);
    }
}
