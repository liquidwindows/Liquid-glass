using LiquidWindows.Core;
using LiquidWindows.Shell;
using LiquidWindows.SystemState;
using Windows.Devices.Radios;

namespace LiquidWindows.Ui;

/// Ce que la barre de Windows permettait : session, Bureau et fenetres, son, reseau, raccourcis du systeme, menu des applis.
sealed partial class BarUi {
    /// Essais : recoit l'action au lieu de la faire. Avec une souris fictive, rien n'est jamais fait pour de vrai.
    public Action<string>? TestSession; Devices? devices; Devices Dev => devices ??= new(() => st.Post(() => { if (dragRow < 0 && panel is { Id: "sound" or "net" } p && !closing) p.Update(); }));
    void Real(string name, Action a) { if (TestSession is { } t) t(name); else if (TestPointer is null) a(); }

    // --- Marche/arret ------------------------------------------------------------------------
    void Session(string name, Action a, bool leaves) { ClosePanel(); if (leaves) { SaveIfNeeded(true); games.Save(); SaveTrophies(); SaveSongs(); } Real(name, a); }
    List<Row> PowerRows() {
        List<Row> rows = [new() { Header = true, Text = L.T("Marche/arrêt") },
            new() { Text = L.T("Éteindre"), Glyph = "\uE7E8", Click = () => Session("eteindre", Tools.Power.Off, true) }, new() { Text = L.T("Redémarrer"), Glyph = "\uE777", Click = () => Session("redemarrer", Tools.Power.Restart, true) },
            new() { Text = L.T("Mettre en veille"), Glyph = "\uE708", Click = () => Session("veille", () => Tools.Power.Sleep(false, st.Win.Handle), false) }];
        if (Tools.Power.CanHibernate) rows.Add(new() { Text = L.T("Veille prolongée"), Glyph = "\uE823", Click = () => Session("prolongee", () => Tools.Power.Sleep(true, st.Win.Handle), false) });
        rows.Add(new() { Text = L.T("Verrouiller"), Glyph = "\uE72E", Click = () => Session("verrouiller", () => Native.LockWorkStation(), false) }); rows.Add(new() { Text = L.T("Se déconnecter"), Glyph = "\uE77B", Click = () => Session("deconnecter", Tools.Power.LogOff, true) });
        rows.Add(Sub(L.T("Extinction programmée"), "\uE916", off.Left(DateTime.UtcNow) is { } l ? Countdown.Text(TimeSpan.FromSeconds(l)) : null, "off", OffRows)); return rows;
    }
    Row PowerRow() => Sub(L.T("Marche/arrêt"), "\uE7E8", null, "power", PowerRows, 320);

