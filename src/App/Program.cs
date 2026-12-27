using LiquidWindows.Checks;

namespace LiquidWindows;

static class Program {
    [STAThread]
    static int Main(string[] args) {
        Native.SetProcessDpiAwarenessContext(-4);
        return args.FirstOrDefault() switch {
            "--self-test" => GlassChecks.SelfTest(),
            "--check-align" => GlassChecks.Align(),
            "--fail-capture" => GlassChecks.FailCapture(),
            "--measure" => Metrics.Run(),
            "--child" => Metrics.Child(),
            "--guardian" => Guardian.Run(int.Parse(args[1])),
            "--guardian-subject" => GuardianCheck.Subject(),
            "--check-guardian" => GuardianCheck.Run(),
            "--list-apps" => ListApps(),
            _ => 2
        };
    }

    static int ListApps() {
        using var apps = new Shell.Apps(Shell.Apps.ImportPins()); apps.Refresh();
        foreach (var e in apps.Entries) Console.WriteLine($"{(e.Pinned ? "favorite" : "ouverte "),-9} fenetres {e.Windows.Count}  icone {(apps.Icon(e, 64) is null ? "ABSENTE" : "ok")}  {e.Name}");
        return 0;
    }
}
