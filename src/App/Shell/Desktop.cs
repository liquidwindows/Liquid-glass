using System.Runtime.InteropServices;
using LiquidWindows.Core;

namespace LiquidWindows.Shell;

static class Desktop {
    static volatile bool full; static long readAt; static int reading;
    /// Derniere valeur connue, relue sur un autre thread cinq fois par seconde au plus : l'Explorateur peut etre lent.
    public static bool IsFullscreen(Rectangle screen) {
        if (Environment.TickCount64 - Volatile.Read(ref readAt) > 200 && Interlocked.Exchange(ref reading, 1) == 0)
            Task.Run(() => { try { full = ReadFullscreen(screen); } finally { Volatile.Write(ref readAt, Environment.TickCount64); reading = 0; } });
        return full;
    }
    static bool ReadFullscreen(Rectangle screen) {
        if (Native.SHQueryUserNotificationState(out int s) == 0 && s == 3) return true; // jeu en plein ecran exclusif
        nint h = Native.GetForegroundWindow(); if (h == 0 || h == Native.FindWindowW("Progman", null)) return false;
        if (!Native.GetWindowRect(h, out var r)) return false;
        return ClassOf(h) is not "WorkerW" && Fullscreen.Is(Rectangle.FromLTRB(r.L, r.T, r.R, r.B), Native.GetWindowLongPtrW(h, -16), screen);
    }
    /// Presentation, ou appli qui demande a ne pas etre derangee.
    public static bool Presenting() => Native.SHQueryUserNotificationState(out int s) == 0 && s is 2 or 3 or 4;
    static unsafe string ClassOf(nint h) { var b = stackalloc char[64]; return new(b, 0, Native.GetClassNameW(h, b, 64)); }
    /// Le meme raccourci que ferait la personne au clavier. Windows l'ignore si une appli administrateur est devant : la barre passe alors devant elle.
    public static void Keys(nint bar, params byte[] k) { if (Native.Elevated(Native.GetForegroundWindow())) Native.SetForegroundWindow(bar); foreach (var b in k) Native.keybd_event(b, 0, 0, 0); foreach (var b in k.Reverse()) Native.keybd_event(b, 0, 2, 0); }
    public static void OpenStart(nint bar) => Keys(bar, 0x5B);
    public static bool Animations => !Native.SystemParametersInfoW(0x1042, 0, out int v, 0) || v != 0;
    public static bool Transparency => new Windows.UI.ViewManagement.UISettings().AdvancedEffectsEnabled;
}

/// Bande invisible de 2 px en bas de l'ecran : Windows nous previent quand la souris la touche.
sealed class EdgeTrigger : IDisposable {
    static readonly Native.WndProc proc = (h, m, w, l) => { if (m == 0x200) current?.Touched?.Invoke(); if (m == DeskRoom.Told && w == 1) current?.Moved?.Invoke(); return m == 0x21 ? 3 : m == 0x10 ? 0 : Native.DefWindowProcW(h, m, w, l); };
    static EdgeTrigger? current; static bool registered; nint handle; bool on;
    public event Action? Touched, Moved; public nint Handle => handle; public void Touch() => Touched?.Invoke();
    public EdgeTrigger(Rectangle screen) {
        current = this;
        if (!registered) { var c = new Native.WNDCLASS { proc = proc, name = "LiquidWindowsEdge", cursor = Native.LoadCursorW(0, 32512) }; Native.RegisterClassW(ref c); registered = true; }
        handle = Native.CreateWindowExW(0x8 | 0x80 | 0x80000 | 0x8000000, "LiquidWindowsEdge", "", 0x80000000, screen.Left, screen.Bottom - 2, screen.Width, 2, 0, 0, 0, 0);
        Native.SetLayeredWindowAttributes(handle, 0, 1, 2);
    }
    public void Move(Rectangle s) => Native.SetWindowPos(handle, -1, s.Left, s.Bottom - 2, s.Width, 2, 0x10);
    public bool Enabled { get => on; set { if (value) Native.SetWindowPos(handle, -1, 0, 0, 0, 0, 0x13); if (on == value) return; on = value; Native.ShowWindow(handle, value ? 8 : 0); } }
    public void Dispose() { Native.DestroyWindow(handle); current = null; }
}

