using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace LiquidWindows.Shell;

sealed record TrayIcon(nint Window, uint Id, Guid Guid, uint Callback, uint Version, bool Hidden, string Tip, byte[]? Pixels, int Stamp) { public const int Px = 32; }

/// Icones des applis en arriere-plan (Discord, Steam...). Les applis les envoient a la fenetre « Shell_TrayWnd » : on se place devant celle
/// de Windows, on note l'icone, puis on lui transmet chaque message tel quel. Si l'appli s'arrete, Windows a donc toujours tout.
sealed unsafe class Tray : IDisposable {
    public const string Title = "LiquidWindowsTray"; const string Class = "Shell_TrayWnd";
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern nint FindWindowExW(nint parent, nint after, string? c, string? t);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(nint h, char* b, int n);
    [DllImport("user32")] static extern nint SendMessageTimeoutW(nint h, uint m, nint w, nint l, uint flags, uint ms, out nint r);
    [DllImport("user32")] static extern bool SendNotifyMessageW(nint h, uint m, nint w, nint l);
    [DllImport("user32")] static extern bool AllowSetForegroundWindow(uint pid);
    [DllImport("user32")] static extern bool ChangeWindowMessageFilterEx(nint h, uint m, uint action, nint p);
    [DllImport("shlwapi")] static extern nint SHAllocShared(void* data, uint size, uint pid);
    [DllImport("shlwapi")] static extern void* SHLockShared(nint h, uint pid);
    [DllImport("shlwapi")] static extern bool SHUnlockShared(void* p);
    [DllImport("shlwapi")] static extern bool SHFreeShared(nint h, uint pid);
    [StructLayout(LayoutKind.Sequential)] struct CopyData { public nint Kind; public uint Size; public nint Data; }
    // Deja montres pres de l'heure : son, reseau, batterie.
    static readonly HashSet<Guid> known = [new("7820ae73-23e3-4229-82c1-e41cb67d5b9c"), new("7820ae74-23e3-4229-82c1-e41cb67d5b9c"), new("7820ae75-23e3-4229-82c1-e41cb67d5b9c")];

    /// Barre de Windows, sans confondre avec la notre.
    public static nint Native_() { nint h = 0; while ((h = FindWindowExW(0, h, Class, null)) != 0) if (!Ours(h)) return h; return 0; }
    static bool Ours(nint h) { var b = stackalloc char[32]; int n = GetWindowTextW(h, b, 32); return new ReadOnlySpan<char>(b, n).SequenceEqual(Title); }

    readonly object gate = new(); readonly List<TrayIcon> all = new(); Thread? thread; Native.WndProc? proc; volatile bool stop; nint window; int stamp;
    volatile IReadOnlyList<TrayIcon> items = []; public IReadOnlyList<TrayIcon> Items { get => items; set => items = value; }
    public int Messages; public string? LastBar;

    public void Start() { if (thread is not null) return; thread = new(Loop) { IsBackground = true, Name = "arriere-plan" }; thread.Start(); }
    void Loop() {
        proc = Proc; var c = new Native.WNDCLASS { proc = proc, name = Class };
        if (Native.RegisterClassW(ref c) == 0) { Console.Error.WriteLine("arriere-plan : classe refusee"); return; }
        window = Native.CreateWindowExW(0x8 | 0x80 | 0x8000000, Class, Title, 0x80000000, 0, 0, 0, 0, 0, 0, 0, 0); if (window == 0) return;
        ChangeWindowMessageFilterEx(window, 0x4A, 1, 0); Front();
        // Demande aux applis de renvoyer leurs icones, comme apres un redemarrage de l'Explorateur.
        SendNotifyMessageW(0xFFFF, NativeTaskbar.TaskbarCreated, 0, 0);
        while (!stop) {
            while (Native.PeekMessageW(out var m, 0, 0, 0, 1)) { Native.TranslateMessage(ref m); Native.DispatchMessageW(ref m); }
            Front(); Purge(); nint none = 0; Native.MsgWaitForMultipleObjects(0, &none, false, 500, 0x4FF);
        }
        Native.DestroyWindow(window);
    }
    /// Les applis parlent a la premiere fenetre trouvee : il faut rester devant.
    void Front() { if (Native.FindWindowW(Class, null) != window) Native.SetWindowPos(window, -1, 0, 0, 0, 0, 0x13); }
    void Purge() { lock (gate) if (all.RemoveAll(i => !Native.IsWindow(i.Window)) > 0) Publish(); }
    void Publish() => items = all.Where(i => !i.Hidden && i.Pixels is not null && !known.Contains(i.Guid)).ToArray();

    nint Proc(nint h, uint m, nint w, nint l) {
        if (m != 0x4A) return m == 0x10 ? 0 : Native.DefWindowProcW(h, m, w, l);
        var d = (CopyData*)l; bool mine = false; Interlocked.Increment(ref Messages);
        try {
            if (d->Kind == 0 && d->Size >= 64) return Bar(w, d);
            if (d->Kind == 1 && d->Size >= 960 && *(uint*)d->Data == 0x34753423) mine = Icon((byte*)d->Data);
        } catch (Exception e) { Console.Error.WriteLine($"arriere-plan : {e.Message}"); }
        nint r = Forward(w, l); return r != 0 || mine ? 1 : 0;
    }
    static nint Forward(nint w, nint l) { nint t = Native_(); return t != 0 && SendMessageTimeoutW(t, 0x4A, w, l, 2, 3000, out var r) != 0 ? r : 0; }

