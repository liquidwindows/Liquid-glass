using LiquidWindows.Core;
using LiquidWindows.Glass;
using LiquidWindows.Shell;
using LiquidWindows.SystemState;
using Vortice.Direct2D1;
using Color4 = LiquidWindows.Ui.Ink;

namespace LiquidWindows.Ui;

sealed class BarUi : IDisposable {
    const float Merge = 24, PanelGap = 15;
    readonly Stage st; readonly Apps apps; readonly Settings settings; readonly string settingsPath; readonly NativeTaskbar native; readonly SystemMonitor sys; readonly EdgeTrigger edge;
    readonly Painter paint; readonly Visibility visibility = new(); readonly bool replace;
    readonly Dictionary<string, ID2D1Bitmap?> icons = new(StringComparer.OrdinalIgnoreCase); int iconPx;
    LayoutResult layout = null!; Panel? panel; float open; bool closing; double panelTick, hoverSince; HitTarget hover; int hoverRow = -1, dragRow = -1; bool downOutside = true;
    float lensX, lensV, lensAmount; float[] grow = []; GlassShape panelShape; bool edgeTouched, dirtySettings; double nextSave;
    /// Position imposee de la souris, pour les essais.
    public PointF? TestPointer { get => st.TestPointer; set => st.TestPointer = value; }
    public Panel? OpenPanel => panel; public LayoutResult Layout => layout; public IReadOnlyList<AppEntry> Entries => apps.Entries; public bool Peeking => native.Peeking;
    float S => st.Scale * settings.Size;

    public BarUi(Stage stage, Apps a, Settings s, string path, NativeTaskbar n, SystemMonitor m, bool replaceTaskbar) {
        st = stage; apps = a; settings = s; settingsPath = path; native = n; sys = m; replace = replaceTaskbar; paint = new(st.Dev); edge = new(st.Screen);
        st.Build = Build; st.Paint = Paint; st.Message = OnMessage; st.Second += OnSecond; st.WindowChanged += OnWindow; st.Hidden += OnHidden; st.BeforeFrame = Decide;
        edge.Touched += () => { if (TestPointer is null && !native.Peeking && !Desktop.IsFullscreen(st.Screen)) { edgeTouched = true; Appear(); } };
        apps.Changed += LoadIcons; OnWindow(); edge.Enabled = true;
    }
    bool suspended;
    /// Session verrouillee ou ecran eteint : rien a afficher.
    void Suspend(bool on) { suspended = on; if (on) { CloseNow(); dragRow = -1; st.Hide(); } }
    void OnWindow() { dragRow = -1; Native.WTSRegisterSessionNotification(st.Win.Handle, 0); Native.RegisterPowerSettingNotification(st.Win.Handle, new Guid("6FE69556-704A-47A0-8F24-C28D936FDA47"), 0);
        paint.SetTarget(st.Win.Buffer); edge.Move(st.Screen); ApplyLook(); Relayout(); }
    void ApplyLook() { float k = st.Scale / 1.25f; st.Glass.Look = GlassLook.Default with { Strength = 36 * k * settings.Strength, Bezel = 28 * k * settings.Size, Blur = 2.5f * k * settings.Blur }; }
    public void Appear() {
        if (!st.Shown) { st.AnimSeconds = Desktop.Animations ? 0.35 : 0; st.UseCapture = Desktop.Transparency && st.TestSource is null; visibility.Update(new(true, false, false, false), Time); }
        apps.Watch(true); apps.Refresh(); sys.Active = true; Relayout(); st.Show();
    }
    static TimeSpan Time => TimeSpan.FromSeconds(Stage.Now);
    void OnHidden() { dragRow = -1; closing = false; apps.Watch(false); sys.Active = false; panel = null; open = 0; lensAmount = 0; hover = default; SaveIfNeeded(true); }
    void OnSecond() {
        bool full = !st.Shown && Desktop.IsFullscreen(st.Screen); edge.Enabled = !full && !native.Peeking;
        if (native.Peeking && st.Shown) st.Hide();
    }
    PointF Pointer => st.Pointer();
    void Decide() {
        var p = Pointer; bool inside = new RectangleF(layout.Bar.X, layout.Bar.Y, layout.Bar.W, st.Win.Bounds.Height - layout.Bar.Y).Contains(p)
            || panel is not null && RectangleF.Inflate(Rect(panelShape), 0, PanelGap * S).Contains(p);
        bool atEdge = edgeTouched || p.Y >= st.Win.Bounds.Height - 2 && TestPointer is null; edgeTouched = false;
        bool pressed = (Native.GetAsyncKeyState(1) | Native.GetAsyncKeyState(2)) < 0 && TestPointer is null;
        if (pressed && panel is not null && !inside && dragRow < 0) ClosePanel();
        if (visibility.Update(new(atEdge, inside, panel is not null && !closing || dragRow >= 0, TestPointer is null && Desktop.IsFullscreen(st.Screen)), Time) && !native.Peeking && !suspended) st.Show(); else st.Hide();
        SaveIfNeeded(false);
    }
    static RectangleF Rect(GlassShape s) => new(s.X, s.Y, s.W, s.H);
    void Relayout() { layout = BarLayout.Compute(apps.Entries.Count, st.Win.Bounds.Size, st.Screen.Width, S); if (grow.Length != layout.Icons.Count) Array.Resize(ref grow, layout.Icons.Count); }

