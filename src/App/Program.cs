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
            _ => 2
        };
    }
}
