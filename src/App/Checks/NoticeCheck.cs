using System.Diagnostics;
using LiquidWindows.Core;
using LiquidWindows.Shell;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace LiquidWindows.Checks;

/// Vraie lecture, avec deux fausses notifications. Des autres, seul le nombre est affiche. Ne change aucun reglage de Windows.
static class NoticeCheck {
    const string Mark = "Essai Liquid Windows", Sender = @"{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\WindowsPowerShell\v1.0\powershell.exe";
    /// Lecture seule : aucune notification envoyee. Montre comment la lecture reagit quand le service de Windows s'arrete.
    public static int Watch() {
        using var r = new NoticeReader(l => Console.WriteLine($"  {l.Count} nouvelle(s), non regardee(s)")) { On = true }; var w = Stopwatch.StartNew(); var was = ReaderState.Off;
        while (w.ElapsedMilliseconds < 25000) { if (r.State != was) Console.WriteLine($"  {w.ElapsedMilliseconds} ms : {was = r.State}"); Thread.Sleep(50); } Console.WriteLine($"etat final {r.State}, {r.Reads} lectures"); return 0;
    }
    public static int Run() {
        var c = new Checker(); var got = new List<(Notice N, long At)>(); int others = 0; var w = Stopwatch.StartNew(); bool Wait(Func<bool> f, int ms) { long end = w.ElapsedMilliseconds + ms; while (w.ElapsedMilliseconds < end) { if (f()) return true; Thread.Sleep(50); } return f(); }
        using var r = new NoticeReader(l => { lock (got) foreach (var n in l) if (n.Title == Mark) got.Add((n, w.ElapsedMilliseconds)); else others++; }) { On = true };
        c.Check("Windows laisse lire", Wait(() => r.State == ReaderState.Ok, 15000)); Thread.Sleep(1500); c.Check("rien d'ancien n'est montre", got.Count == 0);
        try {
            var send = ToastNotificationManager.CreateToastNotifier(Sender);
            for (int i = 1; i <= 2; i++) { var x = new XmlDocument(); x.LoadXml($"<toast><visual><binding template='ToastGeneric'><text>{Mark}</text><text>Message {i}</text></binding></visual><audio silent='true'/></toast>"); long t = w.ElapsedMilliseconds; int k = i; send.Show(new ToastNotification(x) { Tag = "lw" + i, Group = "lwessai" }); bool ok = Wait(() => { lock (got) return got.Any(g => g.N.Body == "Message " + k); }, 6000); lock (got) c.Check($"message {i} lu en {(ok ? got.First(g => g.N.Body == "Message " + k).At - t : -1)} ms, appli « {(ok ? got.Last().N.Name : "")} »", ok); }
            using var me = Process.GetCurrentProcess(); var cpu = me.TotalProcessorTime; long t0 = w.ElapsedMilliseconds; int reads = r.Reads; Thread.Sleep(20000); me.Refresh(); double part = (me.TotalProcessorTime - cpu).TotalMilliseconds / (w.ElapsedMilliseconds - t0) * 100; c.Check($"processeur : {part:F2} % d'un coeur, {r.Reads - reads} relectures en 20 s", part < 1);
            lock (got) c.Check("chaque message une seule fois", got.Count == 2); c.Check("le service de Windows repond toujours", r.State == ReaderState.Ok); Console.WriteLine($"({others} autres notifications arrivees, non regardees)");
        } finally { try { ToastNotificationManager.History.RemoveGroup("lwessai", Sender); } catch (Exception e) { Console.WriteLine($"retrait : 0x{e.HResult:X8}"); } }
        r.On = false; c.Check("arret", r.State == ReaderState.Off); return c.Done("Lecture des notifications");
    }
}
