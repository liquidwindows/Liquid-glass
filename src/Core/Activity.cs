namespace LiquidWindows.Core;

/// Ce que l'ile peut montrer, du plus important au moins important.
public enum ActivityKind { None, Shutdown, Timer, Download, Charge, Awake }
/// `Part` : avancement de 0 a 1, ou -1 s'il est inconnu. `Left` : secondes restantes.
public readonly record struct Activity(ActivityKind Kind, float Part = -1, double Left = 0, string Name = "");
public static class Island {
    public static Activity Pick(IEnumerable<Activity> all) => all.Where(a => a.Kind != ActivityKind.None).OrderBy(a => a.Kind).FirstOrDefault();
}

/// Extinction programmee : a une heure, ou quand les telechargements sont finis. Toujours une minute pour annuler.
public sealed class ShutdownPlan {
    public const double Warning = 60, Calm = 30; bool seen; DateTime? quiet;
    public DateTime? At { get; private set; } public bool AfterDownload { get; private set; }
    public bool Armed => At is not null || AfterDownload;
    public void In(TimeSpan t, DateTime now) { Cancel(); At = now + (t < TimeSpan.FromSeconds(Warning) ? TimeSpan.FromSeconds(Warning) : t); }
    public void WhenDownloaded() { Cancel(); AfterDownload = true; }
    public void Cancel() { At = null; AfterDownload = seen = false; quiet = null; }
    public double? Left(DateTime now) => At is { } t ? Math.Max(0, (t - now).TotalSeconds) : null;
    public bool Warns(DateTime now) => Left(now) is <= Warning;
    /// Vrai une seule fois, quand il faut eteindre. Un PC qui sort de veille bien apres l'heure ne s'eteint pas.
    public bool Step(DateTime now, bool downloading) {
        if (AfterDownload) {
            if (downloading) { seen = true; quiet = null; }
            else if (seen) { quiet ??= now; if ((now - quiet.Value).TotalSeconds >= Calm) { Cancel(); At = now.AddSeconds(Warning); } }
        }
        if (At is not { } t || now < t) return false;
        Cancel(); return (now - t).TotalMinutes < 2;
    }
}

/// Empeche la mise en veille, pour un temps ou sans fin ; se coupe seul quand la batterie est basse.
public sealed class AwakePlan {
    public const int LowBattery = 15; public bool On { get; private set; } public DateTime? Until { get; private set; }
    public void Start(TimeSpan? t, DateTime now) { On = true; Until = t is { } d ? now + d : null; }
    public void Stop() { On = false; Until = null; }
    public bool Step(DateTime now, int battery, bool plugged) { if (On && (Until is { } u && now >= u || !plugged && battery < LowBattery)) Stop(); return On; }
}

/// Telechargements en cours, devines par les fichiers provisoires des navigateurs. Seuls le nom et la taille sont lus.
public sealed class Downloads {
    static readonly string[] Partial = [".crdownload", ".part", ".partial", ".opdownload", ".download"]; public const double Stalled = 20;
    readonly Dictionary<string, (long Size, double Grew)> seen = new(StringComparer.OrdinalIgnoreCase);
    public static bool IsPartial(string name) => Partial.Any(p => name.EndsWith(p, StringComparison.OrdinalIgnoreCase));
    /// Nom a montrer, vide quand le navigateur ne donne qu'un nom provisoire.
    public static string Title(string name) {
        foreach (var p in Partial) if (name.EndsWith(p, StringComparison.OrdinalIgnoreCase)) { name = name[..^p.Length]; break; }
        return System.Text.RegularExpressions.Regex.IsMatch(name, @"^(Unconfirmed|Non confirm.|Nicht best.tigt)\s+\d+$|^[0-9a-f-]{30,}$", System.Text.RegularExpressions.RegexOptions.IgnoreCase) ? "" : name;
    }
    public int Active { get; private set; } public string Name { get; private set; } = ""; public long Bytes { get; private set; }
    /// Vrai quand un telechargement qui avancait vient de disparaitre de la liste : il est fini ou annule.
    public bool Step(IEnumerable<(string Name, long Size)> files, double now) {
        var list = files.Where(f => IsPartial(f.Name)).ToList(); bool gone = false;
        foreach (var k in seen.Keys.Where(k => !list.Any(f => f.Name.Equals(k, StringComparison.OrdinalIgnoreCase))).ToList()) { gone |= now - seen[k].Grew < Stalled; seen.Remove(k); }
        foreach (var (n, s) in list) if (!seen.TryGetValue(n, out var o)) seen[n] = (s, now); else if (s != o.Size) seen[n] = (s, now);
        var live = seen.Where(k => now - k.Value.Grew < Stalled).OrderByDescending(k => k.Value.Size).ToList();
        Active = live.Count; Name = live.Count > 0 ? Title(live[0].Key) : ""; Bytes = live.Sum(k => k.Value.Size); return gone;
    }
    public static string Weight(long b, bool english) { string u = english ? "B" : "o"; double m = b / 1048576.0; return m >= 1024 ? FormattableString.Invariant($"{m / 1024:F1} G{u}").Replace(".", english ? "." : ",") : $"{m:F0} M{u}"; }
}

/// Fichiers poses sur la barre : seulement leurs chemins, le plus recent d'abord.
public sealed class Shelf {
    public const int Max = 30; readonly List<string> items = new(); public IReadOnlyList<string> Items => items;
    public int Add(IEnumerable<string> paths) { int n = 0; foreach (var p in paths.Where(p => !string.IsNullOrWhiteSpace(p)).Reverse()) { if (items.RemoveAll(i => i.Equals(p, StringComparison.OrdinalIgnoreCase)) == 0) n++; items.Insert(0, p); } if (items.Count > Max) items.RemoveRange(Max, items.Count - Max); return n; }
    public void Remove(string p) => items.RemoveAll(i => i.Equals(p, StringComparison.OrdinalIgnoreCase));
    public void Clear() => items.Clear();
    /// Oublie les fichiers deplaces ou supprimes.
    public bool Prune(Func<string, bool> exists) => items.RemoveAll(i => !exists(i)) > 0;
}

/// Liquide qui monte dans la barre au branchement : hauteur et opacite selon le temps.
public static class ChargeFill {
    public const double Rise = 1.6, Hold = 2.4, Fade = 0.7;
    public static (float Level, float Alpha) At(double t, int battery) {
        if (t < 0 || t >= Rise + Hold + Fade) return default; float goal = Math.Clamp(battery / 100f, 0.06f, 1), k = (float)Math.Min(1, t / Rise);
        return (goal * (1 - MathF.Pow(1 - k, 3)), (float)Math.Clamp((Rise + Hold + Fade - t) / Fade, 0, 1));
    }
}
