using LiquidWindows.Core;
using LiquidWindows.Glass;
using LiquidWindows.Shell;
using LiquidWindows.SystemState;
using Vortice.Direct2D1;
using Color4 = LiquidWindows.Ui.Ink;

namespace LiquidWindows.Ui;

sealed partial class BarUi : IDisposable {
    const float Merge = 24, PanelGap = 15;
    readonly Stage st; readonly Apps apps; readonly Settings settings; readonly string settingsPath; readonly NativeTaskbar native; readonly SystemMonitor sys; readonly EdgeTrigger edge; readonly MediaWatcher media; readonly WidgetData widgets; readonly Updater updates; readonly BassListener bass = new(); readonly PlayerPose player = new(); readonly Tray? tray; readonly Dictionary<int, ID2D1Bitmap?> trayIcons = new(); int hoverTile = -1; double tileClick; TrayIcon? lastTile;
    const int PerRow = 6; bool HasTray => settings.Tray && tray is { Items.Count: > 0 };
    readonly Painter paint; readonly Visibility visibility = new(); readonly bool replace;
    readonly Dictionary<string, ID2D1Bitmap?> icons = new(StringComparer.OrdinalIgnoreCase); int iconPx;
    LayoutResult layout = null!; Panel? panel; float open; bool closing; double panelTick, hoverSince; HitTarget hover; int hoverRow = -1, dragRow = -1; bool downOutside = true;
    readonly float[] growGlyph = new float[5]; float[] grow = []; GlassShape panelShape; bool edgeTouched, dirtySettings; double nextSave;
    /// Position imposee de la souris, pour les essais.
    public PointF? TestPointer { get => st.TestPointer; set => st.TestPointer = value; }
    public Panel? OpenPanel => panel; public (float L, float R) Sides => (leftOut, player.Free ? 1 : player.Out); public PlayerPose Player => player; public float FoldAfter = 30; public float? TestBass, TestVoice; public Track? TestTrack; public PointF Shake => shake; public LayoutResult Layout => layout; public IReadOnlyList<AppEntry> Entries => apps.Entries; public bool Peeking => native.Peeking;
    /// `zoom` : barre etiree en taille.
    float BaseScale => st.Scale * settings.Size; float zoom = 1; float S => BaseScale * zoom;

    public BarUi(Stage stage, Apps a, Settings s, string path, NativeTaskbar n, SystemMonitor m, MediaWatcher music, WidgetData data, Updater up, bool replaceTaskbar, Tray? background = null) {
        tray = background; clips = new(() => st!.Win.Handle);
        media = music; widgets = data; updates = up; widgets.City = s.City;
        st = stage; apps = a; settings = s; settingsPath = path; native = n; sys = m; replace = replaceTaskbar; paint = new(st.Dev); edge = new(st.Screen);
        st.Build = Build; st.Paint = Paint; st.Message = OnMessage; st.Second += OnSecond; st.WindowChanged += OnWindow; st.Hidden += OnHidden; st.BeforeFrame = Decide; st.Busy = Busy; st.Calm = AtRest; room = new(edge.Handle); edge.Moved += () => room.Again();
        edge.Touched += () => { if (TestPointer is null && !native.Peeking && !Desktop.IsFullscreen(st.Screen)) { edgeTouched = true; Appear(); } };
        apps.SetOrder(settings.Order); apps.Changed += LoadIcons; InitTools(); OnWindow(); edge.Enabled = true; Watch(false);
    }
    bool suspended, locked, dark;
    /// Session verrouillee ou ecran eteint : rien a afficher.
    void Suspend() { bool on = locked || dark, was = suspended; suspended = on; if (was && !on) Back(); if (on) { CloseNow(); dragRow = -1; player.Reset(); st.Cut(); } Watch(st.Shown); }
    void OnWindow() { ToolsLost(); dragRow = -1; player.Reset(); WatchWindow(); Native.WTSRegisterSessionNotification(st.Win.Handle, 0); if (locked && !Native.SessionLocked()) { locked = false; Suspend(); } Native.RegisterPowerSettingNotification(st.Win.Handle, new Guid("6FE69556-704A-47A0-8F24-C28D936FDA47"), 0);
        paint.SetTarget(st.Win.Buffer); edge.Move(st.Screen); fileOver = false; AcceptFiles(); VoiceKeys(); ApplyLook(); Relayout(); }
    void ApplyLook() { float k = st.Scale / 1.25f; st.Glass.Look = GlassLook.Default with { Strength = 36 * k * settings.Strength, Bezel = 28 * k * settings.Size * zoom, Blur = 2.5f * k * settings.Blur, Unit = S, Contrast = settings.Contrast, Shadow = 0.2f * settings.Contrast }; st.Glass.Colors = Themes.Colors(settings.Theme, settings.ThemeHue, settings.ThemeAmount); }
    public void Appear() {
        if (!st.Shown) Prepare(); visibility.Update(new(true, false, false, false), Time);
        apps.Watch(true); apps.Refresh(); sys.Active = true; Watch(true); Relayout(); st.Show();
    }
    void Prepare() { quiet = Full && settings.GameMode; st.NoSource = quiet; st.AnimSeconds = Desktop.Animations ? 0.35 : 0; st.UseCapture = Desktop.Transparency && st.TestSource is null && !quiet; }
    static TimeSpan Time => TimeSpan.FromSeconds(Stage.Now);
    void Watch(bool on) { media.Active = settings.Player && (sleep.End is not null || !suspended && (on || InCinema || settings.PlayerStay || settings.Announce || settings.SongHistory || settings.Cinema.Saver)); media.All = settings.AllPlayers && media.Real; widgets.Active = on && settings.Widget is "meteo" or "systeme" && on; }
    void OnHidden() { SaveTrophies(); games.Save(); dragRow = -1; EndGrip(); EndAppDrag(); previews.Sync([]); sys.MixerOn = InCinema; bass.Active = InCinema; SaveSongs(); Watch(false); closing = false; apps.Watch(false); sys.Active = false; leftOut = 0; hiddenAt = Stage.Now; panel = null; open = 0; hover = default; SaveIfNeeded(true); }
    void OnSecond() {
        bool full = !st.Shown && Desktop.IsFullscreen(st.Screen); edge.Enabled = !full && !native.Peeking;
        if (native.Peeking && st.Shown) st.Hide();
        StepTimer(); if (st.Live && !st.Shown && Full) st.Win.Raise();
        UpdateTrack(); StepSong(); StepSleep(); StepBattery(); StepTools(); StepSaver(); StepPlayTime(); bool calm = !st.Live || PetAlone; media.Slow = calm && !InCinema; if (calm && !InCinema) { if (sleep.End is null) sys.MixerOn = false; bass.Active = st.Live && PetListens && !suspended; SaveSongs(); } if (InCinema) { KeepForCinema(); SaveIfNeeded(false); } if (!st.Live && CanStay) { Prepare(); st.Stay = true; }
        StepAlways(); StepIcons();
        // Une mise a jour prete s'installe quand la barre est cachee (ou, si elle reste visible, quand personne ne touche au PC) et qu'aucune appli n'est en plein ecran.
        if (updates.Ready is not null && settings.AutoUpdate && !PetFlies && !PetPlays && !InCinema && !full && !native.Peeking && (st.Shown ? settings.AlwaysShow && panel is null && !Full && Native.IdleSeconds() > 60 : Stage.Now - hiddenAt > 5) && inbox.Now is null && notices.Count == 0 && (inbox.Missed + away.View.Count == 0 || settings.QuietOn)) InstallUpdate();
    }
    PointF Pointer => st.Pointer();
    void Decide() {
        WatchPong(); WatchPlay(); StepQuiet(); StepTitle(); GlassShape? side = player.Free && !player.Docked ? null : layout.Right;
        var p = Pointer; float x0 = MathF.Min(layout.Left?.X ?? layout.Bar.X, MathF.Min(side?.X ?? layout.Bar.X, layout.Bar.X)), x1 = MathF.Max(layout.Left?.Right ?? 0, MathF.Max(side?.Right ?? 0, layout.Bar.Right));
        bool inside = new RectangleF(x0, layout.Bar.Y, x1 - x0, st.Win.Bounds.Height - layout.Bar.Y).Contains(p) || panel is not null && RectangleF.Inflate(Rect(panelShape), 0, PanelGap * S).Contains(p);
        bool atEdge = edgeTouched || p.Y >= st.Win.Bounds.Height - 2 && TestPointer is null || holdingPet; edgeTouched = false; // la mascotte en main, la barre monte pour qu'on puisse l'y poser
        bool pressed = (Native.GetAsyncKeyState(1) | Native.GetAsyncKeyState(2)) < 0 && TestPointer is null;
        if (pressed && panel is not null && !inside && dragRow < 0 && !wiping) ClosePanel();
        if (!visibility.Update(new(atEdge, inside, panel is not null && !closing || dragRow >= 0 || gripping || dragApp is not null || Ringing || BatteryRinging || ToolsHold, Full || PongOn, Always), Time) || native.Peeking || suspended) st.Hide(); else if (st.Shown) st.Show(); else Appear();
        SaveIfNeeded(false);
    }
    bool Full => TestFull ?? TestPointer is null && Desktop.IsFullscreen(st.Screen);
    // --- Toujours visible ----------------------------------------------------
    readonly DeskRoom room; double keptAt, lookAt, backAt; bool labelsMoving; (nint, int, int, int, int) behind; /// Place demandee a Windows, en pixels.
    public int RoomNow { get; private set; }
    /// Vaut aussi pour le grand lecteur, qui prend tout l'ecran : la barre lui laisse la place.
    bool Always => settings.AlwaysShow && !InCinema;
    /// Rien ne bouge et la souris est loin : inutile de redessiner sans arret.
    bool AtRest() {
        if (!Always || panel is not null || gripping || grabbed || hover.Kind != HitKind.None || battery.Low || labelsMoving || tipShape.W > 0 || dropShape.W > 0 && DropAway || PetMoves) return false; var p = Pointer;
        if (p.Y > layout.Bar.Y - 90 * S || leftOut is > 0 and < 1 || petOut is > 0 and < 1 || player.Moving) return false; foreach (var g in grow) if (g > 0.01f) return false; foreach (var g in growGlyph) if (g > 0.01f) return false;
        double t = Stage.Now; if (settings.Charge && t - chargeAt < ChargeFill.Rise + ChargeFill.Hold + ChargeFill.Fade || t - digitAt.Max() < LiquidDigits.Melt) return false;
        st.RestDraw = (petHead.Width > 0 || settings.Matter != "verre") && st.AnimSeconds > 0 ? 0.05 : 1; return true;
    }
    /// Pour les essais : ce qui empeche la barre de se reposer.
    public string Awake => string.Join(", ", new (string, bool)[] { ("musique", MusicBusy), ("outils", ToolsBusy), ("panneau", panel is not null), ("lecteur", player.Moving || player.Out is > 0 and < 1), ("titre", marqueeOn && player.Shape is not null), ("tremble", tremble > 0.02f), ("vagues", waves.Any), ("basses", BassNow > 0.05f), ("voix", voice > 0.02f || VoiceNow > 0.05f), ("theme", st.Glass.Theme is > 0 and < 1), ("souris", hover.Kind != HitKind.None || Pointer.Y > layout.Bar.Y - 90 * S), ("batterie", battery.Low), ("textes", labelsMoving), ("bulle", tipShape.W > 0), ("goutte", dropShape.W > 0 && DropAway), ("icones", grow.Any(g => g > 0.01f) || growGlyph.Any(g => g > 0.01f)), ("reste", !AtRest() || Busy()) }.Where(x => x.Item2).Select(x => x.Item1));
    void StepAlways() {
        if (Always && !PongOn && !st.Shown && !Full && !native.Peeking && !suspended) Appear();
        // Rien ne la fait plus descendre : ce qui s'enregistrait a ce moment-la s'enregistre ici.
        if (st.Shown && settings.AlwaysShow && Stage.Now - keptAt > 60) { keptAt = Stage.Now; SaveTrophies(); games.Save(); SaveSongs(); }
        // Elle ne remonte plus : ce qui se relisait a ce moment-la se relit ici.
        if (st.Shown && Always && Stage.Now - lookAt > 3) { lookAt = Stage.Now; st.AnimSeconds = Desktop.Animations ? 0.35 : 0; st.SetCapture(Desktop.Transparency && st.TestSource is null && !quiet); }
        if (st.Shown && Always && settings.Record && TestPointer is null) { nint f = Native.GetForegroundWindow(); Native.GetWindowRect(f, out var r); var at = (f, r.L, r.T, r.R, r.B); if (at != behind || Stage.Now - backAt > (Native.IdleSeconds() < 10 ? 10 : 30)) { behind = at; backAt = Stage.Now; st.Refresh(0.35); } }
        // Sans le tremblement des basses, qui deplace la barre a chaque image.
        float under = st.Win.Bounds.Height - (layout.Bar.Y - shake.Y); int want = settings.AlwaysShow && settings.LeaveRoom ? (int)MathF.Ceiling(2 * under - layout.Bar.H) : 0;
        RoomNow = want; if (replace) room.Set(want, st.Screen);
    }
    static RectangleF Rect(GlassShape s) => new(s.X, s.Y, s.W, s.H);
    const float WidgetWidth = 176, PlayerWidth = 316, CompactPlayer = 206;
    // Place disponible de part et d'autre d'une barre elargie : le lecteur se resserre avant de la bloquer.
    float Room => st.Win.Bounds.Width * 0.96f / S - 8; float SideFor(float bar) => Math.Clamp((Room - bar) / 2 - BarLayout.SideGap, CompactPlayer, PlayerWidth);
    float Sides2 => 2 * (BarLayout.SideGap + MathF.Max(settings.Widget == "aucun" ? 0 : WidgetWidth, playerOn ? CompactPlayer : 0));
    float MaxBar => Room - Sides2;
    /// Largeur maximale en tirant un bord, a l'echelle de base.
    float MaxPull => settings.Stretch == "taille" ? MathF.Max(MaxBarBase, 0) is var m && BarLayout.Natural(apps.Entries.Count, HasTray, settings.Search) is var n ? MathF.Min(m, n * MaxZoom(n)) : 0 : MaxBarBase;
    float MaxBarBase => st.Win.Bounds.Width * 0.96f / BaseScale - 8 - Sides2;
    float MaxZoom(float natural) => MathF.Max(1, MathF.Min(1.5f / settings.Size, (st.Win.Bounds.Width * 0.96f / BaseScale - 8) / (natural + Sides2)));
    readonly Dictionary<string, float> labelWidth = new(StringComparer.OrdinalIgnoreCase), titleWidth = new(); float[] labels = [];
    static string TitleOf(AppEntry e) => (e.Windows.FirstOrDefault(w => w.Active) ?? e.Windows[0]).Title;
    void StepLabels(float dt) {
        labelsMoving = false; if (settings.Width <= 0 || settings.Stretch != "titres") { labels = []; labelWidth.Clear(); return; }
        if (titleWidth.Count > 300) titleWidth.Clear(); labels = new float[apps.Entries.Count];
        for (int i = 0; i < labels.Length; i++) {
            var e = apps.Entries[i]; float want = 0; if (e.Windows.Count > 0) { var t = TitleOf(e); if (!titleWidth.TryGetValue(t, out want)) titleWidth[t] = want = MathF.Min(BarLayout.MaxLabel, paint.Measure(t, 13, true) + 16); }
            float v = labelWidth.TryGetValue(e.AppId, out var old) && st.Reveal >= 1 && st.AnimSeconds > 0 ? old + (want - old) * MathF.Min(1, dt * 12) : want; labels[i] = labelWidth[e.AppId] = MathF.Abs(v - want) < 0.5f ? want : v; labelsMoving |= labels[i] != want;
        }
    }
    void Relayout() {
        int n = apps.Entries.Count; float width = settings.Width, z = 1;
        if (width > 0 && settings.Stretch == "taille" && BarLayout.Natural(n, HasTray, settings.Search) is var nat && width > nat) { z = Math.Clamp(width / nat, 1, MaxZoom(nat)); width = nat; }
        if (z != zoom) { zoom = z; ApplyLook(); }
        layout = BarLayout.Compute(n, st.Win.Bounds.Size, st.Screen.Width, S, width, settings.Widget == "aucun" ? 0 : WidgetWidth, playerOn ? (width > 0 ? SideFor(width) : PlayerWidth) : 0, width > 0 ? MaxBar : 0, settings.PlayerLeft, labels.Length == n && n > 0 ? labels : null, HasTray, settings.Search);
        Panel.MaxHeight = MathF.Min(440, (st.Win.Bounds.Height - layout.Bar.H) / S - BarLayout.Gap - PanelGap - 2 * Panel.Pad - 8); if (grow.Length != layout.Icons.Count) Array.Resize(ref grow, layout.Icons.Count);
    }

