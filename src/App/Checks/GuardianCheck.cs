using System.Diagnostics;
using LiquidWindows.Glass;
using LiquidWindows.Shell;

namespace LiquidWindows.Checks;

static class GuardianCheck {
    /// Petite appli d'essai qui masque la barre, puis obeit a une ligne : quit ou hang.
    public static int Subject(string? touch) {
        using var st = new Stage(); using var bar = new NativeTaskbar(); using var g = new Guardian(touch is null ? null : $"--touch \"{touch}\"");
        st.Message = (m, _, _) => { if (m == 0x10) { st.Quit(); return 0; } if (m == NativeTaskbar.TaskbarCreated) bar.OnExplorerRestart(); return null; };
        st.Second += () => { g.Beat(); bar.Enforce(); };
        bar.Hide();
        st.Post(() => Console.WriteLine(st.Win.Handle));
        new Thread(() => { while (Console.ReadLine() is { } c) st.Post(c switch { "hang" => () => Thread.Sleep(-1), "crash" => () => throw new InvalidOperationException("plantage d'essai"), "peek" => () => bar.ShowFor(TimeSpan.FromSeconds(2)), _ => st.Quit }); }) { IsBackground = true }.Start();
        st.Run(); return 0;
    }
    static double Until(Func<bool> ok, double max) {
        var sw = Stopwatch.StartNew(); while (!ok()) { if (sw.Elapsed.TotalSeconds > max) return double.NaN; Thread.Sleep(20); } return sw.Elapsed.TotalSeconds;
    }
    static Process[] Guards(Process app) => Process.GetProcessesByName(Guardian.ExeName).Where(p => p.StartTime >= app.StartTime).ToArray();
    /// Sorties normales a la chaine : dit qui traine, l'appli, la barre de Windows ou le gardien.
    public static int Exits(int n) {
        var c = new Checker();
        try { for (int k = 1; k <= n; k++) {
            var p = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--guardian-subject") { RedirectStandardInput = true, RedirectStandardOutput = true, UseShellExecute = false })!;
            var up = Stopwatch.StartNew(); p.StandardOutput.ReadLine(); double start = up.Elapsed.TotalSeconds; Until(() => !NativeTaskbar.IsVisible, 2); double g = Until(() => Guards(p).Length > 0, 3); Thread.Sleep(k % 3 * 300);
            var sw = Stopwatch.StartNew(); double gone = double.NaN, shown = double.NaN; p.StandardInput.WriteLine("quit");
            while (sw.Elapsed.TotalSeconds < 9 && (double.IsNaN(gone) || double.IsNaN(shown))) { if (double.IsNaN(gone) && p.HasExited) gone = sw.Elapsed.TotalSeconds; if (double.IsNaN(shown) && NativeTaskbar.IsVisible) shown = sw.Elapsed.TotalSeconds; Thread.Sleep(10); }
            Thread.Sleep(500); bool still = NativeTaskbar.IsVisible;
            c.Check($"{k} : demarrage {start:F1} s, gardien {g:F1} s, appli finie {gone:F2} s, barre {shown:F2} s, encore la {still}, code {(p.HasExited ? p.ExitCode : -9)}", gone < 2 && shown < 2 && still);
            if (!p.HasExited) p.Kill(); NativeTaskbar.RestoreNow(); Until(() => Guards(p).Length == 0, 3);
        } } finally { NativeTaskbar.RestoreNow(); }
        return c.Done("SORTIES");
    }
    public static int Run() {
        var c = new Checker(); bool before = NativeTaskbar.IsVisible; c.Check("barre de Windows visible au depart", before);
        void Case(string name, double max, Action<Process, nint> act, string? touch = null) {
            var p = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, touch is null ? "--guardian-subject" : $"--guardian-subject \"{touch}\"") { RedirectStandardInput = true, RedirectStandardOutput = true, UseShellExecute = false })!;
            try {
                nint win = nint.Parse(p.StandardOutput.ReadLine()!);
                c.Check($"{name} : masquee", !double.IsNaN(Until(() => !NativeTaskbar.IsVisible, 2)));
                Until(() => Guards(p).Length > 0, 3); Thread.Sleep(600);
                act(p, win); double t = Until(() => NativeTaskbar.IsVisible, max);
                c.Check($"{name} : retablie en {t:F1} s (max {max})", !double.IsNaN(t));
            } finally { if (!p.HasExited) p.Kill(); p.WaitForExit(); NativeTaskbar.RestoreNow(); Until(() => Guards(p).Length == 0, 3); }
        }
        try {
            Case("sortie normale", 5, (p, _) => p.StandardInput.WriteLine("quit"));
            Case("arret force", 5, (p, _) => p.Kill());
            Case("boucle bloquee", 7, (p, _) => p.StandardInput.WriteLine("hang"));
            Case("arret de l'appli et de ses enfants", 5, (p, _) => Process.Start(new ProcessStartInfo("taskkill", $"/F /T /PID {p.Id}") { CreateNoWindow = true, UseShellExecute = false })!.WaitForExit());
            Case("fermeture demandee par Windows", 5, (p, win) => Native.PostMessageW(win, 0x10, 0, 0));
            var mark = Path.Combine(Path.GetTempPath(), $"lw-relance-{Environment.ProcessId}");
            Case("plantage", 5, (p, _) => { p.StandardInput.WriteLine("crash"); /* la laisser finir de planter : la tuer avant passerait pour un arret voulu */ p.WaitForExit(4000); }, mark); c.Check("plantage : appli relancee", !double.IsNaN(Until(() => File.Exists(mark), 4))); File.Delete(mark);
            Case("arret force, avec relance permise", 5, (p, _) => p.Kill(), mark); Thread.Sleep(600); c.Check("arret voulu : pas de relance", !File.Exists(mark));
            Case("gardien tue", 5, (p, win) => {
                foreach (var g in Guards(p)) g.Kill(); Thread.Sleep(100);
                c.Check("gardien relance en moins de 2 s", !double.IsNaN(Until(() => Guards(p).Length > 0, 2)));
                NativeTaskbar.RestoreNow(); c.Check("reaffichage par Windows : remasquee", !double.IsNaN(Until(() => !NativeTaskbar.IsVisible, 1.5)));
                Native.PostMessageW(win, NativeTaskbar.TaskbarCreated, 0, 0); Thread.Sleep(200); c.Check("redemarrage de l'Explorateur : toujours masquee", !NativeTaskbar.IsVisible);
                p.StandardInput.WriteLine("peek"); c.Check("consultation : visible", !double.IsNaN(Until(() => NativeTaskbar.IsVisible, 1)));
                c.Check("puis remasquee", !double.IsNaN(Until(() => !NativeTaskbar.IsVisible, 4)));
                Thread.Sleep(300); p.Kill();
            });
        } finally { NativeTaskbar.RestoreNow(); }
        c.Check("etat de depart rendu", NativeTaskbar.IsVisible == before); return c.Done("GARDIEN");
    }
}
