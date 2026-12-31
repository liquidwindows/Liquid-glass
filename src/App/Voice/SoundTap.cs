using System.Runtime.InteropServices;

namespace LiquidWindows.Voice;

/// Ecoute le micro, ou ce que Windows joue (`loop`), au format demande : Windows fait la conversion.
sealed unsafe class SoundTap : IDisposable {
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEnumerator { void Enum(); [PreserveSig] int GetDefault(int flow, int role, out IDevice d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice { [PreserveSig] int Activate(in Guid iid, uint ctx, nint p, [MarshalAs(UnmanagedType.IUnknown)] out object o); void Store(); [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id); }
    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IClient {
        [PreserveSig] int Initialize(int share, uint flags, long buffer, long period, void* format, nint session); void BufferSize(); void Latency(); void Padding(); void Supported();
        void MixFormat(); void Period(); [PreserveSig] int Start(); [PreserveSig] int Stop(); void Reset(); void Event(); [PreserveSig] int Service(in Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    }
    [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICapture { [PreserveSig] int Get(out byte* data, out uint frames, out uint flags, nint pos, nint qpc); [PreserveSig] int Release(uint frames); [PreserveSig] int Next(out uint frames); }

    readonly bool loop; readonly int rate, channels; readonly Action<float[]> got; volatile bool stop; readonly Thread thread; string said = "";
    /// Vide tant que tout va bien ; sinon la raison (micro absent, acces refuse).
    public volatile string Trouble = ""; public bool Denied;
    public SoundTap(bool loop, int rate, int channels, Action<float[]> got) { (this.loop, this.rate, this.channels, this.got) = (loop, rate, channels, got); thread = new Thread(Loop) { IsBackground = true, Name = loop ? "son du PC" : "micro" }; thread.Start(); }
    void Loop() {
        while (!stop) {
            try { Listen(); Trouble = ""; } catch (Exception e) { Denied = e.HResult == unchecked((int)0x80070005); Trouble = e.Message; if (said != e.Message) { said = e.Message; Console.Error.WriteLine($"{thread.Name} : {e.Message}"); } }
            for (int i = 0; i < 15 && !stop; i++) Thread.Sleep(100);
        }
    }
    static void Ok(int hr) => Marshal.ThrowExceptionForHR(hr);
    string? DefaultId(IEnumerator e) { if (e.GetDefault(loop ? 0 : 1, loop ? 1 : 2, out var d) != 0) return null; try { return d.GetId(out var id) == 0 ? id : null; } finally { Marshal.ReleaseComObject(d); } }
    void Listen() {
        object? en = null, client = null, cap = null; IDevice? dev = null;
        try {
            en = new SystemState.Audio.Enumerator(); var e = (IEnumerator)en; Ok(e.GetDefault(loop ? 0 : 1, loop ? 1 : 2, out dev)); Ok(dev.GetId(out var id)); Ok(dev.Activate(typeof(IClient).GUID, 23, 0, out client)); var c = (IClient)client;
            var f = stackalloc byte[18]; *(ushort*)f = 3; *(ushort*)(f + 2) = (ushort)channels; *(int*)(f + 4) = rate; *(int*)(f + 8) = rate * channels * 4; *(ushort*)(f + 12) = (ushort)(channels * 4); *(ushort*)(f + 14) = 32; *(ushort*)(f + 16) = 0;
            Ok(c.Initialize(0, 0x88000000u | (loop ? 0x20000u : 0), 2_000_000, 0, f, 0)); Ok(c.Service(typeof(ICapture).GUID, out cap)); var k = (ICapture)cap; Ok(c.Start()); Trouble = ""; Denied = false; said = ""; long checkedAt = Environment.TickCount64;
            while (!stop) {
                Thread.Sleep(15); while (true) { Ok(k.Next(out uint n)); if (n == 0) break; Ok(k.Get(out var data, out n, out uint flags, 0, 0)); var x = new float[n * channels]; if ((flags & 2) == 0) new ReadOnlySpan<float>(data, x.Length).CopyTo(x); Ok(k.Release(n)); if (x.Length > 0) got(x); }
                if (Environment.TickCount64 - checkedAt > 2000) { checkedAt = Environment.TickCount64; if (DefaultId(e) != id) break; } // autre micro ou autre casque : on le suit
            }
            c.Stop();
        } finally { foreach (var o in new[] { cap, client, dev, en }) if (o is not null) Marshal.ReleaseComObject(o); }
    }
    public void Dispose() { stop = true; if (Thread.CurrentThread != thread) thread.Join(1500); }
}