    // --- Verre -------------------------------------------------------------
    void Build(Scene scene, float e, double dtd) {
        float dt = (float)dtd; bool up = st.Wanted || e > 0; if (up) { Stage.Mark = "applis"; apps.Refresh(); StepAppDrag(Pointer); StepLabels(dt); } Stage.Mark = "scene"; UpdateTrack(); lastE = e;
        if (track is not null) lastTrack = track; playerOn = track is not null || player.Shape is not null; if (gripping) Grip(Pointer); Relayout(); var p = Pointer; double now = Stage.Now; StepGrab(p); StepRing(now);
        var dock = layout.Right; float step = st.AnimSeconds <= 0 ? 1 : dt; bool ready = st.Wanted && e > 0.9f;
        player.Step(dock, layout.Bar, st.Win.Bounds.Size, S, dt, now, st.Wanted, ready, e <= 0, CanStay, track is not null, settings, st.AnimSeconds > 0, p); st.Stay = player.Free || CanStay || KeepUp;
        if (player.TakeHit() is var v and not 0 && player.Docked) pushV += (settings.PlayerLeft ? -v : v) * 0.14f;
        ShakeBar(dt); PlacePlayer(); StepShine(p, dt); var hit = Hit(p); if (hit != hover) { if (settle) settle = false; else if (hit.Kind != hover.Kind || hit.Index != hover.Index) peekMute = false; hover = hit; hoverSince = now; } StepPeek(now, p); StepMusic(dt, now); PaintAlarm(now);
        scene.Merge = Merge * S; var bar = st.Rising(layout.Bar, e, S); if (up) scene.Shapes.Add(Swell(bar));
        leftOut = Slide(leftOut, ready && layout.Left is not null, step);
        if (layout.Left is { } lw && leftOut > 0) scene.Shapes.Add(Swell(PlayerPose.Emerge(lw, bar, leftOut))); if (player.Shape is { } pl) scene.Shapes.Add(Swell(Moved(pl)));
        if (hover.Kind == HitKind.Widget && leftOut < 0.95f || hover.Kind == HitKind.Media && !player.Usable) hover = default;
        for (int i = 0; i < grow.Length; i++) { float t = hover == new HitTarget(HitKind.App, i) ? 1 : 0; grow[i] += (t - grow[i]) * MathF.Min(1, dt * 14); }
        // Bouton Demarrer, puis precedent, lecture, suivant et progression.
        for (int i = 0; i < 5; i++) { float t = hover == (i == 0 ? new HitTarget(HitKind.Start) : new HitTarget(HitKind.Media, i)) ? 1 : 0; growGlyph[i] += (t - growGlyph[i]) * MathF.Min(1, dt * 14); }
        BuildPanel(scene, dt, now, p); StepFog(dt, p); StepFile(p); StepFluid(now);
        if (lineShape.W > 0) scene.Shapes.Add(lineShape); SyncPreviews(); if (panel is null && !grabbed && !pressPet && dragApp is null && Tip(now) is { } tip) {
            float size = 13 * S, w = paint.Measure(tip.Text, size) + 26 * S, h = 32 * S, x = Math.Clamp(tip.X - w / 2, 4, st.Win.Bounds.Width - w - 4);
            tipShape = new(x, layout.Bar.Y - h - PanelGap * S, w, h, h / 2); scene.Shapes.Add(tipShape);
        } else tipShape = default;
        StepIsland(scene, dt); StepDrop(scene, dt, p, ready); StepPet(scene, dt, p, ready, now); StepGhost(scene, now); StepOrb(scene, dt);
    }
    float leftOut, lastE;
    static float Slide(float v, bool on, float dt) => Math.Clamp(v + (on ? dt / 0.38f : -dt / 0.14f), 0, 1);
    static float Fade(float v) => Math.Clamp((v - 0.55f) / 0.45f, 0, 1);
    GlassShape tipShape; float growTray;
    // --- Applis en arriere-plan -------------------------------------------------
    void OpenTray() => Open(new("tray", Center(new(HitKind.Tray)), PerRow * 46 + 2 * Panel.Pad, TrayRows));
    List<Row> TrayRows() {
        var all = tray?.Items ?? []; var named = hoverTile >= 0 && hoverTile < all.Count ? all[hoverTile].Tip.Split('\n')[0].Trim() : "";
        return [new() { Header = true, Text = named.Length > 0 ? named : L.T("En arrière-plan") }, .. all.Chunk(PerRow).Select(c => new Row { Tiles = c }), new() { Text = L.T("Afficher la barre Windows"), Detail = "15 s", Glyph = "\uE7C4", Click = Peek }];
    }
    static RectangleF Tile(RectangleF r, int i) => new(r.X + i * r.Width / PerRow, r.Y, r.Width / PerRow, r.Height);
    int TileAt(PointF p) { if (panel is not { Id: "tray" } || !Viewport.Contains(p)) return -1; int n = 0; foreach (var (_, row, r) in RowRects()) if (row.Tiles is { } t) { for (int i = 0; i < t.Count; i++) if (Tile(r, i).Contains(p)) return n + i; n += t.Count; } return -1; }
    public PointF TileCenter(int k) { foreach (var (_, row, r) in RowRects()) if (row.Tiles is { } t) { if (k < t.Count) { var c = Tile(r, k); return new(c.X + c.Width / 2, c.Y + c.Height / 2); } k -= t.Count; } return default; }
    bool ClickTile(PointF p, bool right) {
        int i = TileAt(p); var all = tray?.Items ?? []; if (i < 0 || i >= all.Count) return false; var t = all[i]; bool twice = !right && lastTile is { } l && l.Window == t.Window && l.Id == t.Id && Stage.Now - tileClick < 0.45;
        lastTile = t; tileClick = Stage.Now; Native.GetCursorPos(out var at); Tray.Click(t, right, twice, new(at.X, at.Y)); if (right) ClosePanel(); return true;
    }
    void PaintTiles(IReadOnlyList<TrayIcon> t, RectangleF r, int first, float a, Color4 ink) {
        for (int i = 0; i < t.Count; i++) {
            if (!trayIcons.TryGetValue(t[i].Stamp, out var b)) { if (trayIcons.Count > 80) { foreach (var o in trayIcons.Values) o?.Dispose(); trayIcons.Clear(); } trayIcons[t[i].Stamp] = b = t[i].Pixels is { } px ? paint.Bitmap(px, TrayIcon.Px) : null; }
            var c = Tile(r, i); float s = MathF.Round(22 * S * (first + i == hoverTile ? 1.2f : 1)); if (b is not null) paint.Image(b, new(MathF.Round(c.X + (c.Width - s) / 2), MathF.Round(c.Y + (c.Height - s) / 2), s, s), a);
        }
    }
    RectangleF? CellOf(HitTarget h) => h.Kind switch { HitKind.Start => layout.Start, HitKind.App when h.Index < layout.Icons.Count => layout.Icons[h.Index], HitKind.More => layout.More, HitKind.Search => layout.Search, HitKind.Status => layout.Status, HitKind.Tray => layout.Tray, HitKind.Widget when layout.Left is { } l => new RectangleF(l.X + 6 * S, l.Y, l.W - 12 * S, l.H),
        HitKind.Media when layout.Media is { } m => h.Index == 0 ? new RectangleF(m[0].X + 6 * S, m[0].Y, m[0].Width - 8 * S, m[0].Height) : m[h.Index], _ => null };
    (string Text, float X)? Tip(double now) {
        if (now - hoverSince < 0.5 || CellOf(hover) is not { } c) return null;
        string? t = hover.Kind switch { HitKind.Start => L.T("Démarrer"), HitKind.App => apps.Entries[hover.Index].Name, HitKind.More => L.T("Autres applis"), HitKind.Search when panel is null => L.T("Rechercher une appli"), HitKind.Tray when panel is null => L.T("Applis en arrière-plan"), _ => null };
        return t is null ? null : (t, Center(hover));
    }
    void BuildPanel(Scene scene, float dt, double now, PointF p) {
        if (panel is null) return;
        if (now - panelTick > 0.25 && dragRow < 0) { panelTick = now; panel.Update(); }
        float speed = st.AnimSeconds <= 0 ? 1000 : 1 / 0.28f; open = Math.Clamp(open + (closing ? -dt : dt) * speed, 0, 1);
        if (closing && open <= 0) { panel = null; closing = false; return; }
        float k = open * open * (3 - 2 * open), w = Mix(56, panel.Width, k) * S, h = Mix(40, panel.Height, k) * S;
        float cx = Math.Clamp(panel.Anchor, w / 2 + 6, st.Win.Bounds.Width - w / 2 - 6), y = Mix(layout.Bar.Y + 8 * S, layout.Bar.Y - (panel.Height + PanelGap) * S, k);
        // Reglages d'un lecteur pose loin de la barre : a cote de lui.
        if (NearPlayer(panel.Id) && player.Free && !player.Docked && player.Shape is { } at) { float room = st.Win.Bounds.Height - h - 6; y = Math.Clamp(at.Y + at.H / 2 < st.Win.Bounds.Height / 2f ? at.Bottom + PanelGap * S * k : at.Y - PanelGap * S * k - h, 6, MathF.Max(6, room)); }
        panelShape = new(cx - w / 2, y, w, h, 26 * S); scene.Shapes.Add(panelShape);
        hoverRow = open > 0.9f ? RowAt(p) : -1; StepPick(p); int tile = open > 0.9f ? TileAt(p) : -1; if (tile != hoverTile) { hoverTile = tile; if (panel.Id == "tray") panel.Update(); }
        if (dragRow >= 0) Drag(p);
    }
    static float Mix(float a, float b, float t) => a + (b - a) * t;