/// Place gardee en bas de l'ecran, comme pour la barre de Windows : les fenetres agrandies s'arretent au-dessus. Windows la rend quand la fenetre disparait.
/// Les appels attendent l'Explorateur : ils se font a part, pour ne jamais bloquer la barre.
sealed class DeskRoom(nint window) : IDisposable {
    public const uint Told = 0x8001; // WM_APP + 1
    [StructLayout(LayoutKind.Sequential)] struct Data { public int Size; public nint Window; public uint Callback, Edge; public Native.RECT Rect; public nint Param; }
    [DllImport("shell32")] static extern nuint SHAppBarMessage(uint what, ref Data d);
    readonly object turn = new(); Task last = Task.CompletedTask; bool listed; (int Top, int Bottom) given = (-1, -1); int height; Rectangle screen;
    /// Hauteur a garder ; 0 rend la place. Sans effet si rien n'a change.
    public void Set(int h, Rectangle on) { if (h == height && on == screen) return; (height, screen) = (h, on); Again(); }
    /// Windows a deplace quelque chose, ou l'Explorateur a redemarre (`lost`) : la demande est a refaire.
    public void Again(bool lost = false) { int h = height; var on = screen; lock (turn) last = last.ContinueWith(_ => Ask(h, on, lost), TaskScheduler.Default); }
    void Ask(int h, Rectangle on, bool lost) {
        var d = new Data { Size = Marshal.SizeOf<Data>(), Window = window, Callback = Told, Edge = 3 }; if (lost) { SHAppBarMessage(1, ref d); /* le meme signal arrive quand seule l'echelle change : la demande tient encore */ listed = false; given = (-1, -1); }
        if (h <= 0) { if (listed) SHAppBarMessage(1, ref d); listed = false; given = (-1, -1); return; }
        if (!listed) { listed = SHAppBarMessage(0, ref d) != 0; if (!listed) return; }
        d.Rect = new() { L = on.Left, T = on.Bottom - h, R = on.Right, B = on.Bottom }; SHAppBarMessage(2, ref d);
        // La barre de Windows, meme masquee, garde souvent deja sa place : on n'ajoute que ce qui manque.
        d.Rect.T = Math.Min(d.Rect.B, on.Bottom - h); if (given == (d.Rect.T, d.Rect.B)) return; given = (d.Rect.T, d.Rect.B); SHAppBarMessage(3, ref d);
    }
    /// Apres un plantage : demande et rend une place minuscule, pour que Windows refasse ses comptes sans la barre disparue.
    public static void Sweep() {
        using var w = new EdgeTrigger(new(0, 0, Native.GetSystemMetrics(0), Native.GetSystemMetrics(1))); var room = new DeskRoom(w.Handle); room.Set(3, new(0, 0, Native.GetSystemMetrics(0), Native.GetSystemMetrics(1))); room.Dispose();
    }
    /// Bas de la zone laissee aux fenetres agrandies.
    public static int Floor { get { SystemParametersInfoW(0x30, 0, out var r, 0); return r.B; } }
    [DllImport("user32")] static extern bool SystemParametersInfoW(uint what, uint n, out Native.RECT r, uint f);
    public void Dispose() { height = 0; Again(); Task t; lock (turn) t = last; try { t.Wait(1500); } catch (AggregateException) { } }
}

/// Raccourci dans le dossier Demarrage de l'utilisateur.
static class Autostart {
    static string Link => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Liquid Windows.lnk");
    public static bool Exists => File.Exists(Link);
    public static void Set(bool on) {
        if (!on) { File.Delete(Link); return; }
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!; dynamic l = shell.CreateShortcut(Link);
        l.TargetPath = Environment.ProcessPath; l.WorkingDirectory = AppContext.BaseDirectory; l.Save();
    }
}
