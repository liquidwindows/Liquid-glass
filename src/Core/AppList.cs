namespace LiquidWindows.Core;

public sealed record PinnedApp(string AppId, string Name, string Launch);
public sealed record AppWindow(nint Handle, string AppId, string Title, bool Active);
public sealed record AppEntry(string AppId, string Name, bool Pinned, string? Launch, IReadOnlyList<AppWindow> Windows);
public enum ClickResult { Launched, Activated, Minimized, ShowList, Gone }

public static class AppList {
    /// Favorites dans leur ordre, puis les autres applis dans l'ordre des fenetres recues.
    public static IReadOnlyList<AppEntry> Build(IReadOnlyList<PinnedApp> pinned, IReadOnlyList<AppWindow> windows) {
        var groups = windows.GroupBy(w => w.AppId, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.ToArray(), StringComparer.OrdinalIgnoreCase);
        var list = new List<AppEntry>();
        foreach (var p in pinned) list.Add(new(p.AppId, p.Name, true, p.Launch, groups.Remove(p.AppId, out var w) ? w : []));
        foreach (var w in windows) if (groups.Remove(w.AppId, out var g)) list.Add(new(w.AppId, w.Title, false, null, g));
        return list;
    }
    /// `exists` dit si une fenetre est encore la au moment du clic.
    public static (ClickResult Result, nint Window) Decide(AppEntry app, Func<nint, bool> exists) {
        var alive = app.Windows.Where(w => exists(w.Handle)).ToArray();
        if (alive.Length == 0) return (app.Launch is null ? ClickResult.Gone : ClickResult.Launched, 0);
        if (alive.Length > 1) return (ClickResult.ShowList, 0);
        return (alive[0].Active ? ClickResult.Minimized : ClickResult.Activated, alive[0].Handle);
    }
}
