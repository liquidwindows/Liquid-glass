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
            "--guardian" => Guardian.Run(int.Parse(args[1]), args[2]),
            "--guardian-launch" => Guardian.Launch(args[1], args[2]),
            "--touch" => Touch(args[1]),
            "--guardian-subject" => GuardianCheck.Subject(args.ElementAtOrDefault(1)),
            "--check-guardian" => GuardianCheck.Run(),
            "--list-apps" => ListApps(),
            "--dummy" => UiCheck.Dummy(args[1]),
            "--check-ui" => UiCheck.Run(),
            "--check-system" => UiCheck.System_(),
            _ => App.Run(!args.Contains("--keep-taskbar"), args.SkipWhile(a => a != "--seconds").Skip(1).Select(int.Parse).FirstOrDefault())
        };
    }

    static int Touch(string f) { File.WriteAllText(f, ""); return 0; }
    static int ListApps() {
        using var apps = new Shell.Apps(Shell.Apps.ImportPins()); apps.Refresh();
        foreach (var e in apps.Entries) Console.WriteLine($"{(e.Pinned ? "favorite" : "ouverte "),-9} fenetres {e.Windows.Count}  icone {(apps.Icon(e, 64) is null ? "ABSENTE" : "ok")}  {e.Name}");
        return 0;
    }
}
