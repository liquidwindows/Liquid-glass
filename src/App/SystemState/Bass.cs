using System.Runtime.InteropServices;
using LiquidWindows.Core;

namespace LiquidWindows.SystemState;

/// Ecoute le son que Windows joue deja (pas le micro) et n'en garde que la force des basses : rien n'est enregistre.
sealed unsafe class BassListener : IDisposable {
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEnumerator { void Enum(); [PreserveSig] int GetDefault(int flow, int role, out IDevice d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice { [PreserveSig] int Activate(in Guid iid, uint ctx, nint p, [MarshalAs(UnmanagedType.IUnknown)] out object o); void Store(); [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id); }
    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IClient {
        [PreserveSig] int Initialize(int share, uint flags, long buffer, long period, nint format, nint session); void BufferSize(); void Latency(); void Padding(); void Supported();
        [PreserveSig] int MixFormat(out nint f); void Period(); [PreserveSig] int Start(); [PreserveSig] int Stop(); void Reset(); void Event(); [PreserveSig] int Service(in Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    }
    [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICapture { [PreserveSig] int Get(out byte* data, out uint frames, out uint flags, nint pos, nint qpc); [PreserveSig] int Release(uint frames); [PreserveSig] int Next(out uint frames); }

    public readonly Equalizer Bands = new(); readonly AutoResetEvent wake = new(false); volatile bool active, stop; volatile float level, sound, voice; int fails;
    public float Level => active ? level : 0; public float Sound => active ? sound : 0; public float Voice => active ? voice : 0;
    public bool Active { set { if (active == value) return; active = value; if (value) wake.Set(); } }
    public BassListener() => new Thread(Loop) { IsBackground = true, Name = "basses" }.Start();
    void Loop() {
        while (!stop) {
            if (!active) { level = sound = voice = 0; wake.WaitOne(); continue; }
            try { Listen(); fails = 0; } catch (Exception e) { if (fails++ == 0) Console.Error.WriteLine($"basses : {e.Message}"); }
            level = sound = voice = 0; Bands.Quiet(); if (active && !stop) wake.WaitOne(fails > 3 ? 10000 : 1000);
        }
    }
    static string? DefaultId(IEnumerator e) { if (e.GetDefault(0, 1, out var d) != 0) return null; try { return d.GetId(out var id) == 0 ? id : null; } finally { Marshal.ReleaseComObject(d); } }
    static void Ok(int hr) => Marshal.ThrowExceptionForHR(hr);
    void Listen() {
        object? en = null, client = null, cap = null; IDevice? dev = null; nint format = 0;
        try {
            en = new Audio.Enumerator(); var e = (IEnumerator)en; Ok(e.GetDefault(0, 1, out dev)); Ok(dev.GetId(out var id)); Ok(dev.Activate(typeof(IClient).GUID, 23, 0, out client)); var c = (IClient)client;
            Ok(c.MixFormat(out format)); var f = (byte*)format; int channels = *(ushort*)(f + 2), rate = *(int*)(f + 4), bits = *(ushort*)(f + 14), tag = *(ushort*)f;
            if (tag == 0xFFFE) tag = *(ushort*)(f + 24); if (tag != 3 || bits != 32) throw new NotSupportedException($"format {tag}/{bits}");
            Ok(c.Initialize(0, 0x20000, 2_000_000, 0, format, 0)); Ok(c.Service(typeof(ICapture).GUID, out cap)); var k = (ICapture)cap; Ok(c.Start());
            var bass = new BassDetector(); long heard = Environment.TickCount64, checkedAt = heard;
            while (active && !stop) {
                Thread.Sleep(12); long now = Environment.TickCount64;
                while (true) {
                    Ok(k.Next(out uint n)); if (n == 0) break; int hr = k.Get(out var data, out n, out uint flags, 0, 0); if (hr < 0) Ok(hr); if (n == 0) break; heard = now;
                    if ((flags & 2) != 0) { bass.Reset(); Bands.Quiet(); } else { var s = new ReadOnlySpan<float>(data, (int)n * channels); bass.Feed(s, channels, rate); Bands.Feed(s, channels, rate); } Ok(k.Release(n));
                }
                if (now - heard > 150) { bass.Quiet(); Bands.Quiet(); } level = now - heard > 150 ? 0 : bass.Level; sound = now - heard > 150 ? 0 : bass.Sound; voice = bass.Voice;
                // Casque branche ou debranche : on suit la nouvelle sortie.
                if (now - checkedAt > 2000) { checkedAt = now; if (DefaultId(e) != id) break; }
            }
            c.Stop();
        } finally { if (format != 0) Marshal.FreeCoTaskMem(format); foreach (var o in new[] { cap, client, dev, en }) if (o is not null) Marshal.ReleaseComObject(o); }
    }
    public void Dispose() { stop = true; active = false; wake.Set(); }
}