    // --- Dessin -------------------------------------------------------------
    void Paint(bool dark) {
        float th = st.Glass.Theme; dark = th > 0.5f; Color4 ink = dark ? new(0.02f, 0.03f, 0.05f, 1) : new(1, 1, 1, 1), soft = ink with { A = 0.82f };
        paint.Begin();
        float reveal = Math.Clamp(((float)st.Reveal - 0.45f) / 0.55f, 0, 1);
        if (reveal > 0) {
            float a = reveal; Color4 I(Color4 c) => c with { A = c.A * a }; float mid = layout.Bar.Y + layout.Bar.H / 2;
            var sr = layout.Start; float q = layout.IconSize * 0.27f * (1 + 0.15f * growGlyph[0]), g = q * 0.18f, cx = sr.X + layout.Cell / 2, ms = mid - IconLift(-1, cx);
            foreach (var (dx, dy) in new[] { (-1, -1), (0, -1), (-1, 0), (0, 0) }) paint.Fill(new(cx + dx * (q + g) + g / 2, ms + dy * (q + g) + g / 2, q, q), q * 0.22f, I(ink));
            for (int i = 0; i < layout.Icons.Count && i < apps.Entries.Count; i++) {
                var e = apps.Entries[i]; var r = layout.Icons[i]; bool held = dragApp is not null && e.AppId.Equals(dragApp, StringComparison.OrdinalIgnoreCase); r.X = IconX(i, e.AppId, r.X); float s = layout.IconSize * (1 + 0.15f * (held ? 1 : grow[i]) + 0.1f * pulse), up = IconLift(i, r.X + layout.Cell / 2) + (held ? 7 * S : 0); bool still = grow[i] < 0.01f && MathF.Abs(up) < 0.05f && pulse < 0.01f;
                if (still) s = MathF.Round(s); var box = new RectangleF(r.X + (layout.Cell - s) / 2, mid - s / 2 - up, s, s); if (still) box.Location = new(MathF.Round(box.X), MathF.Round(box.Y));
                DrawIcon(e.AppId, e.Name, box, a, ink); PaintBadge(BadgeOf(e), box, a);
                if (r.Width > layout.Cell + 20 * S && e.Windows.Count > 0) paint.Text(TitleOf(e), new(r.X + layout.Cell - 3 * S, r.Y - Lift(r.X + r.Width / 2), r.Width - layout.Cell - 5 * S, r.Height), 13 * S, I(e.Windows.Any(x => x.Active) ? ink : soft), Align.Left, e.Windows.Any(x => x.Active));
                if (e.Windows.Count > 0) { bool act = e.Windows.Any(x => x.Active); float w = (act ? 14 : 4) * S, h = 4 * S; paint.Fill(new(r.X + (layout.Cell - w) / 2, layout.Bar.Bottom - 11 * S - Lift(r.X + layout.Cell / 2), w, h), h / 2, I(act ? ink : soft)); }
            }
            if (layout.Search is { } lo) { growSearch += ((hover.Kind == HitKind.Search ? 1 : 0) - growSearch) * 0.2f; paint.Text("\uE721", lo with { Y = lo.Y - Lift(lo.X + lo.Width / 2) }, 19 * S * (1 + 0.18f * growSearch), I(ink), Align.Center, glyph: true); }
            if (layout.More is { } m) paint.Text("\uE712", m with { Y = m.Y - Lift(m.X + m.Width / 2) }, 18 * S, I(ink), Align.Center, glyph: true);
            if (layout.Tray is { } tr0) { growTray += ((hover.Kind == HitKind.Tray ? 1 : 0) - growTray) * 0.2f; paint.Text(panel is { Id: "tray" } && !closing ? "\uE70D" : "\uE70E", tr0 with { Y = tr0.Y - Lift(tr0.X + tr0.Width / 2) }, 15 * S * (1 + 0.18f * growTray), I(ink), Align.Center, glyph: true); }
            PaintStatus(layout.Status, I(ink)); PaintGrips(I(ink));
            float fl = a * Fade(leftOut);
            if (layout.Left is { } lw && fl > 0) PaintWidget(lw with { Y = lw.Y - Lift(lw.X + lw.W / 2) }, ink with { A = fl }, fl);
        }
        float fr = player.Free ? 1 : reveal * player.Opacity; if (layout.Right is { } rp && player.Shape is not null && lastTrack is { } tr && fr > 0) PaintPlayer(rp, tr, ink with { A = fr }, fr, dark);
        if (tipShape.W > 0 && Tip(Stage.Now) is { } tip) { Backdrop(tipShape, dark, 1); paint.Text(tip.Text, Rect(tipShape), 13 * S, ink, Align.Center); }
        PaintPong(dark, ink); PaintPet(ink); PaintIsland(dark, ink); PaintOrb(dark, ink); PaintLine(dark, ink); if (panel is not null) PaintPanel(dark, ink, soft);
        paint.End();
    }
    void Backdrop(GlassShape s, bool dark, float a) => paint.Fill(Rect(s), s.Radius, dark ? new(1, 1, 1, 0.45f * a) : new(0.04f, 0.05f, 0.08f, 0.45f * a));
    void DrawIcon(string id, string name, RectangleF r, float a, Color4 ink) {
        if (icons.GetValueOrDefault(id) is { } b) { paint.Image(b, r, a); return; }
        paint.Fill(r, r.Width * 0.24f, ink with { A = 0.18f * a }); paint.Text(name.Length > 0 ? name[..1].ToUpper() : "?", r, r.Width * 0.5f, ink with { A = a }, Align.Center, true);
    }
    // --- Bords, widget et lecteur ---------------------------------------------
    bool gripping; float gripFrom, gripOff; double gripTime; double hiddenAt; Track? track, lastTrack; double trackSeen; bool playerOn;
    void PaintGrips(Color4 ink) {
        if (hover == default && !gripping) return;
        for (int i = 0; i < 2; i++) { bool on = gripping || hover == new HitTarget(HitKind.Grip, i); float w = 3 * S, h = (on ? 26 : 16) * S, x = i == 0 ? layout.Bar.X + 7 * S : layout.Bar.Right - 7 * S - w; paint.Fill(new(x, layout.Bar.Y + (layout.Bar.H - h) / 2, w, h), w / 2, ink with { A = ink.A * (on ? 1 : 0.45f) }); }
    }
    void Grip(PointF p) {
        if (MathF.Abs(p.X - gripFrom) < 4 && settings.Width == 0) return;
        settings.Width = BarLayout.Resize(layout, p.X + gripOff, BaseScale, MaxPull); dirtySettings = true;
    }
    void EndGrip() { if (!gripping) return; gripping = false; Native.ReleaseCapture(); }
    void TwoLines(string top, string bottom, RectangleF r, Color4 ink, float size = 14) {
        float mid = r.Y + r.Height / 2; paint.Text(top, r with { Y = mid - 21 * S, Height = 21 * S }, size * S, ink, Align.Left, true); paint.Text(bottom, r with { Y = mid, Height = 19 * S }, 12 * S, ink with { A = ink.A * 0.88f });
    }
    void PaintWidget(GlassShape s, Color4 ink, float a) {
        var icon = new RectangleF(s.X + 14 * S, s.Y, 38 * S, s.H); var text = new RectangleF(icon.Right + 9 * S, s.Y, s.Right - icon.Right - 24 * S, s.H); var now = DateTime.Now;
        switch (settings.Widget) {
            case "meteo":
                if (settings.City is not { } c) { paint.Emoji("🌤️", icon, 25 * S, a); TwoLines(L.T("Météo"), L.T("Choisir ma ville"), text, ink); break; }
                if (widgets.Weather is not { } w) { paint.Emoji("🌤️", icon, 25 * S, a); TwoLines(c.Name, widgets.Failed ? L.T("Pas de réseau") : L.T("Chargement…"), text, ink); break; }
                var d = Weather.Describe(w.Code, w.IsDay); paint.Emoji(d.Icon, icon, 25 * S, a); TwoLines($"{w.Temp}°", c.Name, text, ink, 17); break;
            case "horloge": paint.Text("\uE823", icon, 22 * S, ink, Align.Center, glyph: true); TwoLines(now.ToString("HH:mm:ss"), L.Day(now, true), text, ink, 16); break;
            case "systeme":
                for (int i = 0; i < 2; i++) {
                    int v = i == 0 ? widgets.Cpu : widgets.Memory; float x = s.X + 22 * S, y = s.Y + s.H / 2 + (i == 0 ? -20 : 2) * S, w2 = s.W - 44 * S, h = 5 * S;
                    paint.Text(i == 0 ? L.T("Processeur") : L.T("Mémoire"), new(x, y, w2, 14 * S), 11.5f * S, ink); paint.Text(L.Percent(v), new(x, y, w2, 14 * S), 11.5f * S, ink, Align.Right, true);
                    paint.Fill(new(x, y + 15 * S, w2, h), h / 2, ink with { A = ink.A * 0.25f }); if (v > 0) paint.Fill(new(x, y + 15 * S, MathF.Max(h, w2 * v / 100), h), h / 2, ink);
                } break;
            case "minuteur": paint.Text("\uE916", icon, 22 * S, ink, Align.Center, glyph: true); TwoLines(TimerLeft is { } tl ? Countdown.Text(tl) : L.T("Minuteur"), TimerLeft is null ? L.T("Démarrer") : L.T("restant"), text, ink, TimerLeft is null ? 14 : 17); break;
            case "liquide": PaintLiquidClock(s, ink); break; case "ping": PaintPing(icon, text, ink); break; case "cours": PaintLesson(icon, text, ink); break;
            case "note": paint.Text("\uE70B", icon, 20 * S, ink, Align.Center, glyph: true); paint.Text(settings.Note.Length > 0 ? settings.Note : L.T("Écrire une note"), text, 13.5f * S, ink, Align.Left, true); break;
        }
    }
    // --- Lecteur ----------------------------------------------------------------
    double pausedAt = -1; string songKey = ""; double marqueeAt; bool marqueeOn, wasOver; Rgb tint; float pushX, pushV, tremble; double shakeClock; PointF shake; float shift;
    void UpdateTrack() {
        var read = TestTrack ?? media.Now; track = settings.Player ? read ?? track : null; if (read is null) { if (Stage.Now - trackSeen > 2) track = null; } else trackSeen = Stage.Now;
        if (track is not { Playing: false }) pausedAt = -1; else if (pausedAt < 0) pausedAt = Stage.Now;
    }
    /// Le lecteur a le droit de rester affiche quand la barre est descendue.
    bool CanStay => settings.Player && !PongOn && !InCinema && track is not null && !suspended && !native.Peeking && (Announcing || settings.PlayerStay && !(settings.PlayerFold && pausedAt >= 0 && Stage.Now - pausedAt > FoldAfter)) && (!Full || settings.PlayerFull);
    /// Quelque chose bouge alors que la barre est descendue : on dessine a pleine vitesse.
    bool Busy() => PetAlone ? ToolsBusy || panel is not null || st.Glass.Theme is > 0 and < 1 : MusicBusy || ToolsBusy || panel is not null || player.Moving || marqueeOn && player.Shape is not null || tremble > 0.02f || waves.Any || BassNow > 0.05f || voice > 0.02f || VoiceNow > 0.05f || !player.Free && (!st.Wanted && (CanStay || player.Shape is not null) || player.Out is > 0 and < 1) || st.Glass.Theme is > 0 and < 1 || player.Shape is { } s && Rect(s).Contains(Pointer);
    HitTarget Hit(PointF p) {
        if (lastE > 0.95f) return BarLayout.HitTest(layout, p); if (!player.Usable || layout.Media is not { } m) return default;
        for (int i = m.Count - 1; i >= 0; i--) if (m[i].Contains(p)) return new(HitKind.Media, i); return default;
    }
    /// Pendant un morceau, seules les basses comptent ; sinon, les sons du PC.
    bool Song => track is { Playing: true, Web: false }; bool Reacts => Song ? settings.Bass : settings.PcSound; float Power => Ringing ? 1.4f : Song ? settings.BassPower : settings.PcPower;
    float BassNow => !Reacts ? 0 : TestBass ?? (Song ? bass.Level : bass.Sound);
    float VoiceNow => !settings.Voice ? 0 : TestVoice ?? bass.Voice; float voice; double ripplePhase;
    /// Choc du lecteur contre la barre, et tremblement sur les basses.
    void ShakeBar(float dt) {
        bool animate = st.AnimSeconds > 0 && !quiet && !PetAlone; for (float t = 0; t < dt; t += 1 / 240f) { pushV += (-420 * pushX - 17 * pushV) / 240; pushX = Math.Clamp(pushX + pushV / 240, -12 * S, 12 * S); }
        if (!animate || MathF.Abs(pushX) < 0.05f && MathF.Abs(pushV) < 1) pushX = pushV = 0;
        bass.Active = InCinema || (Reacts || settings.Voice || BarsOn && Song || settings.Rim && settings.RimBeat && Song) && animate && !suspended || PetListens && !suspended; float level = animate ? BassNow : 0;
        tremble = level > tremble ? level : MathF.Max(0, tremble - dt * 5); shakeClock += dt; double c = shakeClock * 2 * Math.PI; float k = tremble * MathF.Sqrt(tremble) * Power * S;
        float from = layout.Right is { } o && player.Shape is { } ps ? (player.Free ? ps.X + ps.W / 2 : o.X + o.W / 2) : layout.Bar.X + layout.Bar.W / 2;
        if (Stage.Now - thudAt < 1.3) from = thudX; int beats = waves.Beats; waves.Step(TestHold && waves.Any && waves[0].Front > TestFront ? 0 : dt, level, MathF.Max(from, st.Win.Bounds.Width - from) / S, settings.BassMode == "vague" && animate); if (waves.Beats != beats) odd = !odd; if ((settings.BassMode != "vague" || !Reacts) && !Ringing && Stage.Now > songWave || !animate) waves.Clear();
        voice += ((animate ? VoiceNow : 0) - voice) * MathF.Min(1, dt * 9); if (voice < 0.01f && VoiceNow == 0) voice = 0; ripplePhase = (ripplePhase + dt * 7) % (2 * Math.PI); st.Glass.Ripple = (voice * settings.VoicePower * 3.2f * S, 1 / (30 * S), (float)ripplePhase);
        waveFrom = from; st.Glass.WaveFrom = from; st.Glass.WaveTop = layout.Bar.Y; for (int i = 0; i < BassWaves.Max; i++) { var w = waves[i]; st.Glass.Waves[i] = (w.Front * S, w.Lift * Power * S, BassWaves.Width * S); }
        pulse = MathF.Max(settings.BassMode == "pulsation" ? tremble * Power : 0, AlarmSwell(Stage.Now)); hop = settings.BassMode == "saut" ? tremble * Power * 9 * S : 0;
        shake = settings.BassMode != "tremblement" || k < 0.02f ? default : new((float)Math.Sin(c * 13) * 1.6f * k, -(0.6f + 0.4f * (float)Math.Sin(c * 17)) * 3.4f * k); shift = pushX;
        RectangleF M(RectangleF r) { r.Offset(shift + shake.X, shake.Y); return r; }
        if (shift != 0 || shake != default) layout = layout with { Bar = Moved(layout.Bar, shift), Start = M(layout.Start), Icons = layout.Icons.Select(M).ToArray(), More = layout.More is { } m ? M(m) : null, Search = layout.Search is { } f ? M(f) : null, Status = M(layout.Status), Tray = layout.Tray is { } y ? M(y) : null, Left = layout.Left is { } l ? Moved(l) : null };
    }
    /// Pour les essais : fige la vague quand elle a parcouru `TestFront`.
    public bool TestHold; public float TestFront = 420;
    readonly BassWaves waves = new(); float waveFrom, pulse, hop; bool odd;
    /// Hauteur dont la vague souleve ce qui se trouve en `x`.
    float Lift(float x) { float d = MathF.Abs(x - waveFrom); var r = st.Glass.Ripple; return (waves.Any ? waves.At(d / S) * Power * S : 0) + (r.Lift > 0 ? r.Lift * MathF.Sin(d * r.Freq - r.Phase) : 0); }
    /// Saut des icones : une sur deux a chaque coup.
    float IconLift(int i, float x) => (hop > 0 ? hop * (i % 2 == 0 == odd ? 1 : 0.3f) : 0) + Lift(x);
    GlassShape Swell(GlassShape g) { float e = 3 * pulse * S; return e < 0.05f ? g : new(g.X, g.Y - e, g.W, g.H + 2 * e, g.Radius + e); }
    public (float Wave, float Pulse, float Hop) BassLook => (Enumerable.Range(0, 60).Max(i => Lift(st.Win.Bounds.Width * i / 60f)), pulse, hop);
    GlassShape Moved(GlassShape g, float dx = 0) => g with { X = g.X + dx + shake.X, Y = g.Y + shake.Y };
    /// Reporte la place reelle du lecteur dans la disposition, pour le dessin et la souris.
    void PlacePlayer() {
        if (player.Shape is not { } s) { layout = layout with { Right = null, Media = null }; return; }
        if (!player.Free) { if (layout.Right is { } d) layout = layout with { Right = Moved(d), Media = BarLayout.MediaRects(Moved(d), S) }; }
        else { s = Moved(s); layout = layout with { Right = s, Media = player.Size > 0.8f ? BarLayout.MediaRects(s, S) : [Rect(s)] }; }
    }
    void PaintPlayer(GlassShape s, Track t, Color4 ink, float a, bool dark) {
        PaintBack(s, a, dark);
        if (settings.PlayerTint && cover is not null) { var o = CoverTint.Tone(tint, dark); float e = 1.5f * S; paint.Fill(RectangleF.Inflate(Rect(s), -e, -e), s.Radius - e, new(o.R, o.G, o.B, 0.5f * a)); }
        float f = player.Free ? player.Size : 1, k = s.H * 0.65f; var r = new RectangleF(s.X + Mix(11, 17, f) * S, s.Y + (s.H - k) / 2, k, k); r.Y -= Lift(r.X + k / 2); var m = BarLayout.MediaRects(s, S);
        PaintCover(r with { X = r.X + SwipeShift }, a, ink); float bar = t.Duration <= 0 ? 0 : settings.RimProgress && !quiet ? growGlyph[4] : 1; bool line = bar > 0.05f;
        float x = r.Right + 11 * S, end = Mix(s.Right - 22 * S, m[1].X - 4 * S, f), rise = Lift((x + end) / 2), mid = s.Y + s.H / 2 - rise - bar * Mix(2.5f, 5, f) * S; var box = new RectangleF(x, mid - 21 * S, MathF.Max(1, end - x), 21 * S);
        // Titre trop long : un tour a chaque nouveau morceau, et quand la souris arrive.
        bool over = hover.Kind == HitKind.Media; string key = t.Title + t.Artist; if (key != songKey || over && !wasOver) { songKey = key; marqueeAt = Stage.Now; } wasOver = over;
        float size = Mix(13, 14, f) * S, long_ = paint.Measure(t.Title, size, true), off = st.AnimSeconds <= 0 ? 0 : Marquee.Offset(Stage.Now - marqueeAt, long_, box.Width, S, out marqueeOn); if (st.AnimSeconds <= 0) marqueeOn = false; if (over && !marqueeOn && Stage.Now - marqueeAt > 8) marqueeAt = Stage.Now;
        if (box.Width < 30 * S) marqueeOn = false; else if (off <= 0) paint.Text(t.Title, box, size, ink, Align.Left, true);
        else { paint.Clip(box); float w = long_ + 8 * S; paint.Text(t.Title, box with { X = x - off, Width = w }, size, ink, Align.Left, true); paint.Text(t.Title, box with { X = x - off + long_ + Marquee.Gap * S, Width = w }, size, ink, Align.Left, true); paint.Unclip(); }
        bool seek = hover == new HitTarget(HitKind.Media, 4) && t.CanSeek; bool eq = BarsOn && box.Width > 60 * S; if (eq) PaintBars(new(box.Right - 20 * S, mid + 3 * S, 18 * S, 12 * S), ink); if (box.Width >= 30 * S) paint.Text(ShowsVolume ? VolumeText : seek ? $"{Timeline.Text(t.Now)} / {Timeline.Text(t.Duration)}" : t.Artist, box with { Y = mid, Height = 19 * S, Width = box.Width - (eq ? 25 * S : 0) }, Mix(11.5f, 12, f) * S, ink with { A = ink.A * 0.88f });
        if (line) {
            float h = (2.5f + 2 * growGlyph[4]) * S, y = s.Bottom - rise - Mix(8, 12, f) * S - h / 2, x1 = Mix(end, m[4].Right, f), w = MathF.Max(h, (x1 - x) * (float)(t.Now / t.Duration)); if (f > 0.99f) { x = m[4].X; w = MathF.Max(h, (x1 - x) * (float)(t.Now / t.Duration)); }
            paint.Fill(new(x, y, x1 - x, h), h / 2, ink with { A = ink.A * 0.28f * bar }); paint.Fill(new(x, y, w, h), h / 2, ink with { A = ink.A * bar });
        }
        float v = Math.Clamp((f - 0.6f) / 0.4f, 0, 1); if (v <= 0) return;
        void B(int i, string g, bool ok, float size) => paint.Text(g, m[i] with { Y = m[i].Y - Lift(m[i].X + m[i].Width / 2) - bar * 4 * S }, size * S * (1 + (ok ? 0.18f * growGlyph[i] : 0)), ink with { A = ink.A * v * (ok ? 1 : 0.35f) }, Align.Center, glyph: true);
        B(1, "\uF8AC", t.CanPrev, 16); B(2, t.Playing ? "\uF8AE" : "\uF5B0", true, 19); B(3, "\uF8AD", t.CanNext, 16);
    }
    void MediaClick(int i) {
        switch (i) { case 1: media.Previous(); break; case 2: media.Toggle(); break; case 3: media.Next(); break;
            default: TitleClick(); break; }
    }
    void OpenPlayerApp() {
        string name = Players.Name(lastTrack is { App.Length: > 0 } t ? t.App : "spotify"); if (apps.Entries.FirstOrDefault(e => e.AppId.Contains(name, StringComparison.OrdinalIgnoreCase) || e.Name.Contains(name, StringComparison.OrdinalIgnoreCase) || e.Name.Contains(L.T(name), StringComparison.OrdinalIgnoreCase)) is { } sp) { if (sp.Windows.Count > 0) Apps.Activate(sp.Windows[0].Handle); else apps.Launch(sp); } else if (name == "Spotify") Apps.Open("spotify:");
    }
    // --- Panneaux du widget ---------------------------------------------------
    string typed = "";
    static readonly (string Id, string Name, string Glyph)[] Kinds = [("meteo", "Météo", "\uE706"), ("horloge", "Horloge", "\uE823"), ("systeme", "Processeur et mémoire", "\uE9D9"), ("note", "Note", "\uE70B"), ("minuteur", "Minuteur", "\uE916"), ("liquide", "Horloge liquide", "\uE823"), ("ping", "Ping", "\uE701"), ("cours", "Prochain cours", "\uE7BE"), ("aucun", "Aucun", "\uE711")];
    List<Row> WidgetRows() => [new() { Header = true, Text = "Widget" }, .. Kinds.Select(k => new Row { Text = L.T(k.Name), Glyph = k.Glyph, Selected = settings.Widget == k.Id, Detail = settings.Widget == k.Id ? L.T("Choisi") : null, Click = () => PickWidget(k.Id) })];
    void PickWidget(string id) { settings.Widget = id; dirtySettings = true; Watch(st.Shown); if (id == "meteo" && settings.City is null) OpenCity(); else if (id == "note") OpenNote(); else if (id == "minuteur") OpenTimer(); else if (id == "cours" && settings.Lessons is null) OpenLessons(); else ClosePanel(); }
    float WidgetAnchor => layout.Left is { } l ? l.X + l.W / 2 : layout.Bar.X;
    void OpenCity() { typed = ""; widgets.Search(""); Ask(new("city", WidgetAnchor, 330, CityRows)); }
    void OpenNote() { typed = settings.Note; Ask(new("note", WidgetAnchor, 330, () => [new() { Header = true, Text = L.T("Ma note") }, new() { Glyph = "\uE70B", Text = L.T("Écris ici"), Input = () => typed }, new() { Glyph = "\uE73E", Text = L.T("Enregistrer"), Click = SaveNote }])); }
    void SaveNote() { settings.Note = typed.Trim(); dirtySettings = true; ClosePanel(); }
    void Ask(Panel p) { Open(p); if (TestPointer is null) Native.SetForegroundWindow(st.Win.Handle); }
    List<Row> CityRows() => [new() { Header = true, Text = L.T("Ma ville") }, new() { Glyph = "\uE721", Text = L.T("Tape le nom de ta ville"), Input = () => typed },
        .. widgets.Found.Select(c => new Row { Text = c.Name, Detail = c.Region, Glyph = "\uE707", Click = () => PickCity(c) }), .. widgets.SearchState is { Length: > 0 } s ? new Row[] { new() { Text = L.T(s), Glyph = "\uE946" } } : []];
    void PickCity(City c) { settings.City = c; widgets.City = c; dirtySettings = true; ClosePanel(); }
    List<Row> WeatherRows() {
        var rows = new List<Row>(); if (settings.City is { } c && widgets.Weather is { } w) {
            rows.Add(new() { Header = true, Text = c.Name, Detail = L.T("{0}°, ressenti {1}°", w.Temp, w.Feels) });
            foreach (var d in w.Days) { var x = Weather.Describe(d.Code); string n = d.Date.ToString("dddd", L.Culture); rows.Add(new() { Emoji = x.Icon, Text = d.Date == DateOnly.FromDateTime(DateTime.Now) ? L.T("Aujourd'hui") : char.ToUpper(n[0]) + n[1..], Detail = $"{L.T(x.Text)}   {d.Min}° / {d.Max}°" }); }
        } else rows.Add(new() { Header = true, Text = settings.City?.Name ?? L.T("Météo"), Detail = L.T("Pas encore reçue") });
        rows.Add(new() { Text = L.T("Changer de ville"), Glyph = "\uE707", Click = OpenCity }); rows.Add(new() { Text = L.T("Changer de widget"), Glyph = "\uE8AB", Click = () => Open(new("widget", WidgetAnchor, 300, WidgetRows)) }); return rows;
    }
    void Typed(char ch) {
        if (panel is null || closing || !panel.Rows.Any(r => r.Input is not null)) return;
        if (ch == 27) { ClosePanel(); return; }
        if (ch == 13) { if (VoiceEnter()) return; if (panel.Id == "search") StartPick(); else if (panel.Id == "note") SaveNote(); else if (widgets.Found.Count > 0) PickCity(widgets.Found[0]); return; }
        if (ch == 8) { if (typed.Length > 0) typed = typed[..^(typed.Length > 1 && char.IsLowSurrogate(typed[^1]) ? 2 : 1)]; } else if (!char.IsControl(ch) && typed.Length < 80) typed += ch; else return;
        if (panel.Id == "city") widgets.Search(typed); else if (panel.Id == "search") { pick = 0; panel.Update(); }
    }
    void InstallUpdate() { SaveIfNeeded(true); if (updates.Install()) st.Quit(); }
    void PaintStatus(RectangleF r, Color4 ink) {
        var plain = ink; var s = sys.Now; float w = 35 * S, x = r.X + 8 * S;
        void G(string g) { paint.Text(g, new(x, r.Y - Lift(x + w / 2), w, r.Height), 23 * S, ink, Align.Center, glyph: true); x += w; }
        G(SpeakerGlyph(s)); G(NetGlyph(s)); if (s.HasBattery || battery.Low) { bool alarm = battery.Low; if (alarm) ink = AlarmInk(ink); G(BatteryGlyph(alarm ? s with { Battery = batteryLevel, Charging = false } : s)); }
        var alarmInk = ink; ink = plain; var t = DateTime.Now; var clock = new RectangleF(r.Right - 80 * S, r.Y -= Lift(r.Right - 40 * S), 72 * S, r.Height);
        paint.Text(t.ToShortTimeString(), clock with { Y = r.Y + r.Height / 2 - 20 * S, Height = 20 * S }, 14 * S, ink, Align.Right, true);
        bool tell = battery.Low; paint.Text(tell ? L.Percent(batteryLevel) : t.ToString(L.English ? "MMM d" : "d MMM", L.Culture), clock with { Y = r.Y + r.Height / 2, Height = 18 * S }, (tell ? 13 : 11.5f) * S, tell ? alarmInk : ink with { A = ink.A * 0.88f }, Align.Right, tell);
    }
    static string SpeakerGlyph(Snapshot s) => s.Muted || !s.HasAudio ? "\uE74F" : s.Volume < 0.01f ? "\uE992" : s.Volume < 0.34f ? "\uE993" : s.Volume < 0.67f ? "\uE994" : "\uE995";
    static string NetGlyph(Snapshot s) => s.Network is null ? "\uEB5E" : !s.Wifi ? "\uE839" : s.Bars switch { <= 1 => "\uE872", 2 => "\uE873", 3 => "\uE874", _ => "\uE701" };
    static string BatteryGlyph(Snapshot s) { int i = Math.Clamp((int)MathF.Round(s.Battery / 10f), 0, 10); return s.Charging ? (i == 10 ? "\uEA93" : i == 9 ? "\uE83E" : ((char)(0xE85A + i)).ToString()) : i == 10 ? "\uE83F" : ((char)(0xE850 + i)).ToString(); }
    IEnumerable<(int I, Row Row, RectangleF R)> RowRects() {
        if (panel is null) yield break; float y = panelShape.Y + (Panel.Pad - panel.Scroll) * S;
        for (int i = 0; i < panel.Rows.Count; i++) { var r = panel.Rows[i]; yield return (i, r, new(panelShape.X + Panel.Pad * S, y, panelShape.W - 2 * Panel.Pad * S, r.Height * S)); y += r.Height * S; }
    }
    RectangleF Viewport => RectangleF.Inflate(Rect(panelShape), -2 * S, -Panel.Pad * S);
    int RowAt(PointF p) { if (!Viewport.Contains(p)) return -1; foreach (var (i, _, r) in RowRects()) if (r.Contains(p)) return i; return -1; }
    RectangleF SliderTrack(RectangleF r) => new(r.X + 48 * S, r.Y, r.Width - 48 * S - 58 * S, r.Height);
    void PaintPanel(bool dark, Color4 ink, Color4 soft) {
        Backdrop(panelShape, dark, Math.Clamp(open * 1.5f, 0, 1)); float a = Math.Clamp((open - 0.6f) / 0.4f, 0, 1); if (a <= 0) return;
        ink.A *= a; soft.A *= a; paint.Clip(Viewport);
        int tiles = 0; foreach (var (i, row, r) in RowRects()) {
            if (row.Tiles is { } tl) { PaintTiles(tl, r, tiles, a, ink); tiles += tl.Count; continue; }
            if (r.Bottom < Viewport.Top || r.Top > Viewport.Bottom) continue;
            if (row.Draw is { } draw) { draw(r, a, ink); continue; } if (row.Files is { } files) { PaintFiles(files, r, a, ink); continue; }
            if (row.Art) { PaintArt(row, r, a, ink, soft); continue; } if (row.Thumbs is not null) { PaintThumbs(row, r, a, ink, soft); continue; } if (row.Cells is not null) { PaintCells(row, r, a, ink); continue; }
            if (row.Hot) paint.Fill(r, 12 * S, ink with { A = 0.16f * a });
            if (i == hoverRow && panel!.Id != "search" && (row.Click is not null || row.Get is not null)) paint.Fill(r, 12 * S, ink with { A = 0.12f * a });
            var left = new RectangleF(r.X, r.Y, 44 * S, r.Height);
            if (row.Emoji is not null) paint.Emoji(row.Emoji, left, 18 * S, a); else if (row.IconId is not null) { float s = 22 * S; DrawIcon(row.IconId, row.Text, new(left.X + (left.Width - s) / 2, r.Y + (r.Height - s) / 2, s, s), a, ink); }
            else if (row.Glyph is not null) paint.Text(row.Glyph, left, 16 * S, ink, Align.Center, glyph: true);
            if (row.Input is { } input) {
                paint.Fill(new(r.X + 44 * S, r.Y + 3 * S, r.Width - 48 * S, r.Height - 6 * S), 10 * S, ink with { A = 0.14f * a }); string v = input(); var box = new RectangleF(r.X + 54 * S, r.Y, r.Width - 68 * S, r.Height);
                paint.Text(v.Length > 0 ? v : row.Text, box, 14 * S, v.Length > 0 ? ink : soft, v.Length > 0 && paint.Measure(v, 14 * S) > box.Width ? Align.Right : Align.Left);
                if (Stage.Now % 1 < 0.55) paint.Fill(new(MathF.Min(box.X + (v.Length > 0 ? paint.Measure(v, 14 * S) : 0) + S, box.Right), r.Y + 11 * S, 1.5f * S, r.Height - 22 * S), 0, ink); continue;
            }
            if (row.Get is { } get) {
                var t = SliderTrack(r); float h = 6 * S, v = Math.Clamp(get(), 0, 1), y = r.Y + (r.Height - h) / 2, k = 16 * S;
                paint.Fill(new(t.X, y, t.Width, h), h / 2, ink with { A = 0.25f * a }); paint.Fill(new(t.X, y, t.Width * v, h), h / 2, ink);
                paint.Fill(new(t.X + t.Width * v - k / 2, r.Y + (r.Height - k) / 2, k, k), k / 2, ink);
                paint.Text(row.Value?.Invoke() ?? $"{v * 100:F0}", new(t.Right + 8 * S, r.Y, 46 * S, r.Height), 12.5f * S, soft, Align.Center); continue;
            }
            float tx = row.Header ? 12 * S : 48 * S; float dw = row.Detail is null ? 0 : MathF.Min(paint.Measure(row.Detail, 12.5f * S) + 12 * S, r.Width * 0.5f);
            paint.Text(row.Text, new(r.X + tx, r.Y, r.Width - tx - dw - 8 * S, r.Height), (row.Header ? 19 : 14) * S, ink, Align.Left, row.Header || row.Selected);
            if (row.Detail is not null) paint.Text(row.Detail, new(r.Right - dw - 8 * S, r.Y, dw, r.Height), 12.5f * S, soft, Align.Right);
        }
        paint.Unclip();
    }
    public bool IconsReady => icons.Count > 0 && icons.Values.All(b => b is not null);
    public PointF RowCenter(int i, float fx) { var r = RowRects().First(x => x.I == i).R; return panel!.Rows[i].Get is null ? new(r.X + r.Width * fx, r.Y + r.Height / 2) : new(SliderTrack(r).X + SliderTrack(r).Width * fx, r.Y + r.Height / 2); }
    public void CloseNow() { panel = null; closing = false; open = 0; }
    /// Au demarrage du PC, Windows n'a pas toujours l'icone tout de suite : elle est redemandee apres 5, 20, 60 et 180 secondes.
    readonly Dictionary<string, (int Tries, double At)> lacking = new(StringComparer.OrdinalIgnoreCase); static readonly double[] Waits = [5, 20, 60, 180];
    void Lacks(string id) { int n = lacking.TryGetValue(id, out var l) ? l.Tries : 0; lacking[id] = (n + 1, n < Waits.Length ? Stage.Now + Waits[n] : double.MaxValue); }
    void StepIcons() {
        if (lacking.Count == 0) return; double now = Stage.Now; bool any = false;
        foreach (var (id, l) in lacking.ToList()) { if (icons.GetValueOrDefault(id) is not null) { lacking.Remove(id); continue; } if (now < l.At) continue; lacking[id] = (l.Tries, double.MaxValue); icons.Remove(id); any = true; }
        if (any) LoadIcons();
    }
    void LoadIcons() {
        int px = BarLayout.MaxIcon * S * 1.15f <= 128 ? 128 : 256; if (px != iconPx) { foreach (var b in icons.Values) b?.Dispose(); icons.Clear(); iconPx = px; }
        var todo = apps.Entries.Where(e => icons.TryAdd(e.AppId, null)).ToList(); if (todo.Count == 0) return; var what = todo.Select(e => (e, apps.LaunchOf(e))).ToList();
        // L'Explorateur peut etre lent : la barre s'affiche sans attendre les icones.
        var t = new Thread(() => { foreach (var (e, launch) in what) try { if (Apps.Icon(e, launch, px) is { } data) st.Post(() => { if (iconPx == px && icons.GetValueOrDefault(e.AppId) is null) icons[e.AppId] = paint.Bitmap(data, px); }); else st.Post(() => Lacks(e.AppId)); } catch (Exception x) { Console.Error.WriteLine($"icone {e.Name} : {x.Message}"); } }) { IsBackground = true };
        t.SetApartmentState(ApartmentState.STA); t.Start();
    }