    /// Questions sur la place de la barre : la reponse passe par un bloc de memoire destine a notre processus, qu'il faut recopier pour l'Explorateur.
    nint Bar(nint w, CopyData* d) {
        var buf = stackalloc byte[(int)Math.Min(d->Size, 256)]; int n = (int)Math.Min(d->Size, 256); Buffer.MemoryCopy((void*)d->Data, buf, n, n);
        var c = new CopyData { Kind = 0, Size = (uint)n, Data = (nint)buf }; nint shared = (nint)(*(long*)(buf + 48)); LastBar = $"taille {d->Size}, message {*(uint*)(buf + 40)}, bloc {shared != 0}";
        if (shared == 0) return Forward(w, (nint)(&c));
        uint me = (uint)Environment.ProcessId; Native.GetWindowThreadProcessId(Native_(), out var pid); void* ours = SHLockShared(shared, me); if (ours is null || pid == 0) return Forward(w, (nint)(&c));
        const uint size = 40; nint copy = SHAllocShared(ours, size, pid); nint r = 0;
        try {
            if (copy == 0) return 0; *(long*)(buf + 48) = copy; r = Forward(w, (nint)(&c)); void* back = SHLockShared(copy, pid); if (back is not null) { Buffer.MemoryCopy(back, ours, size, size); SHUnlockShared(back); }
            return r;
        } finally { SHUnlockShared(ours); if (copy != 0) SHFreeShared(copy, pid); }
    }
    /// Structure NOTIFYICONDATA, toujours au format 32 bits dans ce message.
    bool Icon(byte* p) {
        uint what = *(uint*)(p + 4), id = *(uint*)(p + 16), flags = *(uint*)(p + 20), callback = *(uint*)(p + 24); nint win = *(int*)(p + 12), icon = *(int*)(p + 28); var guid = (flags & 0x20) != 0 ? *(Guid*)(p + 944) : Guid.Empty;
        lock (gate) {
            int at = all.FindIndex(i => guid != Guid.Empty && i.Guid == guid || i.Window == win && i.Id == id && (guid == Guid.Empty || i.Guid == Guid.Empty));
            if (what == 2) { if (at < 0) return false; all.RemoveAt(at); Publish(); return true; }
            if (what == 4) { if (at < 0) return false; all[at] = all[at] with { Version = *(uint*)(p + 808) }; return true; }
            if (what > 1 || at < 0 && ((flags & 2) == 0 || win == 0)) return false;
            var o = at >= 0 ? all[at] : new(win, id, guid, 0, 0, false, "", null, 0);
            if (win != 0) o = o with { Window = win, Id = id };
            if ((flags & 1) != 0) o = o with { Callback = callback };
            if ((flags & 2) != 0) o = o with { Pixels = Pixels(icon), Stamp = ++stamp };
            if ((flags & 4) != 0) o = o with { Tip = Text((char*)(p + 32), 128) };
            if ((flags & 8) != 0 && (*(uint*)(p + 292) & 1) != 0) o = o with { Hidden = (*(uint*)(p + 288) & 1) != 0 };
            if (at >= 0) all[at] = o; else all.Add(o); Publish(); return true;
        }
    }
    static string Text(char* s, int max) { int n = 0; while (n < max && s[n] != 0) n++; return new string(s, 0, n).Trim(); }
    static byte[]? Pixels(nint icon) {
        if (icon == 0) return null;
        try {
            using var i = System.Drawing.Icon.FromHandle(icon); using var b = i.ToBitmap(); int n = Math.Max(b.Width, b.Height); if (n is 0 or > 256) return null; var src = new byte[n * n * 4];
            var bits = b.LockBits(new(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            for (int y = 0; y < b.Height; y++) Marshal.Copy(bits.Scan0 + y * bits.Stride, src, y * n * 4, b.Width * 4); b.UnlockBits(bits);
            for (int k = 0; k < src.Length; k += 4) for (int c = 0; c < 3; c++) src[k + c] = (byte)((src[k + c] * src[k + 3] + 127) / 255);
            return Core.IconPixels.Prepare(src, n, TrayIcon.Px);
        } catch (Exception e) when (e is ArgumentException or ExternalException) { return null; }
    }
    /// Transmet un clic a l'appli, comme le ferait la barre de Windows.
    public static void Click(TrayIcon i, bool right, bool twice, Point at) {
        Native.GetWindowThreadProcessId(i.Window, out var pid); AllowSetForegroundWindow(pid);
        void S(uint m) { bool v4 = i.Version >= 4; SendNotifyMessageW(i.Window, i.Callback, v4 ? (nint)((at.Y & 0xFFFF) << 16 | at.X & 0xFFFF) : (nint)i.Id, v4 ? (nint)((i.Id & 0xFFFF) << 16 | m) : (nint)m); }
        S(0x200); S(right ? 0x204u : twice ? 0x203u : 0x201u); S(right ? 0x205u : 0x202u); if (i.Version >= 3) { if (right) S(0x7B); else if (!twice) S(0x400); }
    }
    public void Dispose() { stop = true; if (window != 0) Native.PostMessageW(window, 0, 0, 0); thread?.Join(1500); }
}
