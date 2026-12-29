namespace LiquidWindows.Core;

/// Une notification de Windows. Reste en memoire le temps d'etre montree ; jamais ecrite sur le disque.
public readonly record struct Notice(uint Id, string App, string Name, string Title, string Body) {
    /// Une seule ligne, sans caractere de commande ni sens d'ecriture force, coupee sans casser un emoji.
    public static string Clean(string? s, int max) {
        if (string.IsNullOrEmpty(s)) return ""; var b = new System.Text.StringBuilder(); bool gap = false;
        foreach (char c in s.Length > 4000 ? s[..4000] : s) { if (char.IsWhiteSpace(c) || char.IsControl(c)) { gap = b.Length > 0; continue; } if (c is >= '\u202A' and <= '\u202E' or >= '\u2066' and <= '\u2069') continue; if (gap) { b.Append(' '); gap = false; } b.Append(c); }
        if (b.Length <= max) return b.ToString(); int n = max - 1; if (char.IsHighSurrogate(b[n - 1])) n--; return b.ToString(0, n).TrimEnd() + "…";
    }
}
public static class NoticeLine {
    /// Le message sur une ligne : « titre : texte », sans repeter le nom de l'appli.
    public static string Of(Notice n) => n.Title.Length + n.Body.Length == 0 ? L.T("Nouvelle notification") : n.Title.Length == 0 ? n.Body : n.Body.Length == 0 || n.Title.Equals(n.Name, StringComparison.OrdinalIgnoreCase) ? (n.Body.Length > 0 ? n.Body : n.Title) : L.T("{0} : {1}", n.Title, n.Body);
    public static string App(string name) => name.Length > 0 ? name : L.T("Notification");
    public static string Count(int n) => L.T(n == 1 ? "{0} notification" : "{0} notifications", n);
    public static string New(int n) => n == 1 ? L.T("Nouveau message") : L.T("{0} nouveaux messages", n);
}
/// Regle choisie pour une appli : `non` (jamais) ou `toujours` (meme en « Ne pas deranger »). Seuls l'identifiant et le nom de l'appli sont gardes.
public sealed class NoticeRule { public string Id { get; set; } = ""; public string Name { get; set; } = ""; public string Rule { get; set; } = "non"; }

/// Les notifications d'une meme appli, montrees ensemble.
public sealed class NoticeGroup(Notice first) {
    public Notice Last { get; private set; } = first; public int Count { get; private set; } = 1; public List<uint> Ids { get; } = [first.Id];
    public void Add(Notice n) { Last = n; Count++; Ids.Add(n.Id); }
}
/// File d'attente de l'ile : une appli a la fois, et le compte de ce qui n'a pas ete montre.
public sealed class Inbox {
    public const int Waiting = 4; readonly List<NoticeGroup> queue = []; readonly List<string> names = []; double left;
    public NoticeGroup? Now => queue.Count > 0 ? queue[0] : null; public int Missed { get; private set; } public IReadOnlyList<string> MissedNames => names;
    static bool Same(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);
    public void Add(Notice n, double seconds) {
        if (queue.Find(g => Same(g.Last.App, n.App)) is { } g) { g.Add(n); if (g == queue[0]) left = seconds; return; }
        if (queue.Count > Waiting) { Miss(n); return; }
        queue.Add(new(n)); if (queue.Count == 1) left = seconds;
    }
    public void Miss(Notice n) { Missed++; if (n.Name.Length > 0 && !names.Contains(n.Name, StringComparer.OrdinalIgnoreCase)) names.Add(n.Name); }
    /// Avance le temps, seulement quand le message est vraiment visible et que la souris n'est pas dessus.
    public void Step(double dt, bool shown, bool held, double seconds) { if (Now is null || !shown) return; if (held) { left = Math.Max(left, 1.2); return; } left -= dt; if (left <= 0) Next(seconds); }
    public void Next(double seconds) { if (queue.Count > 0) queue.RemoveAt(0); left = seconds; }
    public void Drop(string app, double seconds) { bool first = Now is { } g && Same(g.Last.App, app); queue.RemoveAll(g => Same(g.Last.App, app)); if (first) left = seconds; }
    /// Ce qui attendait encore quand le calme commence : compte comme non montre, sauf les applis autorisees.
    public void Hush(Func<string, bool> allowed) { foreach (var g in queue.Where(g => !allowed(g.Last.App)).ToList()) { for (int i = 0; i < g.Count; i++) Miss(g.Last); queue.Remove(g); } }
    public void Forget() { Missed = 0; names.Clear(); }
    public void Clear() { queue.Clear(); Forget(); }
}

