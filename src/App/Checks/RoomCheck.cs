using System.Diagnostics;
using LiquidWindows.Shell;

namespace LiquidWindows.Checks;

/// La place gardee en bas de l'ecran : prise, rendue a la sortie, et rendue aussi apres un arret brutal.
static class RoomCheck {
    public static int Subject(int h) {
        var screen = new Rectangle(0, 0, Native.GetSystemMetrics(0), Native.GetSystemMetrics(1)); using var edge = new EdgeTrigger(screen); using var room = new DeskRoom(edge.Handle); edge.Moved += () => room.Again(); room.Set(h, screen);
        using var t = new System.Windows.Forms.Timer { Interval = 50, Enabled = true }; bool end = false; new Thread(() => { Console.ReadLine(); end = true; }) { IsBackground = true }.Start(); t.Tick += (_, _) => { if (end) Application.Exit(); }; Application.Run(); return 0;
    }
    static bool Until(Func<bool> ok, double max = 4) { var sw = Stopwatch.StartNew(); while (!ok()) { if (sw.Elapsed.TotalSeconds > max) return false; Thread.Sleep(30); } return true; }
    public static int Run() {
        var c = new Checker(); int before = DeskRoom.Floor, high = Native.GetSystemMetrics(1), h = 90; Console.WriteLine($"ecran {high}, bas des fenetres {before}");
        Process Start() => Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"--room-subject {h}") { RedirectStandardInput = true, UseShellExecute = false })!; Process? p = null;
        try {
            p = Start(); c.Check($"place prise : {high - h} attendu", Until(() => DeskRoom.Floor == high - h)); Thread.Sleep(1200); c.Check($"stable, sans s'ajouter a celle de Windows : {DeskRoom.Floor}", DeskRoom.Floor == high - h);
            p.StandardInput.WriteLine(); c.Check("sortie normale : place rendue", Until(() => DeskRoom.Floor == before)); p.WaitForExit(3000);
            p = Start(); c.Check("reprise", Until(() => DeskRoom.Floor == high - h)); p.Kill(); p.WaitForExit(3000); Thread.Sleep(500); Console.WriteLine($"arret brutal, avant le gardien : {DeskRoom.Floor}");
            DeskRoom.Sweep(); c.Check($"arret brutal : place rendue ({DeskRoom.Floor})", Until(() => DeskRoom.Floor == before));
        } finally { if (p is { HasExited: false }) p.Kill(); if (DeskRoom.Floor != before) DeskRoom.Sweep(); Console.WriteLine($"a la fin : {DeskRoom.Floor}"); }
        return c.Done("PLACE");
    }
}