    // --- Verre -------------------------------------------------------------
    void Build(Scene scene, float e, double dtd) {
        float dt = (float)dtd; Stage.Mark = "applis"; apps.Refresh(); Stage.Mark = "scene"; Relayout(); var p = Pointer; double now = Stage.Now;
        var hit = e > 0.95f ? BarLayout.HitTest(layout, p) : default; if (hit != hover) { hover = hit; hoverSince = now; }
        scene.Merge = Merge * S; scene.Shapes.Add(st.Rising(layout.Bar, e, S));
        // Bulle de survol : un ressort suit la case visee, et la vitesse l'etire.
        if (CellOf(hover) is { } c) {
            float target = c.X + c.Width / 2; if (lensAmount < 0.02f) { lensX = target; lensV = 0; }
            for (int i = 0; i < 4; i++) { float h = dt / 4; lensV += ((target - lensX) * 520 - lensV * 34) * h; lensX += lensV * h; }
            lensAmount = MathF.Min(1, lensAmount + dt * 7); LensSize(c.Width);
        } else lensAmount = MathF.Max(0, lensAmount - dt * 6);
        if (lensAmount > 0) scene.Lens = new(new(lensX - lensW / 2, layout.Bar.Y + (layout.Bar.H - lensH) / 2, lensW, lensH, MathF.Min(lensH, lensW) / 2), lensAmount);
        for (int i = 0; i < grow.Length; i++) { float t = hover == new HitTarget(HitKind.App, i) ? 1 : 0; grow[i] += (t - grow[i]) * MathF.Min(1, dt * 14); }
        BuildPanel(scene, dt, now, p);
        if (panel is null && Tip(now) is { } tip) {
            float size = 13 * S, w = paint.Measure(tip.Text, size) + 26 * S, h = 32 * S, x = Math.Clamp(tip.X - w / 2, 4, st.Win.Bounds.Width - w - 4);
            tipShape = new(x, layout.Bar.Y - h - PanelGap * S, w, h, h / 2); scene.Shapes.Add(tipShape);
        } else tipShape = default;
    }
    float lensW, lensH; GlassShape tipShape;
    void LensSize(float cell) { float s = MathF.Min(MathF.Abs(lensV) / (4000 * S), 0.6f); lensW = cell * (1.05f + s); lensH = (layout.Bar.H - 14 * S) * (1 - 0.35f * s); }
    RectangleF? CellOf(HitTarget h) => h.Kind switch { HitKind.Start => layout.Start, HitKind.App when h.Index < layout.Icons.Count => layout.Icons[h.Index], HitKind.More => layout.More, HitKind.Status => layout.Status, _ => null };
    (string Text, float X)? Tip(double now) {
        if (now - hoverSince < 0.5 || CellOf(hover) is not { } c) return null;
        string? t = hover.Kind switch { HitKind.Start => "Démarrer", HitKind.App => apps.Entries[hover.Index].Name, HitKind.More => "Autres applis", _ => null };
        return t is null ? null : (t, c.X + c.Width / 2);
    }
    void BuildPanel(Scene scene, float dt, double now, PointF p) {
        if (panel is null) return;
        if (now - panelTick > 0.25 && dragRow < 0) { panelTick = now; panel.Update(); }
        float speed = st.AnimSeconds <= 0 ? 1000 : 1 / 0.28f; open = Math.Clamp(open + (closing ? -dt : dt) * speed, 0, 1);
        if (closing && open <= 0) { panel = null; closing = false; return; }
        float k = open * open * (3 - 2 * open), w = Mix(56, panel.Width, k) * S, h = Mix(40, panel.Height, k) * S;
        float cx = Math.Clamp(panel.Anchor, w / 2 + 6, st.Win.Bounds.Width - w / 2 - 6), y = Mix(layout.Bar.Y + 8 * S, layout.Bar.Y - (panel.Height + PanelGap) * S, k);
        panelShape = new(cx - w / 2, y, w, h, 26 * S); scene.Shapes.Add(panelShape);
        hoverRow = open > 0.9f ? RowAt(p) : -1;
        if (dragRow >= 0) Drag(p);
    }
    static float Mix(float a, float b, float t) => a + (b - a) * t;

