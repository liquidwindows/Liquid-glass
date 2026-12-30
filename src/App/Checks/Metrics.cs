using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using LiquidWindows.Glass;

namespace LiquidWindows.Checks;

/// Le mesureur est un processus separe : son propre cout n'est pas attribue a la barre.
static unsafe class Metrics {
    [DllImport("pdh", CharSet = CharSet.Unicode)] static extern uint PdhOpenQueryW(string? s, nint u, out nint q);
    [DllImport("pdh", CharSet = CharSet.Unicode)] static extern uint PdhAddEnglishCounterW(nint q, string p, nint u, out nint c);
    [DllImport("pdh")] static extern uint PdhCollectQueryData(nint q);
    [DllImport("pdh", CharSet = CharSet.Unicode)] static extern uint PdhGetFormattedCounterArrayW(nint c, uint f, ref uint size, out uint n, byte* buf);
    [StructLayout(LayoutKind.Sequential)] struct Item { public char* Name; public uint Status; public double Value; }

    static double own; static int pid;
    static double Gpu3D(nint counter) { own = 0;
        uint size = 0; PdhGetFormattedCounterArrayW(counter, 0x200, ref size, out _, null);
        if (size == 0) return double.NaN;
        var buf = new byte[size]; double sum = 0;
        fixed (byte* p = buf) {
            if (PdhGetFormattedCounterArrayW(counter, 0x200, ref size, out var n, p) != 0) return double.NaN;
            var it = (Item*)p; for (int i = 0; i < n; i++) if (it[i].Status <= 1) { sum += it[i].Value; if (new string(it[i].Name).StartsWith($"pid_{pid}_")) own += it[i].Value; }
        }
        return sum;
    }
    sealed record Phase(bool Visible, double Cpu, double Gpu, int GpuSamples, double Fps, double LowMs, double CapFps, double Own);