    // --- Bureau, fenetres et raccourcis de Windows ------------------------------------------------
    Row Key(string text, string glyph, params byte[] k) => new() { Text = text, Glyph = glyph, Click = () => { ClosePanel(); Real(text, () => Desktop.Keys(st.Win.Handle, k)); } };
    Row Run(string text, string glyph, string what, string? other = null, string verb = "") => new() { Text = text, Glyph = glyph, Click = () => { ClosePanel(); Real(text, () => Apps.Open(what, null, other is null ? null : () => Apps.Open(other, verb: verb), verb)); } };
    List<Row> DesktopRows() => [new() { Header = true, Text = L.T("Bureau et fenêtres") }, Key(L.T("Afficher le Bureau"), "\uE7F4", 0x5B, 0x44), Key(L.T("Toutes les fenêtres"), "\uE7C4", 0x5B, 0x09), Key(L.T("Nouveau bureau"), "\uE710", 0x5B, 0x11, 0x44), Key(L.T("Bureau précédent"), "\uE72B", 0x5B, 0x11, 0x25), Key(L.T("Bureau suivant"), "\uE72A", 0x5B, 0x11, 0x27),
        Key(L.T("Capture d'écran"), "\uE7A8", 0x5B, 0x10, 0x53), Key(L.T("Projeter l'écran"), "\uE7B5", 0x5B, 0x50), Key(L.T("Diffuser vers un écran"), "\uEC15", 0x5B, 0x4B), Key(L.T("Emojis"), "\uE76E", 0x5B, 0xBE), Key(L.T("Clavier : changer de langue"), "\uE765", 0x5B, 0x20)];
    List<Row> WindowsRows() => [new() { Header = true, Text = "Windows" }, Run(L.T("Gestionnaire des tâches"), "\uE9D9", "taskmgr.exe"), Run(L.T("Paramètres de Windows"), "\uE713", "ms-settings:"), Run(L.T("Explorateur de fichiers"), "\uE8B7", "explorer.exe"), Key(L.T("Recherche Windows"), "\uE721", 0x5B, 0x53), Key(L.T("Exécuter"), "\uE756", 0x5B, 0x52),
        Run(L.T("Notifications de Windows"), "\uEA8F", "ms-actioncenter:"), Run("Terminal", "\uE756", "wt.exe", "powershell.exe"), Run(L.T("Terminal (administrateur)"), "\uE7EF", "wt.exe", verb: "runas"), Run(L.T("Applis installées"), "\uE71D", "ms-settings:appsfeatures"), Run(L.T("Alimentation"), "\uE83E", "ms-settings:powersleep"), Run(L.T("Date et heure"), "\uE823", "ms-settings:dateandtime"), Run(L.T("Retirer une clé USB"), "\uE88E", "ms-settings:connecteddevices"),
        Run(L.T("Gestionnaire de périphériques"), "\uE772", "devmgmt.msc"), Run(L.T("Gestion des disques"), "\uEDA2", "diskmgmt.msc"), Run(L.T("À propos du PC"), "\uE946", "ms-settings:about"), new() { Text = L.T("Afficher la barre Windows"), Detail = "15 s", Glyph = "\uE7C4", Click = Peek }];
    /// Clic droit sur l'heure, le son ou un endroit vide : l'essentiel sous la main.
    List<Row> QuickRows() => [AlwaysRow(), Run(L.T("Gestionnaire des tâches"), "\uE9D9", "taskmgr.exe"), Key(L.T("Afficher le Bureau"), "\uE7F4", 0x5B, 0x44), Key(L.T("Toutes les fenêtres"), "\uE7C4", 0x5B, 0x09), Run(L.T("Paramètres de Windows"), "\uE713", "ms-settings:"), Go(L.T("Réglages de la barre"), "\uE771", null, "settings", SettingsRows), PowerRow()];

    // --- Son et reseau ----------------------------------------------------------------------------
    List<Row> SoundRows() {
        if (TestPointer is null) Dev.Refresh(); List<Row> rows = [new() { Header = true, Text = L.T("Son") }]; var all = devices?.Speakers ?? [];
        rows.AddRange(all.Select(d => new Row { Text = d.Name, Glyph = "\uE7F5", Selected = d.Used, Detail = d.Used ? L.T("Choisi") : null, Click = () => { if (!d.Used) Real(d.Name, () => Dev.Use(d)); panel?.Update(); } })); if (all.Count == 0) rows.Add(new() { Text = L.T("Recherche des sorties…"), Glyph = "\uE7F5" });
        rows.Add(new() { Text = L.T("Volume par appli"), Glyph = "\uE9E9", Click = OpenMixer }); rows.Add(Run(L.T("Paramètres du son"), "\uE713", "ms-settings:sound")); return rows;
    }
    List<Row> NetRows() {
        if (TestPointer is null) Dev.Refresh(); var s = sys.Now; Row? Radio(RadioKind k, string name, string glyph) => devices?[k] is { } on ? new() { Text = name, Glyph = glyph, Selected = on, Detail = on ? L.T("Oui") : L.T("Non"), Click = () => { Real(name, () => Dev.Switch(k, !on)); panel?.Update(); } } : null;
        List<Row> rows = [new() { Header = true, Text = L.T("Réseau et Bluetooth"), Detail = s.Network }]; if (Radio(RadioKind.WiFi, "Wi-Fi", "\uE701") is { } w) rows.Add(w); rows.Add(Run(L.T("Choisir un réseau"), "\uE968", "ms-availablenetworks:"));
        if (Radio(RadioKind.Bluetooth, "Bluetooth", "\uE702") is { } b) rows.Add(b); rows.Add(Run(L.T("Appareils Bluetooth"), "\uE772", "ms-settings:bluetooth")); rows.Add(Run(L.T("Mode avion"), "\uE709", "ms-settings:network-airplanemode")); rows.Add(Run(L.T("Partage de connexion"), "\uE88A", "ms-settings:network-mobilehotspot")); rows.Add(Run("VPN", "\uE705", "ms-settings:network-vpn")); return rows;
    }

