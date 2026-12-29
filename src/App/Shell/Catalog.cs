using LiquidWindows.Core;

namespace LiquidWindows.Shell;

/// Applis du menu Demarrer, lues sur un thread a part : la liste demande plus d'une demi-seconde.
static class Catalog {
    public const string Folder = @"shell:AppsFolder\"; const long Fresh = 120000; static long readAt = -Fresh; static int reading;
    public static volatile IReadOnlyList<FoundApp>? All;
    /// Relit la liste si elle a plus de deux minutes ; `done` est appele depuis l'autre thread.
    public static void Refresh(Action done) {
        if (All is not null && Environment.TickCount64 - Volatile.Read(ref readAt) < Fresh || Interlocked.Exchange(ref reading, 1) == 1) return;
        var t = new Thread(() => { try { All = Read(); Volatile.Write(ref readAt, Environment.TickCount64); } catch (Exception e) { Console.Error.WriteLine($"liste des applis : {e.Message}"); All ??= []; } finally { Volatile.Write(ref reading, 0); } done(); }) { IsBackground = true, Name = "catalogue" };
        t.SetApartmentState(ApartmentState.STA); t.Start();
    }
    static List<FoundApp> Read() {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!; var list = new List<FoundApp>();
        foreach (dynamic i in shell.NameSpace("shell:AppsFolder").Items()) { string name = i.Name ?? "", id = i.Path ?? ""; if (AppSearch.Keep(name, id)) list.Add(new(name, id)); } return list;
    }
}