/// Notifications deja vues : Windows ne previent pas une appli comme la notre, il faut comparer les listes.
public sealed class Seen {
    HashSet<uint>? known; HashSet<DateTimeOffset> times = []; DateTimeOffset last;
    /// Rend les nouvelles, de la plus ancienne a la plus recente. La premiere lecture ne montre rien ; apres une panne du service, les anciennes ne reviennent pas.
    public List<uint> Step(IReadOnlyCollection<(uint Id, DateTimeOffset At)> all, DateTimeOffset now) {
        if (now < last) last = now.AddSeconds(-30); // l'heure du PC a recule
        var fresh = known is null ? [] : all.Where(n => !known.Contains(n.Id) && !times.Contains(n.At) && n.At >= last.AddSeconds(-5)).OrderBy(n => n.At).ThenBy(n => n.Id).Select(n => n.Id).ToList();
        known = all.Select(n => n.Id).ToHashSet(); times.UnionWith(all.Select(n => n.At)); times.RemoveWhere(t => t < now.AddMinutes(-10)); last = now; return fresh;
    }
}

public enum Calm { None, Asked, Hours, Full }
/// « Ne pas deranger » de la barre. Ne touche jamais au reglage de Windows.
public static class DoNotDisturb {
    public static bool InHours(int from, int to, DateTime now) => from != to && (from < to ? now.Hour >= from && now.Hour < to : now.Hour >= from || now.Hour < to);
    /// Prochaine fois qu'il est `hour` heures, au moins trois heures plus tard : « jusqu'a demain » dit a 7 h ne dure pas une heure.
    public static DateTime Tomorrow(DateTime now, int hour) { var t = now.Date.AddHours(hour); if (now.Hour >= 5) t = t.AddDays(1); while (t < now.AddHours(3)) t = t.AddDays(1); return t; }
    /// Fin de la periode en cours, pour « Reprendre maintenant » pendant les horaires.
    public static DateTime EndOfHours(int to, DateTime now) { var t = now.Date.AddHours(to); return t > now ? t : t.AddDays(1); }
    public static Calm Now(Settings s, DateTime now, bool full) =>
        s.QuietOn || s.QuietUntil is { } u && now < u ? Calm.Asked : s.QuietHours && InHours(s.QuietFrom, s.QuietTo, now) && !(s.QuietSkip is { } k && now < k) ? Calm.Hours : s.QuietFull && full ? Calm.Full : Calm.None;
    public static void Start(Settings s, DateTime? until) { s.QuietOn = until is null; s.QuietUntil = until; s.QuietSkip = null; }
    public static void Stop(Settings s, DateTime now) { s.QuietOn = false; s.QuietUntil = null; s.QuietSkip = s.QuietHours && InHours(s.QuietFrom, s.QuietTo, now) ? EndOfHours(s.QuietTo, now) : null; }
    public static string Rule(Settings s, string app) => s.NoticeRules.Find(r => r.Id.Equals(app, StringComparison.OrdinalIgnoreCase))?.Rule ?? "oui";
    public static void SetRule(Settings s, string app, string name, string rule) { s.NoticeRules.RemoveAll(r => r.Id.Equals(app, StringComparison.OrdinalIgnoreCase)); if (rule != "oui") s.NoticeRules.Add(new() { Id = app, Name = name, Rule = rule }); }
}

/// Son court et doux de l'ile, fabrique a la volee : deux notes qui s'eteignent.
public static class Chime {
    public const int Rate = 44100;
    public static byte[] Wav(float volume) {
        int n = Rate * 45 / 100; volume = float.IsFinite(volume) ? Math.Clamp(volume, 0, 1) : 0; var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
        w.Write("RIFF"u8); w.Write(36 + n * 2); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(n * 2);
        for (int i = 0; i < n; i++) { double t = i / (double)Rate, v = Note(t, 659.25) + Note(t - 0.11, 987.77); w.Write((short)(Math.Clamp(v * 0.32 * volume, -1, 1) * short.MaxValue)); }
        w.Flush(); return ms.ToArray();
        static double Note(double t, double hz) => t <= 0 ? 0 : Math.Sin(2 * Math.PI * hz * t) * Math.Exp(-t * 13) * Math.Min(1, t / 0.006);
    }
}
