using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LiquidWindows.SystemState;

/// Son d'une appli ; ses differents processus sont regles ensemble.
sealed record AppSound(string Key, string Name, string? Path, float Volume, bool Muted);

static class Mixer {
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEnumerator { void Enum(); [PreserveSig] int GetDefault(int flow, int role, out IDevice d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice { [PreserveSig] int Activate(in Guid iid, uint ctx, nint p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IManager { void Control(); void Volume(); [PreserveSig] int Sessions(out ISessions s); }
    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISessions { [PreserveSig] int Count(out int n); [PreserveSig] int Get(int i, [MarshalAs(UnmanagedType.IUnknown)] out object s); }
    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IControl { [PreserveSig] int State(out int s); void A(); void B(); void C(); void D(); void E(); void F(); void G(); void H(); void I(); void J(); [PreserveSig] int Pid(out uint pid); [PreserveSig] int IsSystem(); }
    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IVolume { [PreserveSig] int Set(float v, in Guid ctx); [PreserveSig] int Get(out float v); [PreserveSig] int SetMute(int m, in Guid ctx); [PreserveSig] int GetMute(out int m); }

    static void Each(Action<IControl, IVolume, string, string?> f) {
        object? en = null, man = null; IDevice? dev = null; ISessions? list = null;
        try {
            en = new Audio.Enumerator(); if (((IEnumerator)en).GetDefault(0, 1, out dev) != 0 || dev.Activate(typeof(IManager).GUID, 23, 0, out man) != 0 || ((IManager)man).Sessions(out list) != 0 || list.Count(out int n) != 0) return;
            for (int i = 0; i < n; i++) {
                if (list.Get(i, out var o) != 0) continue;
                try { var c = (IControl)o; if (c.State(out int st) != 0 || st == 2) continue; c.Pid(out var pid); bool sys = c.IsSystem() == 0 || pid == 0; string? path = sys ? null : PathOf(pid); if (!sys && path is null) continue; f(c, (IVolume)o, path?.ToLowerInvariant() ?? "", path); }
                finally { Marshal.ReleaseComObject(o); }
            }
        } catch (COMException) { } finally { foreach (var o in new object?[] { list, man, dev, en }) if (o is not null) Marshal.ReleaseComObject(o); }
    }
    static unsafe string? PathOf(uint pid) { nint p = Native.OpenProcess(0x1000, false, pid); if (p == 0) return null; var b = stackalloc char[1024]; uint n = 1024; bool ok = Native.QueryFullProcessImageNameW(p, 0, b, ref n); Native.CloseHandle(p); return ok ? new(b, 0, (int)n) : null; }
    static readonly Dictionary<string, string> names = new();
    static string NameOf(string? path) {
        if (path is null) return Core.L.T("Sons du système"); if (names.TryGetValue(path, out var n)) return n; n = System.IO.Path.GetFileNameWithoutExtension(path);
        try { if (FileVersionInfo.GetVersionInfo(path).FileDescription is { Length: > 0 } d) n = d.Trim(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } return names[path] = n;
    }
    public static List<AppSound> Read() { var l = new List<AppSound>(); Each((_, v, key, path) => { if (l.Exists(a => a.Key == key) || v.Get(out var x) != 0) return; v.GetMute(out var m); l.Add(new(key, NameOf(path), path, x, m != 0)); }); return l.OrderBy(a => a.Path is null).ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList(); }
    public static void Set(string key, float? volume, bool? mute) => Each((_, v, k, _) => { if (k != key) return; if (volume is { } x) v.Set(Math.Clamp(x, 0, 1), default); if (mute is { } m) v.SetMute(m ? 1 : 0, default); });
}
