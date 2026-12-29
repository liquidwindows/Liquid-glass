using LiquidWindows.Core;
using LiquidWindows.Glass;
using LiquidWindows.Shell;
using Color4 = LiquidWindows.Ui.Ink;

namespace LiquidWindows.Ui;

/// Nouveautes de la 1.5 dans la barre : recherche d'applis, alerte de batterie, reflet de la souris et ecran de veille.
sealed partial class BarUi {
    // --- Recherche d'applis -------------------------------------------------------
    const int Results = 6; int pick; float growSearch;
    internal void OpenSearch() { typed = ""; pick = 0; pickMouse = Pointer; Catalog.Refresh(() => st.Post(() => { if (panel is { Id: "search" }) panel.Update(); })); Ask(new("search", layout.Search is null ? layout.Start.X + layout.Cell / 2 : Center(new(HitKind.Search)), 340, SearchRows)); }
    AppEntry? EntryOf(FoundApp a) => apps.Entries.FirstOrDefault(e => e.AppId.Equals(a.Id, StringComparison.OrdinalIgnoreCase) || e.Pinned && AppSearch.Plain(e.Name) == AppSearch.Plain(a.Name));
    List<FoundApp> Found() {
        var bar = apps.Entries.Where(e => e.Pinned || e.Windows.Count > 0).Select(e => new FoundApp(e.Name, e.AppId)); if (typed.Trim().Length == 0) return bar.Take(Results).ToList();
        return AppSearch.Find(bar.Concat(Catalog.All ?? []), typed, Results, a => apps.Entries.Any(e => e.AppId.Equals(a.Id, StringComparison.OrdinalIgnoreCase)));
    }
    List<Row> SearchRows() {
        var found = Found(); pick = Math.Clamp(pick, 0, Math.Max(0, found.Count - 1)); List<Row> rows = [new() { Header = true, Text = L.T("Rechercher une appli") }, new() { Glyph = "\uE721", Text = L.T("Tape quelques lettres"), Input = () => typed }];
        for (int i = 0; i < found.Count; i++) {
            var a = found[i]; var e = EntryOf(a); string icon = e?.AppId ?? Catalog.Folder + a.Id; if (e is null) LoadIcon(icon);
            rows.Add(new() { Text = a.Name, IconId = icon, Hot = i == pick, Detail = e is { Windows.Count: > 0 } ? L.T("Ouverte") : null, Click = () => Start(a) });
        }
        if (found.Count == 0) rows.Add(new() { Glyph = "\uE946", Text = L.T(Catalog.All is null ? "Chargement…" : "Aucune appli trouvée") });
        while (rows.Count < Results + 2) rows.Add(new()); return rows; // hauteur fixe : la zone de texte ne bouge pas pendant qu'on tape
    }
    /// Pour les essais : l'appli choisie, au lieu de l'ouvrir.
    public Action<FoundApp>? TestStart;
    void Start(FoundApp a) {
        ClosePanel(); if (TestStart is { } t) { t(a); return; }
        if (EntryOf(a) is not { } e) Apps.Open(Catalog.Folder + a.Id); else if (e.Windows.Count > 0) Apps.Activate((e.Windows.FirstOrDefault(w => !w.Active) ?? e.Windows[0]).Handle); else apps.Launch(e);
    }
    void StartPick() { var f = Found(); if (f.Count > 0) Start(f[Math.Clamp(pick, 0, f.Count - 1)]); }
    /// La souris ne choisit une ligne que si elle bouge vraiment : une seule ligne est marquee, celle qu'Entree ouvrira.
    PointF pickMouse; void StepPick(PointF p) { if (panel is not { Id: "search" } || closing || MathF.Abs(p.X - pickMouse.X) + MathF.Abs(p.Y - pickMouse.Y) < 2) return; pickMouse = p; int i = hoverRow - 2; if (i >= 0 && i != pick && hoverRow < panel.Rows.Count && panel.Rows[hoverRow].Click is not null) { pick = i; panel.Update(); } }
    /// Fleches haut et bas dans les resultats.
    bool SearchKey(int k) { if (panel is not { Id: "search" } || closing || k is not (38 or 40)) return false; int n = Found().Count; if (n > 0) pick = (pick + (k == 40 ? 1 : n - 1)) % n; panel.Update(); return true; }

