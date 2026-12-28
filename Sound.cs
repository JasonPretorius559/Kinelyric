using System;
using System.Threading.Tasks;
using Microsoft.Win32;
using Windows.Devices.Enumeration;
using Windows.Media.Devices;

namespace Luma;

/// <summary>Bluetooth headphones play the sound a moment after the player has sent it. The lyrics wait for them.</summary>
public partial class Player
{
    /// <summary>What Bluetooth headphones usually take, in milliseconds. Windows does not know: it reports the same delay as for the built-in speakers.</summary>
    const double BluetoothDelay = 200;
    string output = "", outputName = ""; bool outputWireless;
    /// <summary>The delay of the headphones or speakers in use, in milliseconds. One set by hand is kept for each of them.</summary>
    double Delay => prefs.Delays?.TryGetValue(output, out double own) == true ? Math.Clamp(own, 0, 1000) : outputWireless ? BluetoothDelay : 0;
    /// <summary>The same in seconds. The demo makes no sound, so it does not wait.</summary>
    double Lag => clock.IsRunning ? 0 : Delay / 1000;

    void FollowSound()
    {
        MediaDevice.DefaultAudioRenderDeviceChanged += SoundMoved; FindOutput();
        Closed += (_, _) => MediaDevice.DefaultAudioRenderDeviceChanged -= SoundMoved;
    }
    void SoundMoved(object? sender, DefaultAudioRenderDeviceChangedEventArgs e) { if (e.Role == AudioDeviceRole.Default) Dispatcher.BeginInvoke(() => { Deafen(); FindOutput(); }); }
    async void FindOutput()
    {
        try
        {
            string id = MediaDevice.GetDefaultAudioRenderId(AudioDeviceRole.Default); if (id == "") { output = outputName = ""; outputWireless = false; return; }
            var device = await DeviceInformation.CreateFromIdAsync(id, ["System.Devices.ContainerId"]);
            bool wireless = device.Properties.TryGetValue("System.Devices.ContainerId", out var box) && box is Guid container && await Task.Run(() => Bluetooth(container));
            // Another change may have come in while this one was being looked up.
            if (id != MediaDevice.GetDefaultAudioRenderId(AudioDeviceRole.Default)) return;
            (output, outputName, outputWireless) = (id, device.Name, wireless);
            if (tab == 3 && studio != null) RefreshStudio();
        }
        catch (Exception) { /* Without an answer the lyrics keep the player's own time. */ }
    }
    /// <summary>Some sound drivers present Bluetooth headphones as their own, so this asks whether the same physical device is also listed under Bluetooth.</summary>
    static bool Bluetooth(Guid container)
    {
        // The PC itself has this one.
        if (container == Guid.Empty || container == new Guid("00000000-0000-0000-ffff-ffffffffffff")) return false;
        foreach (string bus in new[] { "BTHENUM", "BTHLE", "BTHLEDevice" })
        {
            using var root = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\" + bus); if (root == null) continue;
            foreach (string kind in root.GetSubKeyNames())
            {
                using var devices = root.OpenSubKey(kind); if (devices == null) continue;
                foreach (string one in devices.GetSubKeyNames()) { using var device = devices.OpenSubKey(one); if (Guid.TryParse(device?.GetValue("ContainerID") as string, out var its) && its == container) return true; }
            }
        }
        return false;
    }
    void SoundRows()
    {
        if (output == "") return;
        var g = Group("Headphones and speakers", outputWireless ? "Bluetooth plays the sound a moment late, and Windows can’t say by how much, so Kinelyric starts from a usual delay. If the words still come before the voice, raise it. If they come after, lower it. Kinelyric remembers it for these headphones." : "Raise this if the words come before the voice, as can happen with a TV or a soundbar. Kinelyric remembers it for this output.");
        string own = output; DialRow(g, outputName, Delay, 0, 600, 10, " ms", v => (prefs.Delays ??= [])[own] = v);
    }
    bool TestSound()
    {
        var was = (output, outputWireless, prefs.Delays); output = "x"; outputWireless = true; prefs.Delays = null!; bool ok = Lag == .2; outputWireless = false; ok &= Lag == 0; prefs.Delays = new() { ["x"] = 350 }; ok &= Lag == .35; output = "y"; ok &= Lag == 0;
        (output, outputWireless, prefs.Delays) = was; return ok && !Bluetooth(Guid.Empty);
    }
}
