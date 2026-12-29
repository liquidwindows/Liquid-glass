namespace LiquidWindows.Core;

/// Une notification arrivee pendant une absence, avec son heure.
public sealed record AwayItem(Notice Note, DateTime At);
/// Celles d'une meme appli, la plus recente d'abord. `Total` compte aussi les plus anciennes, qui ne sont plus gardees.
public sealed record AwayGroup(string App, string Name, IReadOnlyList<AwayItem> Items, int Total) { public IEnumerable<uint> Ids => Items.Select(i => i.Note.Id); }
/// Photo de la liste a un instant : ne change jamais, donc lisible depuis un autre thread.
public sealed record AwayView(IReadOnlyList<AwayGroup> Groups, int Count) { public static readonly AwayView Empty = new([], 0); }

/// Notifications arrivees pendant que personne n'etait devant le PC. En memoire seulement, jamais sur le disque.
public sealed class AwayList {
    public const int PerApp = 20, Apps = 12; volatile AwayView view = AwayView.Empty; public AwayView View => view;
    static bool Same(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);
    public void Add(Notice n, DateTime at) {
        var all = view.Groups.ToList(); int i = all.FindIndex(g => Same(g.App, n.App)); var old = i < 0 ? null : all[i]; if (i >= 0) all.RemoveAt(i);
        IReadOnlyList<AwayItem> items = [new(n, at), .. (old?.Items ?? []).Take(PerApp - 1)]; all.Insert(0, new(n.App, n.Name.Length > 0 ? n.Name : old?.Name ?? "", items, (old?.Total ?? 0) + 1));
        if (all.Count > Apps) all.RemoveAt(all.Count - 1); Put(all);
    }
    public void Drop(string app) => Put(view.Groups.Where(g => !Same(g.App, app)).ToList());
    public void Clear() => view = AwayView.Empty;
    void Put(List<AwayGroup> all) => view = all.Count == 0 ? AwayView.Empty : new(all, all.Sum(g => g.Total));
}
