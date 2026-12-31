using System.Diagnostics;
using LiquidWindows.Tools;

namespace LiquidWindows.Checks;

/// Essais de l'assistant : clip de l'ecran, ecoute et parole.
static class VoiceCheck {
    static int bad; static void Ok(bool good, string what) { if (!good) bad++; Console.WriteLine((good ? "ok    " : "ECHEC ") + what); }
    /// Garde douze secondes d'ecran, enregistre les huit dernieres dans `dir`, et mesure ce que ca coute.
    public static int Clip(string dir) {
        string why = ""; using var r = new Replay(20, 30, false, e => why = e); var p = Process.GetCurrentProcess(); Thread.Sleep(3000); p.Refresh(); var cpu = p.TotalProcessorTime; var w = Stopwatch.StartNew(); Thread.Sleep(10500); p.Refresh(); double load = (p.TotalProcessorTime - cpu).TotalSeconds / w.Elapsed.TotalSeconds / Environment.ProcessorCount * 100;
        Ok(why == "", $"l'ecran est garde ({r.Held:0.0} s) {why}"); Console.WriteLine($"      processeur {load:0.0} %, memoire {p.WorkingSet64 / 1048576} Mo, images perdues {r.Dropped}"); w.Restart();
        try { string f = r.Save(12, dir).GetAwaiter().GetResult(); Ok(new FileInfo(f).Length > 20000, $"clip en {w.Elapsed.TotalSeconds:0.0} s : {f} ({new FileInfo(f).Length / 1024} Ko)"); } catch (Exception e) { Ok(false, "clip : " + e); }
        Console.WriteLine(bad == 0 ? "CLIP OK" : $"{bad} ECHEC(S)"); return bad;
    }
}