    // --- Alerte de batterie faible ----------------------------------------------------
    readonly BatteryGuard battery = new(); double batteryUntil, batteryNext; bool batteryDue; int batteryLevel = 100; bool hasBattery;
    /// Pour les essais : niveau et secteur.
    public (int Level, bool Charging)? TestBattery; public bool BatteryLow => battery.Low; bool BatteryRinging => Stage.Now < batteryUntil;
    static readonly Rgb Red = new(1, 0.13f, 0.12f), DeepRed = new(0.85f, 0.02f, 0.1f);
    void StepBattery() {
        if (Stage.Now < batteryNext && TestBattery is null) return; batteryNext = Stage.Now + 5; bool charging; if (TestBattery is { } t) { (batteryLevel, charging) = t; hasBattery = true; } else if (TestPointer is not null) return;
        else { var w = SystemInformation.PowerStatus; hasBattery = w.BatteryChargeStatus != BatteryChargeStatus.Unknown && !w.BatteryChargeStatus.HasFlag(BatteryChargeStatus.NoSystemBattery) && w.BatteryLifePercent <= 1; batteryLevel = (int)MathF.Round(w.BatteryLifePercent * 100); charging = w.PowerLineStatus == PowerLineStatus.Online; }
        if (battery.Step(hasBattery && settings.BatteryAlert, batteryLevel, charging, settings.BatteryLevel) is var due && !battery.Low) { batteryUntil = 0; batteryDue = false; return; }
        // Jamais par-dessus un jeu ou un film, ni quand personne ne regarde : l'alerte attend alors le retour.
        batteryDue |= due; if (!batteryDue || suspended || native.Peeking || cinema is { Alive: true, Saver: true }) return;
        // Le lecteur en plein ecran, s'il est devant, le dit lui-meme : la barre ne passerait pas par-dessus.
        if (InCinema && cinema!.InFront) { batteryDue = false; cinema.Say(L.T("Batterie faible : {0}", L.Percent(batteryLevel)), 6); return; }
        if (Full) return; batteryDue = false; batteryUntil = Stage.Now + 8; Appear();
    }
    /// Contours rouges : battement marque pendant l'alerte, plus lent ensuite tant que la barre est la.
    void PaintAlarm(double now) {
        if (!battery.Low || !st.Shown || quiet) return; float wave = st.AnimSeconds <= 0 ? 1 : 0.5f + 0.5f * (float)Math.Sin(now * (BatteryRinging ? 7.5 : 2.6) % (2 * Math.PI));
        st.Glass.Rim = new(Red, DeepRed, Red, DeepRed, BatteryRinging ? 0.35f + 0.65f * wave : 0.3f + 0.35f * wave, 0, 1e6f, waveFrom);
    }
    float AlarmSwell(double now) => BatteryRinging && st.AnimSeconds > 0 && !quiet ? 0.5f * (0.5f + 0.5f * (float)Math.Sin(now * 7.5 % (2 * Math.PI))) : 0;
    Color4 AlarmInk(Color4 ink) => ink.R < 0.5f ? new(0.76f, 0.03f, 0.06f, ink.A) : new(1, 0.47f, 0.43f, ink.A);

    // --- Reflet qui suit la souris --------------------------------------------------------
    PointF shineAt; float shine;
    void StepShine(PointF p, float dt) {
        bool on = settings.Shine && !quiet && st.Shown; if (shine < 0.01f) shineAt = p; float k = st.AnimSeconds <= 0 ? 1 : MathF.Min(1, dt * 16); shineAt = new(shineAt.X + (p.X - shineAt.X) * k, shineAt.Y + (p.Y - shineAt.Y) * k);
        shine += ((on ? settings.ShinePower : 0) - shine) * MathF.Min(1, k); st.Glass.Shine = shine < 0.01f ? default : (shineAt.X, shineAt.Y, 95 * S, shine);
    }

    // --- Ecran de veille --------------------------------------------------------------
    /// Pour les essais : secondes sans toucher au PC.
    public double? TestIdle; uint saverTick; double saverAt = -99;
    void StepSaver() {
        if (cinema is { Alive: true, Saver: true } && suspended) cinema.Close(); if (!settings.Cinema.Saver || InCinema || suspended || native.Peeking || Ringing) return;
        double idle = TestIdle ?? Native.IdleSeconds(); if (!SaverRule.Opens(true, settings.Cinema.SaverMinutes, idle, true)) return; var t = TestTrack ?? media.Now; bool plays = t is { Playing: true }, song = settings.Player && t is { Playing: true, Web: false, Video: false };
        if (!song && !SaverRule.Alone(settings.Cinema.SaverAlone, plays, TestPointer is null && !awake.On && off.At is null && !off.AfterDownload && Native.ScreenAsked())) return; // la demande peut venir de « PC eveille » lui-meme
        if (Full || TestPointer is null && Desktop.Presenting()) return; uint tick = TestIdle is null ? Native.LastInput() : 1; if (tick == saverTick && Stage.Now - saverAt < 60) return; (saverTick, saverAt) = (tick, Stage.Now); // une seule fois par absence, meme s'il se referme aussitot
        OpenCinema(true); // ni pendant un film, ni un jeu, ni une presentation
    }
    IEnumerable<Row> AssistRows() {
        Row Slide(float min, float max, Func<float> get, Action<float> set, Func<string> text) => new() { Glyph = "", Get = () => (get() - min) / (max - min), Set = v => { set(min + v * (max - min)); dirtySettings = true; }, Value = text };
        yield return Toggle(L.T("Reflet qui suit la souris"), "\uE962", () => settings.Shine, v => settings.Shine = v); if (settings.Shine) yield return Slide(0.2f, 2, () => settings.ShinePower, v => settings.ShinePower = MathF.Round(v * 20) / 20, () => L.Percent(settings.ShinePower * 100));
        yield return Toggle(L.T("Loupe dans la barre"), "\uE721", () => settings.Search, v => settings.Search = v);
    }
    IEnumerable<Row> BatteryRows() {
        yield return Toggle(L.T("Alerte de batterie faible"), "\uE851", () => settings.BatteryAlert, v => { settings.BatteryAlert = v; batteryNext = 0; }); if (!settings.BatteryAlert) yield break;
        yield return new() { Glyph = "", Get = () => (settings.BatteryLevel - 5) / 45f, Set = v => { settings.BatteryLevel = 5 * (int)MathF.Round((5 + v * 45) / 5); dirtySettings = true; }, Value = () => L.Percent(settings.BatteryLevel) };
    }
}