    // --- Dessin -------------------------------------------------------------
    void Paint(bool dark) {
        Color4 ink = dark ? new(0.05f, 0.06f, 0.09f, 1) : new(1, 1, 1, 1), soft = ink with { A = 0.65f };
        paint.Begin();
        float reveal = Math.Clamp(((float)st.Reveal - 0.45f) / 0.55f, 0, 1);
        if (reveal > 0) {
            float a = reveal; Color4 I(Color4 c) => c with { A = c.A * a }; float mid = layout.Bar.Y + layout.Bar.H / 2;
            var sr = layout.Start; float q = layout.IconSize * 0.27f, g = q * 0.18f, cx = sr.X + sr.Width / 2;
            foreach (var (dx, dy) in new[] { (-1, -1), (0, -1), (-1, 0), (0, 0) }) paint.Fill(new(cx + dx * (q + g) + g / 2, mid + dy * (q + g) + g / 2, q, q), q * 0.22f, I(ink));
            for (int i = 0; i < layout.Icons.Count && i < apps.Entries.Count; i++) {
                var e = apps.Entries[i]; var r = layout.Icons[i]; float s = layout.IconSize * (1 + 0.15f * grow[i]);
                DrawIcon(e.AppId, e.Name, new(r.X + (r.Width - s) / 2, mid - s / 2 - 3 * S * grow[i], s, s), a, ink);
                if (e.Windows.Count > 0) { bool act = e.Windows.Any(x => x.Active); float w = (act ? 14 : 4) * S, h = 4 * S; paint.Fill(new(r.X + (r.Width - w) / 2, layout.Bar.Bottom - 11 * S, w, h), h / 2, I(act ? ink : soft)); }
            }
            if (layout.More is { } m) paint.Text("\uE712", m, 18 * S, I(ink), Align.Center, glyph: true);
            PaintStatus(layout.Status, I(ink));
        }
        if (tipShape.W > 0 && Tip(Stage.Now) is { } tip) { Backdrop(tipShape, dark, 1); paint.Text(tip.Text, Rect(tipShape), 13 * S, ink, Align.Center); }
        if (panel is not null) PaintPanel(dark, ink, soft);
        paint.End();
    }
    void Backdrop(GlassShape s, bool dark, float a) => paint.Fill(Rect(s), s.Radius, dark ? new(1, 1, 1, 0.5f * a) : new(0.04f, 0.05f, 0.08f, 0.5f * a));
    void DrawIcon(string id, string name, RectangleF r, float a, Color4 ink) {
        if (icons.GetValueOrDefault(id) is { } b) { paint.Image(b, r, a); return; }
        paint.Fill(r, r.Width * 0.24f, ink with { A = 0.18f * a }); paint.Text(name.Length > 0 ? name[..1].ToUpper() : "?", r, r.Width * 0.5f, ink with { A = a }, Align.Center, true);
    }
    void PaintStatus(RectangleF r, Color4 ink) {
        var s = sys.Now; float w = 28 * S, x = r.X + 12 * S;
        void G(string g) { paint.Text(g, new(x, r.Y, w, r.Height), 17 * S, ink, Align.Center, glyph: true); x += w; }
        G(SpeakerGlyph(s)); G(NetGlyph(s)); if (s.HasBattery) G(BatteryGlyph(s));
        var t = DateTime.Now; var clock = new RectangleF(r.Right - 88 * S, r.Y, 80 * S, r.Height);
        paint.Text(t.ToShortTimeString(), clock with { Y = r.Y + r.Height / 2 - 20 * S, Height = 20 * S }, 14 * S, ink, Align.Right, true);
        paint.Text(t.ToString("d MMM"), clock with { Y = r.Y + r.Height / 2, Height = 18 * S }, 11.5f * S, ink with { A = ink.A * 0.75f }, Align.Right);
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
    RectangleF Track(RectangleF r) => new(r.X + 48 * S, r.Y, r.Width - 48 * S - 58 * S, r.Height);
    void PaintPanel(bool dark, Color4 ink, Color4 soft) {
        Backdrop(panelShape, dark, Math.Clamp(open * 1.5f, 0, 1)); float a = Math.Clamp((open - 0.6f) / 0.4f, 0, 1); if (a <= 0) return;
        ink.A *= a; soft.A *= a; paint.Clip(Viewport);
        foreach (var (i, row, r) in RowRects()) {
            if (r.Bottom < Viewport.Top || r.Top > Viewport.Bottom) continue;
            if (i == hoverRow && (row.Click is not null || row.Get is not null)) paint.Fill(r, 12 * S, ink with { A = 0.12f * a });
            var left = new RectangleF(r.X, r.Y, 44 * S, r.Height);
            if (row.IconId is not null) { float s = 22 * S; DrawIcon(row.IconId, row.Text, new(left.X + (left.Width - s) / 2, r.Y + (r.Height - s) / 2, s, s), a, ink); }
            else if (row.Glyph is not null) paint.Text(row.Glyph, left, 16 * S, ink, Align.Center, glyph: true);
            if (row.Get is { } get) {
                var t = Track(r); float h = 6 * S, v = Math.Clamp(get(), 0, 1), y = r.Y + (r.Height - h) / 2, k = 16 * S;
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
    public PointF RowCenter(int i, float fx) { var r = RowRects().First(x => x.I == i).R; return panel!.Rows[i].Get is null ? new(r.X + r.Width * fx, r.Y + r.Height / 2) : new(Track(r).X + Track(r).Width * fx, r.Y + r.Height / 2); }
    public void CloseNow() { panel = null; closing = false; open = 0; }
    void LoadIcons() {
        int px = (int)MathF.Ceiling(BarLayout.MaxIcon * S * 1.15f); if (px != iconPx) { foreach (var b in icons.Values) b?.Dispose(); icons.Clear(); iconPx = px; }
        var todo = apps.Entries.Where(e => icons.TryAdd(e.AppId, null)).ToList(); if (todo.Count == 0) return; var what = todo.Select(e => (e, apps.LaunchOf(e))).ToList();
        // L'Explorateur peut etre lent : la barre s'affiche sans attendre les icones.
        var t = new Thread(() => { foreach (var (e, launch) in what) try { if (Apps.Icon(e, launch, px) is { } data) st.Post(() => { if (iconPx == px) icons[e.AppId] = paint.Bitmap(data, px); }); } catch (Exception x) { Console.Error.WriteLine($"icone {e.Name} : {x.Message}"); } }) { IsBackground = true };
        t.SetApartmentState(ApartmentState.STA); t.Start();
    }

    // --- Souris -------------------------------------------------------------
    nint? OnMessage(uint m, nint w, nint l) {
        if (m == NativeTaskbar.TaskbarCreated) { if (replace) native.OnExplorerRestart(); return 0; }
        var p = new PointF((short)(l & 0xFFFF), (short)(l >> 16 & 0xFFFF));
        switch (m) {
            case 0x21: return 3; // clic sans prendre le focus
            case 0x20: Native.SetCursor(Native.LoadCursorW(0, 32512)); return 1;
            case 0x201: Down(p); return 0;
            case 0x202: Up(p); return 0;
            case 0x205: Right(p); return 0;
            case 0x20A: Wheel((short)(w >> 16) / 120f); return 0;
            case 0x10: st.Quit(); return 0;
            case 0x215: dragRow = -1; return 0; // souris reprise par Windows (verrouillage, UAC)
            case 0x2B1: if (w is 7 or 8) Suspend(w == 7); return 0;
            case 0x218 when w == 0x8013: Suspend(System.Runtime.InteropServices.Marshal.ReadInt32(l, 20) == 0); return 1;
            case 0x7E or 0x2E0: st.Post(st.Rebuild); return 0;
            case 0x218 when w is 0x7 or 0x12: st.Post(st.Rebuild); return 1;
        }
        return null;
    }
    void Down(PointF p) {
        if (panel is null || !Rect(panelShape).Contains(p)) return; int i = RowAt(p); if (i < 0 || panel.Rows[i].Get is null) return;
        if (panel.Rows[i].GlyphClick is not null && p.X < panelShape.X + (Panel.Pad + 40) * S) return;
        dragRow = i; Native.SetCapture(st.Win.Handle); Drag(p);
    }
    void Drag(PointF p) { if (panel is null || dragRow >= panel.Rows.Count) return; var t = Track(RowRects().First(x => x.I == dragRow).R); panel.Rows[dragRow].Set?.Invoke(Math.Clamp((p.X - t.X) / t.Width, 0, 1)); }
    void Up(PointF p) {
        if (dragRow >= 0) { dragRow = -1; Native.ReleaseCapture(); return; }
        if (panel is not null && Rect(panelShape).Contains(p)) { int i = RowAt(p); if (i >= 0) { var r = panel.Rows[i]; if (r.Get is not null) r.GlyphClick?.Invoke(); else r.Click?.Invoke(); } return; }
        var h = BarLayout.HitTest(layout, p); string? was = closing ? null : panel?.Id; ClosePanel();
        switch (h.Kind) {
            case HitKind.Start: Desktop.OpenStart(); break;
            case HitKind.App: var e = apps.Entries[h.Index]; if (apps.Click(e) == ClickResult.ShowList && was != "w" + e.AppId) Open(new("w" + e.AppId, Center(h), 340, () => WindowRows(e.AppId))); break;
            case HitKind.More when was != "more": Open(new("more", Center(h), 340, MoreRows)); break;
            case HitKind.Status when was != "control": Open(new("control", Center(h), 360, ControlRows)); break;
        }
    }
    void Right(PointF p) {
        if (panel is not null && Rect(panelShape).Contains(p)) {
            if (panel.Id == "more" && RowAt(p) is var i and >= 0 && panel.Rows[i].IconId is { } app) Open(new("m" + app, panel.Anchor, 260, () => AppMenu(app)));
            return;
        }
        var h = BarLayout.HitTest(layout, p);
        if (h.Kind == HitKind.App) { var id = apps.Entries[h.Index].AppId; Open(new("m" + id, Center(h), 260, () => AppMenu(id))); }
        else if (h.Kind == HitKind.Start) Open(new("menu", Center(h), 280, MainMenu));
    }
    void Wheel(float n) { if (panel is not null) { panel.Scroll -= n * 60; panel.Update(); } else if (hover.Kind == HitKind.Status) sys.SetVolume(sys.Now.Volume + n * 0.02f); }
    float Center(HitTarget h) => CellOf(h) is { } c ? c.X + c.Width / 2 : layout.Bar.X;
    void Open(Panel p) { panel = p; open = 0; closing = false; dragRow = -1; panelTick = Stage.Now; }
    void ClosePanel() { if (panel is not null) closing = true; }

    // --- Contenu des panneaux -------------------------------------------------
    AppEntry? Find(string id) => apps.Entries.FirstOrDefault(e => e.AppId.Equals(id, StringComparison.OrdinalIgnoreCase));
    Action Then(Action a) => () => { ClosePanel(); a(); };
    List<Row> WindowRows(string id) => Find(id) is { } e ? e.Windows.Select(w => new Row { Text = w.Title, IconId = id, Selected = w.Active, Click = Then(() => Apps.Activate(w.Handle)) }).ToList() : [];
    List<Row> MoreRows() => apps.Entries.Skip(layout.Icons.Count).Select(e => new Row { Text = e.Name, IconId = e.AppId, Detail = e.Windows.Count > 1 ? $"{e.Windows.Count} fenêtres" : null, Selected = e.Windows.Any(w => w.Active),
        Click = () => { ClosePanel(); if (apps.Click(e) == ClickResult.ShowList) Open(new("w" + e.AppId, panel?.Anchor ?? layout.Bar.X, 340, () => WindowRows(e.AppId))); } }).ToList();
    List<Row> AppMenu(string id) {
        if (Find(id) is not { } e) return [];
        var rows = new List<Row> { new() { Text = e.Windows.Count > 0 ? "Nouvelle fenêtre" : "Ouvrir", Glyph = "\uE8A7", Click = Then(() => apps.Launch(e)) },
            new() { Text = e.Pinned ? "Désépingler" : "Épingler", Glyph = e.Pinned ? "\uE77A" : "\uE718", Click = Then(() => { apps.TogglePin(e); settings.Pinned = apps.Pinned; dirtySettings = true; }) } };
        if (e.Windows.Count > 0) rows.Add(new() { Text = e.Windows.Count > 1 ? $"Fermer les {e.Windows.Count} fenêtres" : "Fermer", Glyph = "\uE8BB", Click = Then(() => Apps.Close(e)) });
        return rows;
    }
    List<Row> MainMenu() => [
        new() { Text = "Afficher la barre Windows", Glyph = "\uE7C4", Click = Peek }, new() { Text = "Réglages", Glyph = "\uE713", Click = () => Open(new("settings", panel!.Anchor, 360, SettingsRows)) },
        new() { Text = "Quitter", Glyph = "\uE7E8", Click = st.Quit }];
    Action Peek => Then(() => { native.ShowFor(TimeSpan.FromSeconds(15)); edge.Enabled = false; });
    List<Row> ControlRows() {
        var s = sys.Now; var t = DateTime.Now; var rows = new List<Row> { new() { Header = true, Text = t.ToString("dddd d MMMM") is var d ? char.ToUpper(d[0]) + d[1..] : "", Detail = t.ToShortTimeString() } };
        if (s.HasAudio) rows.Add(new() { Glyph = SpeakerGlyph(s), GlyphClick = sys.ToggleMute, Get = () => sys.Now.Muted ? 0 : sys.Now.Volume, Set = sys.SetVolume });
        if (s.HasBrightness) rows.Add(new() { Glyph = "\uE706", Get = () => sys.Now.Brightness / 100f, Set = sys.SetBrightness });
        rows.Add(new() { Text = s.Network ?? "Non connecté", Detail = s.Network is null ? null : s.Wifi ? "Wi-Fi" : "Réseau", Glyph = NetGlyph(s), Click = Then(() => OpenUri("ms-availablenetworks:")) });
        if (s.HasBattery) rows.Add(new() { Text = $"Batterie {s.Battery} %", Detail = s.Charging ? "Sur secteur" : null, Glyph = BatteryGlyph(s) });
        rows.Add(new() { Text = "Afficher la barre Windows", Detail = "15 s", Glyph = "\uE7C4", Click = Peek }); return rows;
    }
    static void OpenUri(string u) => Apps.Open(u);
    List<Row> SettingsRows() {
        Row Slide(string glyph, float min, float max, Func<float> get, Action<float> set) => new() { Glyph = glyph, Get = () => (get() - min) / (max - min), Set = v => { set(min + v * (max - min)); settings.Clamp(); ApplyLook(); dirtySettings = true; }, Value = () => $"{get() * 100:F0} %" };
        return [new() { Header = true, Text = "Réglages" },
            new() { Text = "Taille", Glyph = "\uE740" }, Slide("", 0.8f, 1.3f, () => settings.Size, v => settings.Size = MathF.Round(v * 20) / 20),
            new() { Text = "Déformation du verre", Glyph = "\uE790" }, Slide("", 0, 2, () => settings.Strength, v => settings.Strength = MathF.Round(v * 20) / 20),
            new() { Text = "Flou", Glyph = "\uE7B3" }, Slide("", 0, 3, () => settings.Blur, v => settings.Blur = MathF.Round(v * 20) / 20),
            new() { Text = "Lancer au démarrage", Detail = settings.Autostart ? "Oui" : "Non", Glyph = "\uE7E8", Click = () => { try { Autostart.Set(!settings.Autostart); settings.Autostart = !settings.Autostart; } catch (Exception e) { Console.Error.WriteLine($"demarrage automatique : {e.Message}"); } dirtySettings = true; panel?.Update(); } }];
    }
    void SaveIfNeeded(bool now) { if (!dirtySettings || !now && Stage.Now < nextSave) return; nextSave = Stage.Now + 1; Stage.Mark = "reglages"; try { settings.Save(settingsPath); dirtySettings = false; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Console.Error.WriteLine($"reglages non enregistres, nouvel essai : {e.Message}"); } LoadIcons(); }
    public void Dispose() { SaveIfNeeded(true); foreach (var b in icons.Values) b?.Dispose(); edge.Dispose(); paint.Dispose(); }
}
