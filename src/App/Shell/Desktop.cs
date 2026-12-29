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
    static readonly Native.WndProc proc = (h, m, w, l) => { if (m == 0x200) current?.Touched?.Invoke(); return m == 0x21 ? 3 : m == 0x10 ? 0 : Native.DefWindowProcW(h, m, w, l); };
    static EdgeTrigger? current; static bool registered; nint handle; bool on;
    public event Action? Touched; public nint Handle => handle; public void Touch() => Touched?.Invoke();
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