    // --- Menu d'une appli ---------------------------------------------------------------------------
    string recentsOf = ""; IReadOnlyList<(string Name, string Path)> recents = [];
    void OpenAppMenu(string id, float anchor) {
        if (recentsOf != id) recents = []; recentsOf = id; Open(new("m" + id, anchor, 280, () => AppMenu(id)));
        if (TestPointer is null) Recents.Read(id, l => st.Post(() => { if (recentsOf != id) return; recents = l; if (panel?.Id == "m" + id && !closing) panel.Update(); }));
    }
    /// Une appli du Store ne se lance pas en administrateur, sauf le Terminal.
    static bool IsTerminal(string id) => id.StartsWith("Microsoft.WindowsTerminal_", StringComparison.OrdinalIgnoreCase);
    static bool CanElevate(string id) => (!id.Contains('!') || IsTerminal(id)) && !id.Equals("Microsoft.Windows.Explorer", StringComparison.OrdinalIgnoreCase);
    IEnumerable<Row> SystemAppRows(AppEntry e) {
        if (CanElevate(e.AppId)) yield return new() { Text = L.T("Ouvrir en administrateur"), Glyph = "\uE7EF", Click = Then(() => LaunchAdmin(e)) };
        if (e.Windows.Any(w => !Native.IsIconic(w.Handle))) yield return new() { Text = L.T("Réduire"), Glyph = "\uE921", Click = Then(() => { foreach (var w in e.Windows) if (!Native.IsIconic(w.Handle)) Native.ShowWindowAsync(w.Handle, 6); }) };
        if (recentsOf != e.AppId || recents.Count == 0) yield break;
        yield return new() { Header = true, Text = L.T("Récents") }; foreach (var (name, path) in recents) yield return new() { Text = name, Glyph = "\uE8A5", Click = Then(() => Real(path, () => apps.OpenWith(e, path))) };
    }
    void LaunchNew(AppEntry e) => Real("nouvelle " + e.Name, () => apps.Launch(e)); void LaunchAdmin(AppEntry e) => Real("admin " + e.Name, () => Apps.Open(IsTerminal(e.AppId) ? "wt.exe" : apps.LaunchOf(e), verb: "runas"));
    static bool Held(int k) => Native.GetAsyncKeyState(k) < 0;
    /// Maj + clic : nouvelle fenetre ; Ctrl + Maj + clic : en administrateur, comme sur la barre de Windows.
    bool ModifiedClick(AppEntry e) { if (TestPointer is not null || !Held(0x10)) return false; if (Held(0x11) && CanElevate(e.AppId)) LaunchAdmin(e); else LaunchNew(e); return true; }
    void Middle(PointF p) { if (panel is not null && Rect(panelShape).Contains(p) || Hit(p) is not { Kind: HitKind.App } h) return; ClosePanel(); LaunchNew(apps.Entries[h.Index]); }
}
