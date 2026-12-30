using System.Diagnostics;
using LiquidWindows.Core;

namespace LiquidWindows.Shell;

/// Applis ouvertes et favorites, et ce qu'on peut leur faire.
sealed unsafe class Apps : IDisposable {
    sealed record Info(string Name, string Launch);
    readonly Dictionary<string, Info> infos = new(StringComparer.OrdinalIgnoreCase);
    readonly List<nint> order = new(); readonly Native.WinEventProc onEvent; nint hook1, hook2; bool dirty = true, renamed; long lastRead; readonly HashSet<string> unknown = new(StringComparer.OrdinalIgnoreCase);
    public List<PinnedApp> Pinned { get; }
    public IReadOnlyList<AppEntry> Entries { get; private set; } = [];
    public event Action? Changed;

    public Apps(List<PinnedApp> pinned) {
        Pinned = pinned;
        onEvent = (_, ev, _, obj, child, _, _) => { if (obj == 0 && child == 0 && ev is 0x3 or 0x16 or 0x17 or >= 0x8000 and <= 0x8003 or 0x8017 or 0x8018) dirty = true; else if (obj == 0 && child == 0 && ev == 0x800C) renamed = true; };
    }
    /// Suivi actif seulement quand la barre est visible : masquee, l'appli ne se reveille pas.
    public void Watch(bool on) {
        if (on == (hook1 != 0)) return;
        if (on) {
            hook1 = Native.SetWinEventHook(0x3, 0x17, 0, onEvent, 0, 0, 2);          // premier plan, reduction
            hook2 = Native.SetWinEventHook(0x8000, 0x8018, 0, onEvent, 0, 0, 2);     // creation, affichage, masquage
            dirty = true;
        } else { Native.UnhookWinEvent(hook1); Native.UnhookWinEvent(hook2); hook1 = hook2 = 0; }
    }
    public void Invalidate() => dirty = true;
    IReadOnlyList<AppEntry> natural = []; IReadOnlyList<string>? wanted;
    public void SetOrder(IReadOnlyList<string>? order) { wanted = order; Entries = AppOrder.Arrange(natural, order); }
    /// Relit les fenetres si quelque chose a change.
    public void Refresh() {
        long t = Environment.TickCount64; if (!(dirty && t - lastRead >= 100) && !(renamed && t - lastRead >= 700)) return; dirty = renamed = false; lastRead = t;
        nint fg = Native.GetForegroundWindow(); var found = new List<(nint H, long Born, string Id, string Title)>();
        Native.EnumWindows((h, _) => { if (Eligible(h)) { var (id, born) = Identify(h); if (id is not null) found.Add((h, born, id, Text(h))); } return true; }, 0);
        order.RemoveAll(h => !found.Exists(f => f.H == h));
        order.AddRange(found.Where(f => !order.Contains(f.H)).OrderBy(f => f.Born).ThenBy(f => f.H).Select(f => f.H));
        var windows = order.Select(h => found.Find(f => f.H == h)).Select(f => new AppWindow(f.H, f.Id, f.Title, f.H == fg)).ToList();
        natural = AppList.Build(Pinned, windows).Select(e => e.Pinned ? e : e with { Name = InfoOf(e.AppId).Name }).ToList(); Entries = AppOrder.Arrange(natural, wanted);
        Changed?.Invoke();
    }
    static string Text(nint h) { var b = stackalloc char[256]; return new(b, 0, Native.GetWindowTextW(h, b, 256)); }
    static string Class(nint h) { var b = stackalloc char[128]; return new(b, 0, Native.GetClassNameW(h, b, 128)); }
    /// Memes fenetres qu'Alt+Tab.
    static bool Eligible(nint h) {
        if (!Native.IsWindowVisible(h)) return false;
        long ex = Native.GetWindowLongPtrW(h, -20); bool app = (ex & 0x40000) != 0;
        if (!app && ((ex & 0x80) != 0 || (ex & 0x8000000) != 0 || Native.GetWindow(h, 4) != 0)) return false;
        if (Native.DwmGetWindowAttribute(h, 14, out int cloaked, 4) == 0 && cloaked != 0) return false;
        if (Class(h) is "Progman" or "WorkerW" or "Shell_TrayWnd") return false;
        Native.GetWindowThreadProcessId(h, out var pid); return pid != Environment.ProcessId && Text(h).Length > 0;
    }
    (string? Id, long Born) Identify(nint h) {
        Native.GetWindowThreadProcessId(h, out var pid); nint p = Native.OpenProcess(0x1000, false, pid);
        string? id = ShellItems.WindowAppId(h), path = null; long born = 0;
        if (p != 0) try {
            Native.GetProcessTimes(p, out born, out _, out _, out _);
            var b = stackalloc char[1024]; uint n = 1024;
            if (id is null && Native.GetApplicationUserModelId(p, ref n, b) == 0) id = new(b);
            n = 1024; if (Native.QueryFullProcessImageNameW(p, 0, b, ref n)) path = new(b, 0, (int)n);
        } finally { Native.CloseHandle(p); }
        // Les fenetres de l'Explorateur ne disent pas qui elles sont : sans cela, il apparait a cote de sa propre favorite.
        if (id is null && path is not null && path.Equals(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), StringComparison.OrdinalIgnoreCase)) id = "Microsoft.Windows.Explorer";
        // Une fenetre dont l'identite est inconnue de Windows est rattachee a son programme.
        if (id is not null && !infos.ContainsKey(id)) {
            string shell = @"shell:AppsFolder\" + id;
            if (!unknown.Contains(id) && ShellItems.DisplayName(shell) is { } name) infos[id] = new(name, shell); else { unknown.Add(id); id = path ?? id; }
        }
        id ??= path; if (id is null) return (null, 0);
        if (Pinned.Find(x => x.Launch.Equals(path, StringComparison.OrdinalIgnoreCase)) is { } pin) id = pin.AppId;
        return (id, born);
    }
    Info InfoOf(string id) {
        if (infos.TryGetValue(id, out var i)) return i;
        string name = Path.GetFileNameWithoutExtension(id);
        try { if (File.Exists(id) && FileVersionInfo.GetVersionInfo(id).FileDescription is { Length: > 0 } d) name = d.Trim(); } catch (IOException) { }
        return infos[id] = new(name, id);
    }
    public string LaunchOf(AppEntry e) => e.Launch ?? InfoOf(e.AppId).Launch;
    public byte[]? Icon(AppEntry e, int px) => Icon(e, LaunchOf(e), px);
    /// Utilisable depuis un autre thread : `launch` est resolu avant.
    public static byte[]? Icon(AppEntry e, string launch, int px) => (launch.StartsWith(Catalog.Folder, StringComparison.OrdinalIgnoreCase) ? AppIcons.Of(launch[Catalog.Folder.Length..], px) : AppIcons.Good(launch, px)) ?? (e.Windows.Count > 0 && PathOf(e.Windows[0].Handle) is { } p ? AppIcons.Good(p, px) : null) ?? (e.Windows.Count > 0 ? AppIcons.OfWindow(e.Windows[0].Handle, px) : null);
    static string? PathOf(nint h) {
        Native.GetWindowThreadProcessId(h, out var pid); nint p = Native.OpenProcess(0x1000, false, pid); if (p == 0) return null;
        var b = stackalloc char[1024]; uint n = 1024; bool ok = Native.QueryFullProcessImageNameW(p, 0, b, ref n); Native.CloseHandle(p); return ok ? new(b, 0, (int)n) : null;
    }

    public ClickResult Click(AppEntry e) {
        var (r, h) = AppList.Decide(e, Native.IsWindow);
        switch (r) {
            case ClickResult.Launched: Launch(e); break;
            case ClickResult.Activated: Activate(h); break;
            case ClickResult.Minimized: Native.ShowWindowAsync(h, 6); break;
        }
        dirty = true; return r;
    }
    public void Launch(AppEntry e) => Open(LaunchOf(e));
    /// Programmes qui en font tourner d'autres : leur donner le fichier n'ouvrirait pas la bonne appli.
    static readonly string[] Hosts = ["java", "javaw", "python", "pythonw", "explorer", "applicationframehost", "mmc", "rundll32"];
    /// Ouvre un fichier recent avec l'appli choisie ; a defaut, avec celle prevue par Windows.
    public void OpenWith(AppEntry e, string path) {
        if (e.AppId.Contains('!')) { Recents.Open(e.AppId, path, () => Open(path)); return; }
        string? exe = e.Windows.Count > 0 ? PathOf(e.Windows[0].Handle) : null; string launch = LaunchOf(e);
        var t = new Thread(() => {
            static bool Exe(string? x) => x is not null && x.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
            if (!Exe(exe)) try { exe = Exe(launch) ? launch : ShellItems.Shortcut(launch).Target; } catch (Exception x) { Console.Error.WriteLine($"programme introuvable : 0x{x.HResult:X8}"); exe = null; }
            // Une barre oblique juste avant le guillemet fermant le ferait disparaitre.
            if (!Exe(exe) || Hosts.Contains(Path.GetFileNameWithoutExtension(exe!).ToLowerInvariant())) Open(path); else Open(exe!, null, () => Open(path), "", "\"" + path + (path.EndsWith('\\') ? "\\" : "") + "\"");
        }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start();
    }
    public static void Open(string what, Action? done = null, Action? failed = null, string verb = "", string args = "") {
        var t = new Thread(() => {
            try { Process.Start(new ProcessStartInfo(what, args) { UseShellExecute = true, Verb = verb, WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) })?.Dispose(); done?.Invoke(); }
            catch (Exception x) when (x is System.ComponentModel.Win32Exception or IOException) { Console.Error.WriteLine($"lancement impossible : {x.Message}"); if (x is not System.ComponentModel.Win32Exception { NativeErrorCode: 1223 }) failed?.Invoke(); /* 1223 : la personne a dit non */ }
        }); t.SetApartmentState(ApartmentState.STA); t.Start();
    }
    public static void Activate(nint h) { if (Native.IsIconic(h)) Native.ShowWindowAsync(h, 9); Native.SetForegroundWindow(h); }
    /// Fermeture normale : l'appli peut proposer d'enregistrer.
    public static void Close(AppEntry e) { foreach (var w in e.Windows) Native.PostMessageW(w.Handle, 0x112, 0xF060, 0); }
    public void TogglePin(AppEntry e) {
        if (Pinned.RemoveAll(p => p.AppId.Equals(e.AppId, StringComparison.OrdinalIgnoreCase)) == 0) Pinned.Add(new(e.AppId, e.Name, LaunchOf(e)));
        dirty = true;
    }
    /// Favorites classiques de la barre actuelle, en lecture seule.
    public static List<PinnedApp> ImportPins() {
        var dir = new DirectoryInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"));
        var pins = new List<PinnedApp>();
        if (dir.Exists) foreach (var f in dir.GetFiles("*.lnk").OrderBy(f => f.CreationTimeUtc)) {
            var (id, target) = ShellItems.Shortcut(f.FullName); string name = Path.GetFileNameWithoutExtension(f.Name);
            if (id is not null && ShellItems.DisplayName(@"shell:AppsFolder\" + id) is not null) pins.Add(new(id, ShellItems.DisplayName(@"shell:AppsFolder\" + id)!, @"shell:AppsFolder\" + id));
            else if (File.Exists(target)) pins.Add(new(target, name, target));
        }
        return pins.DistinctBy(p => p.AppId.ToLowerInvariant()).ToList();
    }
    public void Dispose() => Watch(false);
}