    // --- Souris -------------------------------------------------------------
    nint? OnMessage(uint m, nint w, nint l) {
        if (m == 0x16 && w != 0) { SaveIfNeeded(true); games.Save(); SaveTrophies(); SaveSongs(); return 0; } // la session se ferme
        if (m == 0x113 && w == Stage.NestedTimer) { st.Tick(); return 0; }
        if (m == ShellHook) { OnShell(w, l); return 0; }
        if (m == NativeTaskbar.TaskbarCreated) { if (replace) { native.OnExplorerRestart(); room.Again(true); } return 0; }
        var p = new PointF((short)(l & 0xFFFF), (short)(l >> 16 & 0xFFFF));
        switch (m) {
            case 0x21: return 3; // clic sans prendre le focus
            case 0x20: Native.SetCursor(Native.LoadCursorW(0, gripping || panel is null && hover.Kind == HitKind.Grip ? 32644 : 32512)); return 1;
            case 0x31D: clips.Changed(); return 0;
            case 0x312: OnHotKey((int)w); return 0;
            case 0x100 when SearchKey((int)w): return 0;
            case 0x102: Typed((char)w); return 0;
            case 0x201: Down(p); return 0;
            case 0x202: Up(p); return 0;
            case 0x205: Right(p); return 0;
            case 0x208: Middle(p); return 0;
            case 0x20A: Wheel((short)(w >> 16) / 120f); return 0;
            case 0x10: st.Quit(); return 0;
            case 0x215: dragRow = -1; gripping = swiping = false; seekTo = null; pressApp = dragApp = null; ToolsLost(); if (grabbing) EndGrab(Pointer); return 0; // souris reprise par Windows (verrouillage, UAC)
            case 0x2B1: if (w is 7 or 8) { locked = w == 7; Suspend(); } return 0;
            case 0x218 when w == 0x8013: dark = System.Runtime.InteropServices.Marshal.ReadInt32(l, 20) == 0; Suspend(); return 1;
            case 0x7E or 0x2E0: st.Post(st.Rebuild); return 0;
            case 0x218 when w is 0x7 or 0x12: st.Post(st.Rebuild); return 1;
        }
        return null;
    }
    void Down(PointF p) {
        if (ToolsDown(p)) return; peekMute = true; bool onPanel = panel is not null && Rect(panelShape).Contains(p);
        if (!onPanel && Hit(p) is { Kind: HitKind.App } ap) { pressApp = apps.Entries[ap.Index].AppId; pressAt = p; Native.SetCapture(st.Win.Handle); return; }
        if (!onPanel && Hit(p) is { Kind: HitKind.Media, Index: 0 }) { if (ShiftDown) StartSwipe(p); else StartGrab(p); return; }
        if ((panel is null || !Rect(panelShape).Contains(p)) && Hit(p).Kind == HitKind.Grip) {
            // Double-clic sur un bord : retour a la largeur automatique.
            if (Stage.Now - gripTime < 0.4) { settings.Width = 0; dirtySettings = true; gripTime = 0; return; }
            gripTime = Stage.Now; gripFrom = p.X; gripOff = (p.X < layout.Bar.X + layout.Bar.W / 2 ? layout.Bar.X : layout.Bar.Right) - p.X; gripping = true; Native.SetCapture(st.Win.Handle); ClosePanel(); return;
        }
        if (panel is null || !Rect(panelShape).Contains(p)) return; int i = RowAt(p); if (i < 0 || panel.Rows[i].Get is null) return;
        if (panel.Rows[i].GlyphClick is not null && p.X < panelShape.X + (Panel.Pad + 40) * S) return;
        dragRow = i; Native.SetCapture(st.Win.Handle); Drag(p);
    }
    void Drag(PointF p) { if (panel is null || dragRow >= panel.Rows.Count) return; var t = SliderTrack(RowRects().First(x => x.I == dragRow).R); panel.Rows[dragRow].Set?.Invoke(Math.Clamp((p.X - t.X) / t.Width, 0, 1)); }
    void Up(PointF p) {
        if (ToolsUp(p)) return; if (gripping) { EndGrip(); return; }
        if (EndSwipe(p) || EndGrab(p) || EndAppDrag()) return;
        if (dragRow >= 0) { if (panel is not null && dragRow < panel.Rows.Count) panel.Rows[dragRow].Done?.Invoke(); dragRow = -1; Native.ReleaseCapture(); return; }
        if (panel is not null && Rect(panelShape).Contains(p)) { if (closing || ClickTile(p, false)) return; int i = RowAt(p); if (i >= 0) { var r = panel.Rows[i]; if (ClickParts(r, RowRects().First(x => x.I == i).R, p)) return; if (r.Get is not null) r.GlyphClick?.Invoke(); else r.Click?.Invoke(); } return; }
        var h = Hit(p); string? was = closing ? null : panel?.Id; ClosePanel();
        switch (h.Kind) {
            case HitKind.Start: Real("demarrer", () => Desktop.OpenStart(st.Win.Handle)); break;
            case HitKind.App: var e = apps.Entries[h.Index]; if (ModifiedClick(e)) break; if (apps.Click(e) == ClickResult.ShowList && was != "w" + e.AppId) Open(new("w" + e.AppId, Center(h), 340, () => WindowRows(e.AppId))); break;
            case HitKind.More when was != "more": Open(new("more", Center(h), 340, MoreRows)); break;
            case HitKind.Media: if (h.Index == 4) { if (track is { CanSeek: true } t && layout.Media is { } mr) media.Seek(Math.Clamp((p.X - mr[4].X) / mr[4].Width, 0, 1) * t.Duration); } else if (h.Index == 0 && layout.Right is { } pr && p.X < pr.X + pr.H) { if (was != "big") OpenBig(); } else MediaClick(h.Index); break;
            case HitKind.Widget when was is not ("weather" or "widget" or "city" or "note" or "timer" or "lessons"):
                if (settings.Widget == "meteo") { if (settings.City is null) OpenCity(); else Open(new("weather", WidgetAnchor, 360, WeatherRows)); } else if (settings.Widget == "note") OpenNote(); else if (settings.Widget == "minuteur") OpenTimer(); else if (settings.Widget == "cours") OpenLessons(); else Open(new("widget", WidgetAnchor, 300, WidgetRows)); break;
            case HitKind.Search when was != "search": OpenSearch(); break;
            case HitKind.Tray when was != "tray": OpenTray(); break;
            case HitKind.Status when OnClock(p): if (was != "calendar") OpenCalendar(); break;
            case HitKind.Status when was != "control": Open(new("control", Center(h), 360, ControlRows)); break;
        }
    }
    void Right(PointF p) {
        if (OrbRight(p) || NoteRight(p)) return;
        if (panel is not null && Rect(panelShape).Contains(p)) {
            if (ClickTile(p, true) || ToolsRight(p)) return;
            if (panel.Id == "more" && RowAt(p) is var i and >= 0 && panel.Rows[i].IconId is { } app) OpenAppMenu(app, panel.Anchor);
            return;
        }
        if (PetRight(p)) return; var h = Hit(p);
        if (h.Kind == HitKind.App) { OpenAppMenu(apps.Entries[h.Index].AppId, Center(h)); }
        else if (h.Kind == HitKind.Widget) Open(new("widget", WidgetAnchor, 300, WidgetRows));
        else if (h.Kind == HitKind.Media && layout.Right is { } pl) Open(new("player", pl.X + pl.W / 2, 340, PlayerRows));
        else if (h.Kind == HitKind.Start) Open(new("menu", Center(h), 310, MainMenu));
        else if (h.Kind == HitKind.Status || h.Kind == HitKind.None && layout.Bar.Contains(p.X, p.Y)) Open(new("quick", h.Kind == HitKind.Status ? Center(h) : p.X, 310, QuickRows));
    }
    void Wheel(float n) { if (panel is { Id: "calendar" }) { month += n > 0 ? -1 : 1; panel.Update(); } else if (panel is not null) { panel.Scroll -= n * 60; panel.Update(); } else if (hover.Kind == HitKind.Media) { if (settings.PlayerWheel && PlayerSound is { } ps) PlayerVolume(ps.Volume + n * 0.04f); } else if (hover.Kind == HitKind.Status) sys.SetVolume(sys.Now.Volume + n * 0.02f); }
    float Center(HitTarget h) => CellOf(h) is { } c ? c.X + (h.Kind == HitKind.App ? layout.Cell : c.Width) / 2 : layout.Bar.X;
    internal void Open(Panel p) { panel = p; open = 0; closing = false; dragRow = -1; panelTick = Stage.Now; }
    void ClosePanel() { if (panel is not null) closing = true; }

