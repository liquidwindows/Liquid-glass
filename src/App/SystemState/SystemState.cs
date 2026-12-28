using System.Management;
using System.Runtime.InteropServices;
using Windows.Networking.Connectivity;

namespace LiquidWindows.SystemState;

sealed record Snapshot(float Volume, bool Muted, bool HasAudio, int Brightness, bool HasBrightness, string? Network, bool Wifi, int Bars, int Battery, bool Charging, bool HasBattery) {
    public static readonly Snapshot Empty = new(0, false, false, 0, false, null, false, 0, 0, false, false);
}

/// Lit et regle son, luminosite, reseau et batterie sur un thread a part, seulement quand la barre est visible.
sealed class SystemMonitor : IDisposable {
    readonly AutoResetEvent wake = new(false); readonly Thread thread; readonly object gate = new();
    volatile bool active, stop; float? wantVolume; bool? wantMute; int? wantBrightness;
    public volatile Snapshot Now = Snapshot.Empty;
    public SystemMonitor() { thread = new Thread(Loop) { IsBackground = true }; thread.SetApartmentState(ApartmentState.MTA); thread.Start(); }
    /// Volumes par appli, lus seulement quand leur panneau est ouvert.
    volatile bool mixerOn; public volatile IReadOnlyList<AppSound> Mixer = []; readonly Dictionary<string, (float? Volume, bool? Mute)> wantApps = new();
    public bool MixerOn { set { if (mixerOn == value) return; mixerOn = value; if (value) wake.Set(); } }
    public void SetApp(string key, float? v, bool? m) { lock (gate) { var old = wantApps.GetValueOrDefault(key); wantApps[key] = (v ?? old.Volume, m ?? old.Mute); } Mixer = Mixer.Select(a => a.Key == key ? a with { Volume = v ?? a.Volume, Muted = m ?? a.Muted } : a).ToList(); wake.Set(); }
    public bool Active { set { if (active == value) return; active = value; if (value) wake.Set(); } }
    // La valeur affichee change tout de suite ; seule la derniere demande est appliquee.
    public void SetVolume(float v) { v = Math.Clamp(v, 0, 1); lock (gate) { wantVolume = v; if (v > 0) wantMute = false; } Now = Now with { Volume = v, Muted = Now.Muted && v <= 0 }; wake.Set(); }
    public void ToggleMute() { bool m = !Now.Muted; lock (gate) wantMute = m; Now = Now with { Muted = m }; wake.Set(); }
    public void SetBrightness(float v) { int b = (int)MathF.Round(Math.Clamp(v, 0, 1) * 100); lock (gate) wantBrightness = b; Now = Now with { Brightness = b }; wake.Set(); }
    void Loop() {
        while (!stop) {
            float? v; bool? m; int? b; lock (gate) { v = wantVolume; m = wantMute; b = wantBrightness; wantVolume = null; wantMute = null; wantBrightness = null; }
            try {
            if (v is not null || m is not null) Audio.Set(v, m);
            if (b is { } x) Brightness.Set(x);
            KeyValuePair<string, (float? Volume, bool? Mute)>[] todo; lock (gate) { todo = wantApps.ToArray(); wantApps.Clear(); } foreach (var (k, w) in todo) SystemState.Mixer.Set(k, w.Volume, w.Mute);
            if (mixerOn) { var l = SystemState.Mixer.Read(); lock (gate) if (wantApps.Count == 0) Mixer = l; }
            if (active) { var s = Read(); lock (gate) if (wantVolume is null && wantMute is null && wantBrightness is null) Now = s; }
            } catch (Exception e) { Console.Error.WriteLine($"etat du systeme : {e.Message}"); }
            wake.WaitOne(active || mixerOn ? 1500 : -1);
        }
    }
    public static Snapshot Read() {
        var a = Audio.Get(); var b = Brightness.Get(); string? net = null; bool wifi = false; int bars = 0;
        try { if (NetworkInformation.GetInternetConnectionProfile() is { } p) { net = p.ProfileName; wifi = p.IsWlanConnectionProfile; bars = p.GetSignalBars() ?? 0; } } catch (Exception e) when (e is COMException or InvalidOperationException) { }
        var w = SystemInformation.PowerStatus; bool has = w.BatteryChargeStatus != BatteryChargeStatus.Unknown && !w.BatteryChargeStatus.HasFlag(BatteryChargeStatus.NoSystemBattery); // Unknown vaut 255 : tous les bits
        return new(a?.Volume ?? 0, a?.Muted ?? false, a is not null, b ?? 0, b is not null, net, wifi, bars, (int)MathF.Round(w.BatteryLifePercent * 100), w.PowerLineStatus == PowerLineStatus.Online, has);
    }
    public void Dispose() { stop = true; wake.Set(); thread.Join(1000); }
}
static class Brightness {
    static ManagementObjectSearcher Query(string c) => new(@"root\wmi", $"SELECT * FROM {c} WHERE Active=TRUE");
    public static int? Get() { try { using var q = Query("WmiMonitorBrightness"); using var all = q.Get(); foreach (var o in all) using (o) return (byte)o["CurrentBrightness"]; } catch (Exception e) when (e is ManagementException or COMException) { } return null; }
    public static void Set(int v) { try { using var q = Query("WmiMonitorBrightnessMethods"); using var all = q.Get(); foreach (ManagementObject o in all) using (o) o.InvokeMethod("WmiSetBrightness", [1u, (byte)v]); } catch (Exception e) when (e is ManagementException or COMException) { } }
}
static class Audio {
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] internal class Enumerator { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEnumerator { void Enum(); [PreserveSig] int GetDefault(int flow, int role, out IDevice d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice { [PreserveSig] int Activate(in Guid iid, uint ctx, nint p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IVolume {
        void A(); void B(); void C(); void D(); [PreserveSig] int SetLevel(float v, in Guid ctx); void E(); [PreserveSig] int GetLevel(out float v);
        void F(); void G(); void H(); void I(); [PreserveSig] int SetMute(bool m, in Guid ctx); [PreserveSig] int GetMute(out bool m);
    }
    static T? With<T>(Func<IVolume, T> f) where T : struct {
        object? e = null, v = null; IDevice? d = null;
        try {
            e = new Enumerator(); if (((IEnumerator)e).GetDefault(0, 1, out d) != 0 || d.Activate(typeof(IVolume).GUID, 23, 0, out v) != 0) return null;
            return f((IVolume)v);
        } catch (COMException) { return null; }
        finally { foreach (var o in new[] { v, d, e }) if (o is not null) Marshal.ReleaseComObject(o); }
    }
    public static (float Volume, bool Muted)? Get() => With(v => { v.GetLevel(out var l); v.GetMute(out var m); return (l, m); });
    public static void Set(float? level, bool? mute) => With(v => { if (level is { } l) v.SetLevel(l, default); if (mute is { } m) v.SetMute(m, default); return 0; });
}
