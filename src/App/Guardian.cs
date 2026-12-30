using System.Diagnostics;
using System.Runtime.InteropServices;
using LiquidWindows.Shell;

namespace LiquidWindows;

/// Processus a part qui retablit la barre de Windows si l'appli s'arrete ou se bloque, et la relance apres un plantage.
/// Il porte un autre nom et n'est pas un enfant de l'appli : arreter l'appli et ses enfants ne l'emporte pas.
sealed class Guardian(string? relaunch = null) : IDisposable {
    public const string ExeName = "LiquidWindowsGuardian";
    public static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);
    const int MaxRestarts = 2;
    static string Exe => Path.Combine(AppContext.BaseDirectory, ExeName + ".exe");
    static string Name(int pid) => $@"Local\LiquidWindows-{pid}";
    [DllImport("kernel32")] static extern bool GetExitCodeProcess(SafeHandle h, out uint code);
    readonly EventWaitHandle beat = new(false, EventResetMode.AutoReset, Name(Environment.ProcessId)); Process? launcher, guard;

    /// Donne signe de vie et relance le gardien s'il a disparu. A appeler chaque seconde depuis la boucle principale.
    public void Beat() {
        beat.Set();
        if (guard is { HasExited: false }) return;
        if (launcher is not null) {
            if (!launcher.HasExited) return;
            int pid = launcher.ExitCode; launcher.Dispose(); launcher = null; guard?.Dispose(); guard = null;
            try { guard = Process.GetProcessById(pid); if (!guard.HasExited) return; } catch (ArgumentException) { }
        }
        launcher = Start("--guardian-launch");
    }
    Process? Start(string mode) { var i = new ProcessStartInfo(Exe) { UseShellExecute = false }; foreach (var a in new[] { mode, Environment.ProcessId.ToString(), relaunch ?? "" }) i.ArgumentList.Add(a); return Process.Start(i); }
    /// Intermediaire : demarre le gardien, rend son numero et disparait, ce qui coupe le lien de parente.
    public static int Launch(string pid, string relaunch) {
        var i = new ProcessStartInfo(Exe) { UseShellExecute = false }; foreach (var a in new[] { "--guardian", pid, relaunch }) i.ArgumentList.Add(a);
        using var p = Process.Start(i)!; return p.Id;
    }
    public static int Run(int pid, string relaunch) {
        Process app;
        try { app = Process.GetProcessById(pid); } catch (ArgumentException) { NativeTaskbar.RestoreNow(); return 0; }
        var handle = app.SafeHandle; bool hung = false;
        using var beat = new EventWaitHandle(false, EventResetMode.AutoReset, Name(pid));
        using var exited = new ManualResetEvent(false); app.EnableRaisingEvents = true; app.Exited += (_, _) => exited.Set(); if (app.HasExited) exited.Set();
        while (true) {
            int w = WaitHandle.WaitAny([exited, beat], Patience); if (w == 1) continue;
            if (w == WaitHandle.WaitTimeout) { hung = true; try { app.Kill(); app.WaitForExit(2000); } catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { } }
            break;
        }
        // 0 : sortie normale ; 1 ou -1 : arret voulu (Gestionnaire des taches, PowerShell). Le reste est un plantage.
        bool crashed = hung || GetExitCodeProcess(handle, out uint code) && code is not (0 or 1 or uint.MaxValue);
        if (crashed && relaunch.Length > 0 && MayRestart()) Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "LiquidWindows.exe"), relaunch) { UseShellExecute = false });
        else crashed = false;
        NativeTaskbar.RestoreNow(); if (hung || !GetExitCodeProcess(handle, out uint end) || end != 0) DeskRoom.Sweep(); if (crashed) return 0;
        // Reste encore 2 s pour s'assurer qu'elle est bien la, sauf si l'appli a ete rouverte entre-temps.
        for (int i = 0; i < 8; i++) { Thread.Sleep(250); if (Mutex.TryOpenExisting(@"Local\LiquidWindows-instance" + Environment.GetEnvironmentVariable("LIQUID_INSTANCE"), out var again)) { again.Dispose(); break; } if (i == 0 || !NativeTaskbar.IsVisible) NativeTaskbar.RestoreNow(); }
        return 0;
    }
    /// Au plus deux relances en cinq minutes ; le compte se transmet d'un lancement a l'autre.
    static bool MayRestart() {
        var past = (Environment.GetEnvironmentVariable("LIQUID_RESTARTS") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries).Select(long.Parse).Where(t => DateTime.UtcNow.Ticks - t < TimeSpan.FromMinutes(5).Ticks).ToList();
        if (past.Count >= MaxRestarts) return false; past.Add(DateTime.UtcNow.Ticks); Environment.SetEnvironmentVariable("LIQUID_RESTARTS", string.Join(';', past)); return true;
    }
    public void Dispose() { beat.Dispose(); launcher?.Dispose(); guard?.Dispose(); }
}
