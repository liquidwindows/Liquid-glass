using System.Diagnostics;
using LiquidWindows.Shell;

namespace LiquidWindows;

/// Processus a part qui retablit la barre de Windows si l'appli s'arrete ou se bloque.
sealed class Guardian : IDisposable {
    public static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);
    static string Name(int pid) => $@"Local\LiquidWindows-{pid}";
    readonly EventWaitHandle beat = new(false, EventResetMode.AutoReset, Name(Environment.ProcessId)); Process? guard;

    /// Donne signe de vie et relance le gardien s'il a disparu. A appeler chaque seconde depuis la boucle principale.
    public void Beat() {
        beat.Set();
        if (guard is { HasExited: false }) return;
        guard?.Dispose(); guard = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"--guardian {Environment.ProcessId}") { UseShellExecute = false });
    }
    public static int Run(int pid) {
        Process app;
        try { app = Process.GetProcessById(pid); } catch (ArgumentException) { NativeTaskbar.RestoreNow(); return 0; }
        using var beat = new EventWaitHandle(false, EventResetMode.AutoReset, Name(pid));
        using var exited = new ManualResetEvent(false); app.EnableRaisingEvents = true; app.Exited += (_, _) => exited.Set();
        if (app.HasExited) exited.Set();
        while (true) {
            int w = WaitHandle.WaitAny([exited, beat], Patience);
            if (w == 1) continue;
            if (w == WaitHandle.WaitTimeout) { try { app.Kill(); app.WaitForExit(2000); } catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { } }
            NativeTaskbar.RestoreNow(); return 0;
        }
    }
    public void Dispose() => beat.Dispose();
}