    public static int Run(bool rest = false, bool pet = false) {
        var wp = Process.GetProcessesByName("wallpaper64").Length > 0;
        var power = SystemInformation.PowerStatus.PowerLineStatus;
        PdhOpenQueryW(null, 0, out var q);
        uint err = PdhAddEnglishCounterW(q, @"\GPU Engine(*engtype_3D)\Utilization Percentage", 0, out var gpu);
        if (err != 0) Console.WriteLine($"compteur GPU indisponible : 0x{err:X}");
        using var child = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, pet ? "--child-pet" : rest ? "--child-rest" : "--child") {
            RedirectStandardInput = true, RedirectStandardOutput = true, UseShellExecute = false })!;
        pid = child.Id; string Ask(string cmd) { child.StandardInput.WriteLine(cmd); return child.StandardOutput.ReadLine() ?? throw new Exception("la barre s'est arretee"); }
        var phases = new List<Phase>(); long mem = 0;
        try {
            Ask("show"); Thread.Sleep(3000); Ask("hide"); Thread.Sleep(2000);
            for (int cycle = 0; cycle < 3; cycle++) foreach (bool vis in new[] { false, true }) {
                Ask(vis ? "show" : "hide"); Thread.Sleep(1000);
                Ask("reset"); child.Refresh(); var cpu0 = child.TotalProcessorTime; var sw = Stopwatch.StartNew();
                PdhCollectQueryData(q); var g = new List<double>(); double ownSum = 0;
                for (int i = 0; i < 7; i++) { Thread.Sleep(1000); PdhCollectQueryData(q); var v = Gpu3D(gpu); if (!double.IsNaN(v)) { g.Add(v); ownSum += own; } }
                child.Refresh(); double secs = sw.Elapsed.TotalSeconds;
                double cpu = 100 * (child.TotalProcessorTime - cpu0).TotalSeconds / secs / Environment.ProcessorCount;
                mem = Math.Max(mem, child.WorkingSet64);
                var s = Ask("stats").Split(' ').Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
                phases.Add(new(vis, cpu, g.Count > 0 ? g.Average() : double.NaN, g.Count, s[1] > 0 ? (s[0] - 1) / s[1] : 0, s[2] * 1000, s[3] / secs, ownSum / Math.Max(1, g.Count)));
            }
            Ask("quit"); child.WaitForExit(3000);
        } finally { if (!child.HasExited) child.Kill(); }
        var on = phases.Where(p => p.Visible).ToList(); var off = phases.Where(p => !p.Visible).ToList();
        double fps = on.Average(p => p.Fps), dGpu = on.Zip(off, (a, b) => a.Gpu - b.Gpu).Order().ElementAt(1), cpuOff = off.Average(p => p.Cpu);
        var r = new StringBuilder("# Mesures du prototype\n\n");
        string V(bool ok) => ok ? "OK" : "ECHEC"; if (pet) r.AppendLine("Mascotte seule au milieu de l'ecran, musique en cours (\"visible\") ou absente (\"masquee\").\n"); else if (rest) r.AppendLine("Lecteur seul, au repos dans le coin (\"visible\") ou replie (\"masquee\").\n");
        r.AppendLine($"Wallpaper Engine : {(wp ? "actif" : "INACTIF")}, alimentation : {power}, processeurs : {Environment.ProcessorCount}\n");
        r.AppendLine($"- {V(rest || fps >= 59)} : {fps:F1} images/s (objectif 60)");
        r.AppendLine($"- {V(dGpu < 20)} : {dGpu:+0.0;-0.0} points de puce graphique barre visible, mediane des cycles (objectif < 20)");
        r.AppendLine($"- {V(cpuOff < 0.5)} : {cpuOff:F2} % processeur masquee (objectif < 0,5)");
        r.AppendLine($"- Memoire : {mem / 1048576} Mo\n");
        r.AppendLine("| Etat | Processeur % | GPU 3D total % | dont barre % | Images/s | 1 % lentes (ms) | Capturees/s | releves GPU |\n|---|---|---|---|---|---|---|---|");
        foreach (var p in phases) r.AppendLine($"| {(p.Visible ? "visible" : "masquee")} | {p.Cpu:F2} | {p.Gpu:F1} | {p.Own:F1} | {p.Fps:F1} | {p.LowMs:F1} | {p.CapFps:F1} | {p.GpuSamples} |");
        Directory.CreateDirectory("out"); File.WriteAllText(rest ? "out/rapport-repos.md" : "out/rapport.md", r.ToString()); Console.WriteLine(r);
        return (rest || fps >= 59) && dGpu < 20 && cpuOff < 0.5 ? 0 : 1;
    }
    public static int Child(bool rest = false, bool pet = false) {
        var file = Path.Combine(Path.GetTempPath(), $"lw-mesure-{Environment.ProcessId}.json");
        using var st = new Stage(); using var native = new Shell.NativeTaskbar(); using var sys = new SystemState.SystemMonitor(); using var media = new SystemState.MediaWatcher(); using var widgets = new SystemState.WidgetData(); using var updates = new Updater(() => false); using var apps = new Shell.Apps(Shell.Apps.ImportPins());
        var set = new Core.Settings { PlayerStay = rest, SongHistory = false, Announce = false, CoverBack = true, Vinyl = true, PetX = 0.4f, PetY = 0.45f }; using var ui = new Ui.BarUi(st, apps, set, file, native, sys, media, widgets, updates, false) { TestPointer = new(-1, -1) };
        if (rest) ui.TestPointer = new(-1, -1); var song = new SystemState.Track("Morceau", "Artiste", true, true, true, Enumerable.Range(0, SystemState.Track.CoverPx * SystemState.Track.CoverPx).SelectMany(i => i % 256 < 140 ? new byte[] { 30, 60, 220, 255 } : new byte[] { 210, 90, 30, 255 }).ToArray(), 1, 0, 3000);
        new Thread(() => {
            while (Console.ReadLine() is { } cmd) st.Post(() => {
                string res = "ok"; var b = ui.Layout.Bar;
                switch (cmd) { case "show" when pet: ui.TestTrack = song; set.PetPlaced = set.PetFree = true; break; case "hide" when pet: set.PetPlaced = false; break; case "show" when rest: ui.TestTrack = song; st.Stay = true; break; case "hide" when rest: ui.TestTrack = song with { Playing = false }; ui.FoldAfter = 0; break;
                    case "show": /* sur l'heure : pas d'apercu */ ui.TestTrack = song; ui.TestPointer = new(b.Right - 40, b.Y + b.H / 2); ui.Appear(); break; case "hide": ui.TestTrack = null; ui.TestPointer = new(-1, -1); break;
                    case "reset": st.ResetStats(); break; case "stats": res = st.Stats(); break; case "quit": st.Quit(); break; }
                Console.WriteLine(res);
            });
            st.Post(st.Quit); // mesureur disparu : on ne laisse pas de fenetre
        }) { IsBackground = true }.Start();
        st.Run(); return 0;
    }
}
