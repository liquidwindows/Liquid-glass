using System.Globalization;

namespace LiquidWindows.Core;

public readonly record struct Lesson(string Title, string Place, DateTime Start, DateTime End);
/// Emploi du temps au format iCal. Lit les cours simples et ceux repetes chaque jour ou chaque semaine.
public sealed class Lessons {
    sealed class Event { public string Title = "", Place = "", Rule = "", Id = ""; public DateTime Start, End, Of; public bool AllDay, Off; public string? Zone; public bool Utc; public HashSet<DateTime> Except = new(); }
    readonly List<Event> all = new(); public int Count => all.Count;
    /// N'accepte qu'un lien web ; webcal devient https.
    public static string? Link(string s) { s = s.Trim(); if (s.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase)) s = "https://" + s[9..]; return Uri.TryCreate(s, UriKind.Absolute, out var u) && u.Scheme == "https" && u.Host.Contains('.') ? s : null; }
    static string Clean(string s) => s.Replace("\\n", " ").Replace("\\N", " ").Replace("\\,", ",").Replace("\\;", ";").Replace("\\\\", "\\").Trim();
    static bool Date(string v, out DateTime d, out bool utc, out bool day) { utc = v.EndsWith('Z'); day = v.Length == 8; return DateTime.TryParseExact(v.TrimEnd('Z'), day ? "yyyyMMdd" : "yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out d); }
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, TimeZoneInfo?> zones = new();
    static TimeZoneInfo? Zone(string id) => zones.GetOrAdd(id, k => { try { return TimeZoneInfo.FindSystemTimeZoneById(k); } catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException or System.Security.SecurityException or ArgumentException) { return null; } });
    static DateTime Local(DateTime d, bool utc, string? zone) {
        if (utc) return DateTime.SpecifyKind(d, DateTimeKind.Utc).ToLocalTime(); if (zone is null || Zone(zone) is not { } z) return d;
        try { return z.IsInvalidTime(d) ? d : DateTime.SpecifyKind(TimeZoneInfo.ConvertTime(DateTime.SpecifyKind(d, DateTimeKind.Unspecified), z, TimeZoneInfo.Local), DateTimeKind.Unspecified); } catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException or ArgumentException) { return d; }
    }
    public static Lessons Parse(string ics) {
        var r = new Lessons(); Event? e = null; int inner = 0;
        foreach (var line in ics.Replace("\r\n", "\n").Replace("\n ", "").Replace("\n\t", "").Split('\n')) {
            if (line == "BEGIN:VEVENT") { e = new(); inner = 0; continue; } if (e is null) continue; if (line.StartsWith("BEGIN:")) { inner++; continue; }
            if (line == "END:VEVENT") { if (e.Start.Year is >= 1970 and < 9000 && !e.AllDay) { if (e.End <= e.Start || e.End - e.Start > TimeSpan.FromDays(31)) e.End = e.Start.AddHours(1); r.all.Add(e); } e = null; continue; } if (line.StartsWith("END:")) { inner--; continue; } if (inner > 0) continue;
            int c = line.IndexOf(':'); if (c < 0) continue; var head = line[..c].Split(';'); string v = line[(c + 1)..]; string? zone = head.FirstOrDefault(h => h.StartsWith("TZID="))?[5..].Trim('"');
            switch (head[0]) {
                case "SUMMARY": e.Title = Clean(v); break; case "LOCATION": e.Place = Clean(v); break; case "RRULE": e.Rule = v; break; case "UID": e.Id = v; break; case "STATUS": e.Off = v == "CANCELLED"; break;
                case "DTSTART": if (Date(v, out e.Start, out e.Utc, out e.AllDay)) e.Zone = zone; break; case "DTEND": if (Date(v, out var d, out _, out _)) e.End = d; break;
                case "RECURRENCE-ID": if (Date(v, out var o, out bool u, out _)) e.Of = Local(o, u, zone); break; case "EXDATE": foreach (var x in v.Split(',')) if (Date(x, out var ex, out _, out _)) e.Except.Add(ex); break;
            }
        }
        return r;
    }
    static IEnumerable<DateTime> Starts(Event e, DateTime from, DateTime until) {
        if (e.Rule.Length == 0) { yield return e.Start; yield break; }
        var p = e.Rule.Split(';').Select(x => x.Split('=')).Where(x => x.Length == 2).GroupBy(x => x[0]).ToDictionary(x => x.Key, x => x.First()[1]); string f = p.GetValueOrDefault("FREQ", ""); if (f is not ("DAILY" or "WEEKLY")) { yield return e.Start; yield break; }
        int step = Math.Max(1, int.TryParse(p.GetValueOrDefault("INTERVAL"), out int i) ? i : 1), count = int.TryParse(p.GetValueOrDefault("COUNT"), out int n) ? n : int.MaxValue; var end = p.TryGetValue("UNTIL", out var u) && Date(u, out var ud, out _, out bool day) ? day && ud < DateTime.MaxValue.Date ? ud.AddDays(1) : ud : DateTime.MaxValue;
        string[] names = ["SU", "MO", "TU", "WE", "TH", "FR", "SA"]; var days = (p.GetValueOrDefault("BYDAY") ?? "").Split(',').Select(x => Array.IndexOf(names, x)).Where(x => x >= 0).ToHashSet(); if (days.Count == 0) days.Add((int)e.Start.DayOfWeek);
        var monday = e.Start.Date.AddDays(-(((int)e.Start.DayOfWeek + 6) % 7));
        // Une serie ancienne sans compte part de maintenant : inutile de derouler des annees.
        var first = count == int.MaxValue && (from - e.Start).TotalDays is > 3 and var past ? e.Start.AddDays(Math.Max(0, (int)past - (e.End - e.Start).Days - 2)) : e.Start;
        for (var d = first; d <= until.AddDays(1) && d <= end && count > 0; d = d.AddDays(1)) {
            bool ok = f == "DAILY" ? (d.Date - e.Start.Date).Days % step == 0 : (d.Date - monday).Days / 7 % step == 0 && days.Contains((int)d.DayOfWeek); if (!ok) continue; count--; if (!e.Except.Contains(d)) yield return d;
        }
    }
    /// Cours en cours ou a venir, dans l'ordre, sur `days` jours.
    public List<Lesson> Next(DateTime now, int max = 5, int days = 14) {
        var limit = now.AddDays(days); var moved = all.Where(e => e.Of != default).Select(e => (e.Id, e.Of)).ToHashSet();
        return all.Where(e => !e.Off).SelectMany(e => Starts(e, now, limit).Select(s => (E: e, S: Local(s, e.Utc, e.Zone), Long: e.End - e.Start))).Where(x => x.E.Of != default || !moved.Contains((x.E.Id, x.S))).Where(x => x.S + x.Long > now && x.S < limit).OrderBy(x => x.S).Take(max).Select(x => new Lesson(x.E.Title, x.E.Place, x.S, x.S + x.Long)).ToList();
    }
}
