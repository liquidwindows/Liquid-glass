using System.Runtime.InteropServices;

namespace LiquidWindows;

static unsafe partial class Native {
    public delegate nint WndProc(nint h, uint m, nint w, nint l);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct WNDCLASS { public uint style; public WndProc proc; public int a, b; public nint inst, icon, cursor, brush; public string? menu; public string name; }
    [StructLayout(LayoutKind.Sequential)] public struct MSG { public nint h; public uint m; public nint w, l; public uint t; public int x, y; }
    [DllImport("user32", CharSet = CharSet.Unicode, SetLastError = true)] public static extern ushort RegisterClassW(ref WNDCLASS c);
    [DllImport("user32", CharSet = CharSet.Unicode, SetLastError = true)] public static extern nint CreateWindowExW(uint ex, string cls, string title, uint style, int x, int y, int w, int h, nint parent, nint menu, nint inst, nint p);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern nint DefWindowProcW(nint h, uint m, nint w, nint l);
    [DllImport("user32")] public static extern bool PeekMessageW(out MSG m, nint h, uint a, uint b, uint r);
    [DllImport("user32")] public static extern nint DispatchMessageW(ref MSG m);
    [DllImport("user32")] public static extern bool TranslateMessage(ref MSG m);
    [DllImport("user32")] public static extern bool ShowWindow(nint h, int c);
    [DllImport("user32")] public static extern bool SetWindowPos(nint h, nint after, int x, int y, int w, int hh, uint f);
    [DllImport("user32")] public static extern bool DestroyWindow(nint h);
    [DllImport("user32", SetLastError = true)] public static extern bool SetWindowDisplayAffinity(nint h, uint a);
    [DllImport("user32")] public static extern bool SetLayeredWindowAttributes(nint h, uint k, byte a, uint f);
    [DllImport("user32")] public static extern bool SetProcessDpiAwarenessContext(nint c);
    [DllImport("user32")] public static extern nint MonitorFromPoint(Point p, uint f);
    [DllImport("user32")] public static extern int GetSystemMetrics(int i);
    [DllImport("user32")] public static extern bool RegisterHotKey(nint h, int id, uint mod, uint vk);
    [DllImport("user32")] public static extern uint MsgWaitForMultipleObjects(uint n, nint* h, bool all, uint ms, uint mask);
    [DllImport("combase", CharSet = CharSet.Unicode)] public static extern int WindowsCreateString(string s, int n, out nint h);
    [DllImport("combase")] public static extern int WindowsDeleteString(nint h);
    [DllImport("combase")] public static extern int RoGetActivationFactory(nint cls, in Guid iid, out nint f);
    [DllImport("d3d11")] public static extern int CreateDirect3D11DeviceFromDXGIDevice(nint dxgi, out nint insp);
    [DllImport("user32")] public static extern nint GetWindowLongPtrW(nint h, int i);
    [DllImport("user32")] public static extern nint SetWindowLongPtrW(nint h, int i, nint v);
    [DllImport("user32")] public static extern bool GetCursorPos(out Point p);
    [DllImport("user32")] public static extern uint GetDpiForSystem();
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern nint FindWindowW(string? c, string? t);
    [DllImport("user32")] public static extern bool IsWindowVisible(nint h);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessageW(string s);
    [DllImport("user32")] public static extern bool PostMessageW(nint h, uint m, nint w, nint l);
    public delegate void WinEventProc(nint hook, uint ev, nint h, int obj, int child, uint thread, uint time);
    [DllImport("user32")] public static extern nint SetWinEventHook(uint min, uint max, nint mod, WinEventProc p, uint pid, uint tid, uint flags);
    [DllImport("user32")] public static extern bool UnhookWinEvent(nint h);
    [DllImport("user32")] public static extern uint GetWindowThreadProcessId(nint h, out uint pid);
    public delegate bool EnumProc(nint h, nint l);
    [DllImport("user32")] public static extern bool EnumWindows(EnumProc p, nint l);
    [DllImport("user32")] public static extern bool IsWindow(nint h);
    [DllImport("user32")] public static extern bool IsIconic(nint h);
    [DllImport("user32")] public static extern nint GetWindow(nint h, uint c);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern int GetWindowTextW(nint h, char* s, int n);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern int GetClassNameW(nint h, char* s, int n);
    [DllImport("user32")] public static extern nint GetForegroundWindow();
    [DllImport("user32")] public static extern bool SetForegroundWindow(nint h);
    [DllImport("user32")] public static extern bool ShowWindowAsync(nint h, int c);
    [DllImport("user32")] public static extern bool GetWindowRect(nint h, out RECT r);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [DllImport("dwmapi")] public static extern int DwmGetWindowAttribute(nint h, int a, out int v, int n);
    [DllImport("kernel32")] public static extern nint OpenProcess(uint a, bool i, uint pid);
    [DllImport("kernel32")] public static extern bool CloseHandle(nint h);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] public static extern bool QueryFullProcessImageNameW(nint h, uint f, char* s, ref uint n);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] public static extern int GetApplicationUserModelId(nint h, ref uint n, char* s);
    [DllImport("kernel32")] public static extern bool GetProcessTimes(nint h, out long c, out long e, out long k, out long u);
    [DllImport("gdi32")] public static extern bool DeleteObject(nint h);
    [DllImport("user32")] public static extern short GetAsyncKeyState(int k);
    [DllImport("user32")] public static extern nint SetCapture(nint h);
    [DllImport("user32")] public static extern bool ReleaseCapture();
    [DllImport("user32")] public static extern nint LoadCursorW(nint i, nint n);
    [DllImport("user32")] public static extern nint SetCursor(nint c);
    [DllImport("user32")] public static extern bool LockWorkStation();
    [DllImport("powrprof")] static extern uint CallNtPowerInformation(int level, nint input, uint inputSize, out uint state, uint size);
    [DllImport("wtsapi32", CharSet = CharSet.Unicode)] static extern bool WTSQuerySessionInformationW(nint server, int session, int what, out nint data, out int size); [DllImport("wtsapi32")] static extern void WTSFreeMemory(nint p);
    /// Session verrouillee en ce moment ; faux si Windows ne repond pas. WTSINFOEXW : niveau, puis (aligne sur 8) session, etat, drapeau.
    public static bool SessionLocked() { if (!WTSQuerySessionInformationW(0, -1, 25, out var p, out int n)) return false; try { return n >= 20 && Marshal.ReadInt32(p) == 1 && Marshal.ReadInt32(p, 16) == 0; } finally { WTSFreeMemory(p); } }
    /// Une appli (video, visio, presentation) demande a Windows de garder l'ecran allume.
    public static bool ScreenAsked() => CallNtPowerInformation(16, 0, 0, out uint s, 4) == 0 && (s & 2) != 0;
    [DllImport("advapi32")] static extern bool OpenProcessToken(nint p, uint access, out nint t);
    [DllImport("advapi32")] static extern bool GetTokenInformation(nint t, int kind, out int v, int n, out int need);
    /// La fenetre appartient a une appli lancee en administrateur. Acces refuse : c'en est une aussi.
    public static bool Elevated(nint h) {
        if (h == 0 || Environment.IsPrivilegedProcess) return false; GetWindowThreadProcessId(h, out var pid); nint p = OpenProcess(0x1000, false, pid); if (p == 0) return true;
        bool ok = OpenProcessToken(p, 8, out var t); CloseHandle(p); if (!ok) return true; ok = GetTokenInformation(t, 20, out int v, 4, out _); CloseHandle(t); return !ok || v != 0;
    }
    [DllImport("powrprof")] [return: MarshalAs(UnmanagedType.U1)] public static extern bool IsPwrHibernateAllowed();
    [DllImport("user32")] public static extern void keybd_event(byte vk, byte scan, uint f, nint x);
    [DllImport("user32")] public static extern bool SystemParametersInfoW(uint a, uint b, out int v, uint f);
    [DllImport("shell32")] public static extern int SHQueryUserNotificationState(out int s);
    [DllImport("kernel32")] public static extern uint WaitForSingleObject(nint h, uint ms);
    [DllImport("kernel32")] public static extern uint SetThreadExecutionState(uint f);
    [StructLayout(LayoutKind.Sequential)] public struct LASTINPUTINFO { public uint Size, Tick; }
    [DllImport("user32")] public static extern bool GetLastInputInfo(ref LASTINPUTINFO i);
    [DllImport("kernel32")] public static extern uint GetCurrentThreadId();
    [DllImport("user32")] public static extern bool AttachThreadInput(uint a, uint b, bool on);
    [DllImport("user32")] public static extern bool IsHungAppWindow(nint h);
    public static uint LastInput() { var i = new LASTINPUTINFO { Size = 8 }; return GetLastInputInfo(ref i) ? i.Tick : 0; }
    public static double IdleSeconds() => unchecked((uint)Environment.TickCount - LastInput()) / 1000.0;
    [DllImport("shcore")] public static extern int GetDpiForMonitor(nint m, int kind, out uint x, out uint y);
    [DllImport("wtsapi32")] public static extern bool WTSRegisterSessionNotification(nint h, uint f);
    [DllImport("user32")] public static extern nint RegisterPowerSettingNotification(nint h, in Guid g, uint f);
}
