namespace LiquidWindows.Core;

/// Ordre choisi en glissant les applis.
public static class AppOrder {
    /// Les applis deja rangees d'abord, puis les nouvelles, dans leur ordre d'arrivee.
    public static IReadOnlyList<AppEntry> Arrange(IReadOnlyList<AppEntry> apps, IReadOnlyList<string>? order) {
        if (order is null || order.Count == 0) return apps; var rank = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); foreach (var id in order) rank.TryAdd(id, rank.Count);
        return apps.OrderBy(a => rank.GetValueOrDefault(a.AppId, int.MaxValue)).ToList();
    }
    /// Deplace une appli visible ; les applis fermees gardent leur place dans la liste retenue.
    public static List<string> Move(IReadOnlyList<string>? order, IReadOnlyList<string> visible, int from, int to) {
        var now = visible.ToList(); var id = now[from]; now.RemoveAt(from); now.Insert(Math.Clamp(to, 0, now.Count), id);
        var set = new HashSet<string>(visible, StringComparer.OrdinalIgnoreCase); var result = new List<string>(); int k = 0;
        foreach (var o in order ?? []) if (!set.Contains(o)) result.Add(o); else if (k < now.Count) result.Add(now[k++]);
        while (k < now.Count) result.Add(now[k++]);
        return result.Distinct(StringComparer.OrdinalIgnoreCase).Take(200).ToList();
    }
}

public static class Badge {
    /// Nombre de messages que l'appli ecrit au debut de son titre : « (3) Discord ». -1 : du nouveau, sans nombre. 0 : rien.
    public static int Count(string title) {
        var t = title.AsSpan().TrimStart(); if (t.Length > 1 && t[0] is '•' or '●') return -1;
        if (t.Length < 4 || t[0] != '(') return 0; int end = t.IndexOf(')'); if (end < 2 || end + 1 >= t.Length || t[end + 1] != ' ') return 0;
        return int.TryParse(t[1..end].TrimEnd('+'), System.Globalization.NumberStyles.None, null, out int n) && n < 1000 ? n : 0;
    }
    public static string Text(int n) => n > 99 ? "99+" : n.ToString();
}
