using System.Diagnostics;

namespace LiquidWindows.Tools;

static class Power {
    /// Extinction normale : Windows laisse les applis demander d'enregistrer. Jamais forcee.
    public static void Off() { using var _ = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), "/s /t 0") { CreateNoWindow = true, UseShellExecute = false }); }
    static bool awake;
    /// A appeler depuis le meme thread : Windows oublie la demande quand il se termine.
    public static void Awake(bool on) { if (on == awake) return; awake = on; Native.SetThreadExecutionState(on ? 0x80000003u : 0x80000000u); }
    /// Force la fermeture d'une appli que Windows dit bloquee. Reverifie juste avant : elle a pu se debloquer.
    public static bool Kill(nint window) {
        if (!Native.IsHungAppWindow(window)) return false; Native.GetWindowThreadProcessId(window, out var pid); if (pid == 0 || pid == Environment.ProcessId) return false;
        try { using var p = Process.GetProcessById((int)pid); if (p.ProcessName.Equals("explorer", StringComparison.OrdinalIgnoreCase)) return false; p.Kill(); return true; } catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { return false; }
    }
}
