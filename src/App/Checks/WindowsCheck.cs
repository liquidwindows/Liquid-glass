using LiquidWindows.Shell;
using LiquidWindows.SystemState;
using Windows.Devices.Radios;

namespace LiquidWindows.Checks;

/// Quelques vraies actions, sans rien changer : Bureau montre puis remis, vue des fenetres ouverte puis fermee, listes seulement lues et comptees.
static class WindowsCheck {
    static unsafe string Class(nint h) { var b = stackalloc char[128]; return new(b, 0, Native.GetClassNameW(h, b, 128)); }
    static bool Wait(Func<bool> f, int ms) { long end = Environment.TickCount64 + ms; while (Environment.TickCount64 < end) { if (f()) return true; Thread.Sleep(50); } return f(); }
    static bool Desk() => Class(Native.GetForegroundWindow()) is "WorkerW" or "Progman"; static bool Views() => Class(Native.GetForegroundWindow()) is "XamlExplorerHostIslandWindow" or "MultitaskingViewFrame";
    public static int Run() {
        var c = new Checker(); nint front = Native.GetForegroundWindow(); Console.WriteLine($"devant : {Class(front)}, administrateur {Native.Elevated(front)}");
        if (Desk() || Views()) Console.WriteLine("Bureau deja affiche : partie passee");
        else {
            Desktop.Keys(0, 0x5B, 0x44); bool shown = Wait(Desk, 3000); c.Check($"Bureau affiche ({Class(Native.GetForegroundWindow())})", shown); Thread.Sleep(700);
            if (shown) { Desktop.Keys(0, 0x5B, 0x44); c.Check("fenetres remises", Wait(() => !Desk() && !Native.IsIconic(front), 3000)); } Thread.Sleep(700);
            Desktop.Keys(0, 0x5B, 0x09); bool open = Wait(Views, 3000); c.Check($"vue des fenetres ouverte ({Class(Native.GetForegroundWindow())})", open); Thread.Sleep(700);
            if (open) { Desktop.Keys(0, 0x1B); c.Check("vue des fenetres fermee", Wait(() => !Views(), 3000)); } Thread.Sleep(500); c.Check("meme fenetre devant qu'au depart", Wait(() => Native.GetForegroundWindow() == front, 2000));
        }
        using var done = new ManualResetEventSlim(); var d = new Devices(done.Set); long t = Environment.TickCount64; d.Refresh(true); c.Check("sorties et radios lues", done.Wait(15000)); Console.WriteLine($"  {Environment.TickCount64 - t} ms : {d.Speakers.Count} sortie(s), Wi-Fi {d[RadioKind.WiFi]?.ToString() ?? "absent"}, Bluetooth {d[RadioKind.Bluetooth]?.ToString() ?? "absent"}");
        c.Check("une seule sortie choisie", d.Speakers.Count == 0 || d.Speakers.Count(s => s.Used) == 1); c.Check("chaque sortie a l'identifiant attendu", d.Speakers.All(s => s.Id.Contains("MMDEVAPI#", StringComparison.OrdinalIgnoreCase)));
        foreach (var id in new[] { "Microsoft.Windows.Explorer", "Microsoft.WindowsNotepad_8wekyb3d8bbwe!App" }) { using var got = new ManualResetEventSlim(); int n = -1, named = 0; Recents.Read(id, l => { n = l.Count; named = l.Count(x => x.Name.Length > 0 && x.Path.Length > 0); got.Set(); }); c.Check($"fichiers recents comptes : {id.Split('_')[0]}", got.Wait(5000)); Console.WriteLine($"  {n} trouve(s), {named} complet(s)"); }
        return c.Done("WINDOWS");
    }
}