    // --- Contenu des panneaux -------------------------------------------------
    AppEntry? Find(string id) => apps.Entries.FirstOrDefault(e => e.AppId.Equals(id, StringComparison.OrdinalIgnoreCase));
    Action Then(Action a) => () => { ClosePanel(); a(); };
    List<Row> WindowRows(string id) => Find(id) is { } e ? e.Windows.Select(w => new Row { Text = w.Title, IconId = id, Selected = w.Active, Click = Then(() => Apps.Activate(w.Handle)) }).ToList() : [];
    List<Row> MoreRows() => apps.Entries.Skip(layout.Icons.Count).Select(e => new Row { Text = e.Name, IconId = e.AppId, Detail = e.Windows.Count > 1 ? L.T("{0} fenêtres", e.Windows.Count) : null, Selected = e.Windows.Any(w => w.Active),
        Click = () => { ClosePanel(); if (apps.Click(e) == ClickResult.ShowList) Open(new("w" + e.AppId, panel?.Anchor ?? layout.Bar.X, 340, () => WindowRows(e.AppId))); } }).ToList();
    List<Row> AppMenu(string id) {
        if (Find(id) is not { } e) return [];
        var rows = new List<Row> { new() { Text = e.Windows.Count > 0 ? L.T("Nouvelle fenêtre") : L.T("Ouvrir"), Glyph = "\uE8A7", Click = Then(() => apps.Launch(e)) },
            new() { Text = e.Pinned ? L.T("Désépingler") : L.T("Épingler"), Glyph = e.Pinned ? "\uE77A" : "\uE718", Click = Then(() => { apps.TogglePin(e); settings.Pinned = apps.Pinned; dirtySettings = true; }) } };
        if (e.Windows.Count > 0) rows.Add(new() { Text = e.Windows.Count > 1 ? L.T("Fermer les {0} fenêtres", e.Windows.Count) : L.T("Fermer"), Glyph = "\uE8BB", Click = Then(() => Apps.Close(e)) }); rows.AddRange(MoreAppRows(e)); rows.AddRange(SystemAppRows(e));
        return rows;
    }
    List<Row> MainMenu() => [
        .. updates.Ready is { } up ? new Row[] { new() { Text = L.T("Installer la version {0}", up.Version), Glyph = "\uE896", Click = Then(InstallUpdate) } } : [],
        new() { Text = L.T("Rechercher une appli"), Glyph = "\uE721", Click = OpenSearch }, PowerRow(), Sub(L.T("Bureau et fenêtres"), "\uE7F4", null, "desktop", DesktopRows), Sub("Windows", "\uE770", null, "windows", WindowsRows), .. settings.Clipboard ? new Row[] { new() { Text = L.T("Presse-papiers"), Glyph = "\uE77F", Click = OpenClips } } : [],
        Sub(L.T("Outils"), "\uE90F", null, "tools", ToolRows), Sub(L.T("Jeux"), "\uE7FC", null, "play", PlayRows),
        new() { Text = L.T("Personnalisation"), Glyph = "\uE771", Click = () => Open(new("custom", panel!.Anchor, 360, CustomRows)) }, new() { Text = L.T("Réglages"), Glyph = "\uE713", Click = () => Open(new("settings", panel!.Anchor, 360, SettingsRows)) },
        new() { Text = L.T("Quitter Liquid Windows"), Glyph = "\uE711", Click = AskQuit }];
    Action Peek => Then(() => { native.ShowFor(TimeSpan.FromSeconds(15)); edge.Enabled = false; });
    List<Row> ControlRows() {
        var s = sys.Now; var t = DateTime.Now; var rows = new List<Row> { new() { Header = true, Text = L.Day(t), Detail = t.ToShortTimeString() } };
        if (s.HasAudio) rows.Add(new() { Glyph = SpeakerGlyph(s), GlyphClick = sys.ToggleMute, Get = () => sys.Now.Muted ? 0 : sys.Now.Volume, Set = sys.SetVolume });
        if (s.HasAudio) rows.Add(Sub(L.T("Son"), "\uE7F5", L.T("Sortie, applis"), "sound", SoundRows, 360));
        if (s.HasBrightness) rows.Add(new() { Glyph = "\uE706", Get = () => sys.Now.Brightness / 100f, Set = sys.SetBrightness });
        rows.Add(new() { Text = s.Network ?? L.T("Non connecté"), Detail = s.Network is null ? null : s.Wifi ? "Wi-Fi" : L.T("Réseau"), Glyph = NetGlyph(s), Click = () => Open(new("net", panel?.Anchor ?? layout.Bar.X, 340, NetRows)) });
        if (s.HasBattery) rows.Add(new() { Text = L.T("Batterie {0}", L.Percent(s.Battery)), Detail = s.Charging ? L.T("Sur secteur") : null, Glyph = BatteryGlyph(s) });
        rows.Add(CalmRow()); rows.Add(PowerRow()); return rows;
    }
    static void OpenUri(string u) => Apps.Open(u);
    Row Toggle(string text, string glyph, Func<bool> get, Action<bool> set) => new() { Text = text, Glyph = glyph, Detail = get() ? L.T("Oui") : L.T("Non"), Click = () => { set(!get()); dirtySettings = true; Watch(st.Shown); panel?.Update(); } };
    Row Go(string text, string glyph, string? detail, string id, Func<List<Row>> rows) => new() { Text = text, Glyph = glyph, Detail = detail, Click = () => Open(new(id, panel!.Anchor, 340, rows)) };
    static readonly (string Id, string Name, string Glyph)[] Stretches = [("titres", "Titres des fenêtres", "\uE8A4"), ("taille", "Tout grossit", "\uE740"), ("classique", "Classique, applis à gauche", "\uE8E4")];
    List<Row> StretchRows() => [new() { Header = true, Text = L.T("Barre étirée") }, .. Stretches.Select(k => new Row { Text = L.T(k.Name), Glyph = k.Glyph, Selected = settings.Stretch == k.Id, Detail = settings.Stretch == k.Id ? L.T("Choisi") : null, Click = () => { settings.Stretch = k.Id; dirtySettings = true; panel?.Update(); } }),
        new() { Text = L.T("Largeur"), Detail = settings.Width > 0 ? L.T("Remettre en auto") : L.T("Auto : tire un bord"), Glyph = "\uE76F", Click = () => { settings.Width = 0; dirtySettings = true; panel?.Update(); } }];
    List<Row> PlayerRows() => [new() { Header = true, Text = L.T("Lecteur de musique") },
        Toggle(L.T("Afficher le lecteur"), "\uE8D6", () => settings.Player, v => settings.Player = v), CinemaRow(), SaverRow(), Toggle(L.T("Toujours affiché"), "\uE718", () => settings.PlayerStay, v => settings.PlayerStay = v),
        new() { Text = L.T("Coin"), Glyph = "\uE8AB", Detail = settings.PlayerPlaced ? L.T("Remettre") : settings.PlayerLeft ? L.T("Gauche") : L.T("Droite"), Click = () => { settings.PlayerLeft = !settings.PlayerLeft; settings.PlayerPlaced = false; dirtySettings = true; panel?.Update(); } },
        Toggle(L.T("Rejoint la barre"), "\uE74B", () => settings.PlayerJoin, v => settings.PlayerJoin = v), Toggle(L.T("Rester en plein écran"), "\uE740", () => settings.PlayerFull, v => settings.PlayerFull = v),
        Toggle(L.T("Mini-format au repos"), "\uE73F", () => settings.PlayerMini, v => settings.PlayerMini = v), Toggle(L.T("Effet de rebond"), "\uE945", () => settings.PlayerBounce, v => settings.PlayerBounce = v),
        Toggle(L.T("Se cacher en pause"), "\uE769", () => settings.PlayerFold, v => settings.PlayerFold = v), .. MusicRows()];
    static readonly (string Id, string Name, string Glyph)[] BassModes = [("vague", "Vague", "\uE945"), ("pulsation", "Pulsation", "\uE95E"), ("saut", "Saut des icônes", "\uE74A"), ("tremblement", "Tremblement", "\uE877")];
    internal List<Row> BassRows() {
        Row Mode(string id, string name, string glyph) { bool now = settings.BassMode == id; return new() { Text = name, Glyph = glyph, Selected = now, Detail = now ? L.T("Choisi") : null, Click = () => { settings.BassMode = id; dirtySettings = true; panel?.Update(); } }; }
        Row Force(Func<float> get, Action<float> set) => new() { Glyph = "", Get = () => (get() - 0.2f) / 1.8f, Set = v => { set(MathF.Round((0.2f + v * 1.8f) * 20) / 20); dirtySettings = true; }, Value = () => L.Percent(get() * 100) };
        List<Row> rows = [new() { Header = true, Text = L.T("Effets du son") }, .. BassModes.Select(k => Mode(k.Id, L.T(k.Name), k.Glyph))];
        rows.Add(Toggle(L.T("Basses de la musique"), "\uE8D6", () => settings.Bass, v => settings.Bass = v)); if (settings.Bass) rows.Add(Force(() => settings.BassPower, v => settings.BassPower = v));
        rows.Add(Toggle(L.T("Sons du PC"), "\uE977", () => settings.PcSound, v => settings.PcSound = v)); if (settings.PcSound) rows.Add(Force(() => settings.PcPower, v => settings.PcPower = v));
        rows.Add(Toggle(L.T("Voix et mélodie"), "\uE720", () => settings.Voice, v => settings.Voice = v)); if (settings.Voice) rows.Add(Force(() => settings.VoicePower, v => settings.VoicePower = v));
        return rows;
    }
    List<Row> CustomRows() {
        Row Slide(string glyph, float min, float max, Func<float> get, Action<float> set) => new() { Glyph = glyph, Get = () => (get() - min) / (max - min), Set = v => { set(min + v * (max - min)); settings.Clamp(); ApplyLook(); dirtySettings = true; }, Value = () => L.Percent(get() * 100) };
        return [new() { Header = true, Text = L.T("Personnalisation") }, new() { Text = L.T("Partager mon style"), Glyph = "\uE72D", Click = OpenShare },
            Go(L.T("Thème"), "\uE771", L.T(Themes.All.First(t => t.Id == settings.Theme).Name), "theme", ThemeRows), .. CompanionRows(), Go(L.T("Applis"), "\uE71D", null, "apps", AppRows),
            new() { Text = L.T("Taille"), Glyph = "\uE740" }, Slide("", 0.8f, 1.3f, () => settings.Size, v => settings.Size = MathF.Round(v * 20) / 20),
            new() { Text = L.T("Déformation du verre"), Glyph = "\uE790" }, Slide("", 0, 2, () => settings.Strength, v => settings.Strength = MathF.Round(v * 20) / 20),
            new() { Text = L.T("Flou"), Glyph = "\uE7B3" }, Slide("", 0, 3, () => settings.Blur, v => settings.Blur = MathF.Round(v * 20) / 20),
            new() { Text = L.T("Lisibilité"), Glyph = "\uE706" }, Slide("", 0, 1, () => settings.Contrast, v => settings.Contrast = MathF.Round(v * 20) / 20), .. AssistRows(),
            Go(L.T("Barre étirée"), "\uE76F", L.T(Stretches.First(k => k.Id == settings.Stretch).Name).Split(',')[0], "stretch", StretchRows),
            Go("Widget", "\uE8AB", L.T(Kinds.First(k => k.Id == settings.Widget).Name), "widget", WidgetRows),
            Go(L.T("Lecteur de musique"), "\uE8D6", settings.Player ? L.T("Oui") : L.T("Non"), "player", PlayerRows),
            Toggle(L.T("Flèche des applis en arrière-plan"), "\uE70E", () => settings.Tray, v => settings.Tray = v),
            Go(L.T("Effets du son"), "\uE995", settings.Bass || settings.PcSound ? L.T(BassModes.First(k => k.Id == settings.BassMode).Name) : settings.Voice ? L.T("Voix") : L.T("Aucun"), "bass", BassRows)];
    }
    List<Row> LangRows() => [new() { Header = true, Text = "Langue / Language" }, .. L.All.Select(k => new Row { Text = L.T(k.Name), Glyph = k.Id == "auto" ? "\uE895" : "\uE774", Selected = settings.Language == k.Id, Detail = settings.Language == k.Id ? L.T("Choisi") : null, Click = () => { settings.Language = k.Id; L.Set(k.Id); dirtySettings = true; panel?.Update(); st.Refresh(0.5); } })];
    Row AlwaysRow() => Toggle(L.T("Barre toujours visible"), "\uE718", () => settings.AlwaysShow, v => settings.AlwaysShow = v);
    List<Row> SettingsRows() => [new() { Header = true, Text = L.T("Réglages") }, AlwaysRow(), .. settings.AlwaysShow ? new[] { Toggle(L.T("Fenêtres au-dessus de la barre"), "\uE737", () => settings.LeaveRoom, v => settings.LeaveRoom = v) } : [],
        Go(L.T("Personnalisation"), "\uE771", null, "custom", CustomRows), VoiceRow(), Go(L.T("Notifications"), "\uEA8F", settings.Notices ? L.T("Oui") : L.T("Non"), "notices", NoticeRows), Toggle(L.T("Mises à jour automatiques"), "\uE777", () => settings.AutoUpdate, v => settings.AutoUpdate = v),
        RecordRow(), Toggle(L.T("Mode jeu en plein écran"), "\uE7FC", () => settings.GameMode, v => settings.GameMode = v), .. BatteryRows(), Toggle(L.T("Historique du presse-papiers"), "\uE77F", () => settings.Clipboard, v => { settings.Clipboard = v; clips.Watch(v); }),
        Go("Langue / Language", "\uE774", L.T(L.All.First(k => k.Id == settings.Language).Name), "lang", LangRows),
        new() { Text = $"Version {updates.Version}", Detail = updates.Status, Glyph = "\uE946", Click = () => _ = updates.Check() },
        new() { Text = L.T("Lancer au démarrage"), Detail = settings.Autostart ? L.T("Oui") : L.T("Non"), Glyph = "\uE7E8", Click = () => { try { Autostart.Set(!settings.Autostart); settings.Autostart = !settings.Autostart; } catch (Exception e) { Console.Error.WriteLine($"demarrage automatique : {e.Message}"); } dirtySettings = true; panel?.Update(); } }];
    void SaveIfNeeded(bool now) { if (!dirtySettings || !now && Stage.Now < nextSave) return; nextSave = Stage.Now + 1; Stage.Mark = "reglages"; try { settings.Save(settingsPath); dirtySettings = false; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Console.Error.WriteLine($"reglages non enregistres, nouvel essai : {e.Message}"); } LoadIcons(); }
    public void Dispose() { CloseTools(); cinema?.Close(); for (int i = 0; i < 100 && InCinema; i++) Thread.Sleep(10); if (sleep.Cancel() is { } v && sleepKey is { } k) Mixer.Set(k, v, null); SaveSongs(); oldCover?.Dispose(); back?.Dispose(); clips.Watch(false); previews.Dispose(); SaveIfNeeded(true); foreach (var b in icons.Values) b?.Dispose(); foreach (var b in trayIcons.Values) b?.Dispose(); cover?.Dispose(); bass.Dispose(); room.Dispose(); edge.Dispose(); paint.Dispose(); }
}
