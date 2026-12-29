using System.Diagnostics;

namespace LiquidWindows.Tools;

static class Power {
    /// Extinction normale : Windows laisse les applis demander d'enregistrer. Jamais forcee.
    public static void Off() => Ask("/s /t 0"); public static void Restart() => Ask("/r /t 0"); public static void LogOff() => Ask("/l");
    static void Ask(string what) { try { using var _ = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), what) { CreateNoWindow = true, UseShellExecute = false }); } catch (System.ComponentModel.Win32Exception e) { Console.Error.WriteLine($"session : {e.Message}"); } }
    /// Hors du thread d'affichage : l'appel ne revient qu'au reveil.
    /// Certains portables recents refusent cette veille : eteindre l'ecran les fait alors s'endormir d'eux-memes.
    public static void Sleep(bool deep, nint window) => Task.Run(() => { if (Application.SetSuspendState(deep ? PowerState.Hibernate : PowerState.Suspend, false, false)) return; Console.Error.WriteLine("veille refusee"); if (!deep) Native.PostMessageW(window, 0x112, 0xF170, 2); });
    public static readonly bool CanHibernate = Native.IsPwrHibernateAllowed();
    static bool awake;
    /// A appeler depuis le meme thread : Windows oublie la demande quand il se termine.
    public static void Awake(bool on) { if (on == awake) return; awake = on; Native.SetThreadExecutionState(on ? 0x80000003u : 0x80000000u); }
    /// Une autre appli garde l'ecran allume. Notre propre demande est retiree le temps de regarder ; meme thread que `Awake`.
    public static bool OthersAsk() { bool was = awake; Awake(false); try { return Native.ScreenAsked(); } finally { Awake(was); } }
    /// Force la fermeture d'une appli que Windows dit bloquee. Reverifie juste avant : elle a pu se debloquer.
    public static bool Kill(nint window) {
        if (!Native.IsHungAppWindow(window)) return false; Native.GetWindowThreadProcessId(window, out var pid); if (pid == 0 || pid == Environment.ProcessId) return false;
        try { using var p = Process.GetProcessById((int)pid); if (p.ProcessName.Equals("explorer", StringComparison.OrdinalIgnoreCase)) return false; p.Kill(); return true; } catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { return false; }
    }
}
