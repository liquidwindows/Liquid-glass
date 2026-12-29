using System.Runtime.InteropServices;
using LiquidWindows.Core;
using LiquidWindows.Glass;
using LiquidWindows.Shell;
using LiquidWindows.SystemState;
using Color4 = LiquidWindows.Ui.Ink;

namespace LiquidWindows.Ui;

/// Nouveautes de la 1.2 : lecteur deplacable, ordre des applis, pastilles, apercus, volumes, minuteur, agenda, themes et presse-papiers.
sealed partial class BarUi {
    [DllImport("user32")] static extern bool RegisterShellHookWindow(nint h);
    static readonly uint ShellHook = Native.RegisterWindowMessageW("SHELLHOOK");
    readonly Previews previews = new(); readonly Clips clips; public bool? TestFull; public Clips Clipboard => clips; public Previews Previews => previews;
    void WatchWindow() { ApplyRecord(); RegisterShellHookWindow(st.Win.Handle); clips.Watch(settings.Clipboard); }
    /// Une fenetre demande l'attention ; elle ne l'a plus des qu'on y va.
    void OnShell(nint what, nint h) { if ((what & 0x7FFF) is 4 or 2 or 1 or 5 && previews.Count == 0) st.Refresh(0.35); if (what == 0x8006) { if (h != Native.GetForegroundWindow() && flashing.Add(h)) apps.Invalidate(); } else if ((what & 0x7FFF) is 4 or 2) flashing.Remove(h); }
    readonly HashSet<nint> flashing = new();

    /// Les miniatures sont des fenetres a part : elles suivent le meme choix.
    void ApplyRecord() { st.Record = settings.Record; if (previews.Recordable != settings.Record) { previews.Sync([]); previews.Recordable = settings.Record; } }
    Row RecordRow() => new() { Text = L.T("Visible à l'enregistrement"), Glyph = "\uE7C8", Detail = settings.Record ? L.T("Oui") : L.T("Non"), Click = () => { settings.Record = !settings.Record; ApplyRecord(); dirtySettings = true; panel?.Update(); } };

    // --- Plein ecran -------------------------------------------------------------
    bool quiet;
    /// Mode jeu : en plein ecran, plus d'effets ni de capture. Le lecteur garde un fond uni.
    void StepQuiet() { bool q = Full && settings.GameMode; if (q == quiet) return; quiet = q; st.NoSource = q; if (st.Live) st.SetCapture(!q && Desktop.Transparency && st.TestSource is null); }
    public bool Quiet => quiet;

    // --- Lecteur que l'on deplace --------------------------------------------------
    bool grabbing, grabbed; PointF grabAt, grabOff; double titleClick, pendingTitle;
    void StartGrab(PointF p) { if (player.Shape is not { } s) return; grabbing = true; grabbed = false; grabAt = p; grabOff = new((p.X - s.X) / s.W, (p.Y - s.Y) / s.H); Native.SetCapture(st.Win.Handle); }
    (float X, float Y) SpotAt(PointF p, GlassShape s, bool magnet) => PlayerSpot.From(new(p.X - grabOff.X * s.W, p.Y - grabOff.Y * s.H), st.Win.Bounds.Size, new(s.W, s.H), S, magnet);
    void StepGrab(PointF p) {
        if (!grabbing || player.Shape is not { } s) return;
        if (!grabbed) { if (MathF.Abs(p.X - grabAt.X) + MathF.Abs(p.Y - grabAt.Y) < 7 * S) return; grabbed = true; settings.PlayerStay = true; player.Grab(s, settings.PlayerLeft, st.Win.Bounds.Width); }
        (settings.PlayerX, settings.PlayerY) = SpotAt(p, s, false); settings.PlayerPlaced = true;
    }
    /// Vrai si le lecteur a ete deplace : ce n'etait pas un clic.
    bool EndGrab(PointF p) {
        if (!grabbing) return false; grabbing = false; Native.ReleaseCapture(); if (!grabbed || player.Shape is not { } s) return false;
        var (x, y) = SpotAt(p, s, true); settings.PlayerX = x; settings.PlayerY = y;
        if (y == 1 && x is 0 or 1 && y == 1) { settings.PlayerPlaced = false; settings.PlayerLeft = x == 0; player.Grab(s, settings.PlayerLeft, st.Win.Bounds.Width); }
        player.Drop(); dirtySettings = true; return true;
    }
    void TitleClick() {
        if (!settings.PlayerPlaced || !player.Free || player.Docked) { OpenPlayerApp(); return; }
        // Pose librement : un double-clic le remet dans son coin, donc un clic simple attend un peu.
        if (Stage.Now - titleClick < 0.4) { titleClick = pendingTitle = 0; settings.PlayerPlaced = false; dirtySettings = true; } else titleClick = pendingTitle = Stage.Now;
    }
    void StepTitle() { if (pendingTitle > 0 && Stage.Now - pendingTitle > 0.42) { pendingTitle = 0; OpenPlayerApp(); } }

    // --- Ranger les applis ----------------------------------------------------------
    string? pressApp, dragApp; PointF pressAt; double easeUntil; readonly Dictionary<string, float> iconX = new(StringComparer.OrdinalIgnoreCase); public string? Dragging => dragApp;
    void StepAppDrag(PointF p) {
        if (pressApp is null) return; if (dragApp is null) { if (MathF.Abs(p.X - pressAt.X) < 9 * S) return; dragApp = pressApp; ClosePanel(); }
        var ids = apps.Entries.Select(e => e.AppId).ToList(); int from = ids.FindIndex(i => i.Equals(dragApp, StringComparison.OrdinalIgnoreCase)); if (from < 0) { dragApp = pressApp = null; return; }
        int to = from; for (int i = 0; i < layout.Icons.Count && i < ids.Count; i++) { float mid = layout.Icons[i].X + layout.Cell / 2; if (i > from && p.X > mid) to = i; if (i < from && p.X < mid) { to = i; break; } }
        if (to == from) return; settings.Order = AppOrder.Move(settings.Order, ids, from, to); apps.SetOrder(settings.Order); easeUntil = Stage.Now + 0.6; dirtySettings = true;
    }
    bool EndAppDrag() { bool was = dragApp is not null; if (pressApp is not null) { pressApp = dragApp = null; Native.ReleaseCapture(); easeUntil = Stage.Now + 0.6; } if (was) peekMute = settle = true; return was; }
    /// Place dessinee d'une icone : sous la souris si on la tient, sinon elle glisse vers sa case.
    float IconX(int i, string id, float target) {
        if (id.Equals(dragApp, StringComparison.OrdinalIgnoreCase)) return iconX[id] = Math.Clamp(Pointer.X - layout.Cell / 2, layout.Search?.Right ?? layout.Start.Right, layout.Status.X - layout.Cell);
        float x = Stage.Now < easeUntil && st.AnimSeconds > 0 && iconX.TryGetValue(id, out var was) ? was + (target - was) * 0.24f : target; return iconX[id] = x;
    }
    // --- Pastilles --------------------------------------------------------------------
    public int BadgeOf(AppEntry e) {
        if (!settings.Badges || e.Windows.Count == 0) return 0; int n = e.Windows.Max(w => Badge.Count(w.Title)); if (n > 0) return n;
        foreach (var w in e.Windows) if (w.Active) flashing.Remove(w.Handle); return e.Windows.Any(w => flashing.Contains(w.Handle) || Badge.Count(w.Title) < 0) ? -1 : 0;
    }
    void PaintBadge(int n, RectangleF icon, float a) {
        if (n == 0) return; float h = (n > 0 ? 17 : 11) * S; var t = n > 0 ? Badge.Text(n) : ""; float w = n > 0 ? MathF.Max(h, paint.Measure(t, 11 * S, true) + 9 * S) : h;
        var r = new RectangleF(icon.Right - w * 0.62f, icon.Y - h * 0.3f, w, h); paint.Fill(r, h / 2, new(0.92f, 0.16f, 0.2f, a)); if (n > 0) paint.Text(t, r, 11 * S, new(1, 1, 1, a), Align.Center, true);
    }
    // --- Apercu des fenetres -------------------------------------------------------------
    const float ThumbWidth = 214, ThumbTitle = 30; bool peekMute, settle; double peekLeft;
    static bool IsPeek(Panel? p) => p?.Id.StartsWith("p:") == true;
    void StepPeek(double now, PointF p) {
        if (hover.Kind == HitKind.App && hover.Index < apps.Entries.Count && settings.Previews && !peekMute && pressApp is null && !grabbing) {
            var e = apps.Entries[hover.Index]; bool other = IsPeek(panel) && panel!.Id != "p:" + e.AppId;
            if (e.Windows.Count is > 0 and <= 4 && (panel is null && now - hoverSince > 0.45 || other && now - hoverSince > 0.12)) { previews.Sync([]); Open(new("p:" + e.AppId, Center(hover), MathF.Max(1, e.Windows.Count) * ThumbWidth + 2 * Panel.Pad, () => PeekRows(e.AppId))); if (other) open = 0.6f; peekLeft = now; }
        }
        if (!IsPeek(panel) || closing) return; bool on = hover.Kind == HitKind.App && hover.Index < apps.Entries.Count && panel!.Id == "p:" + apps.Entries[hover.Index].AppId;
        if (panel!.Rows.Count == 0) ClosePanel(); else if (on || RectangleF.Inflate(Rect(panelShape), 4 * S, PanelGap * 1.3f * S).Contains(p)) peekLeft = now; else if (now - peekLeft > 0.25) ClosePanel();
    }
    List<Row> PeekRows(string id) => Find(id) is { Windows.Count: > 0 and <= 4 } e ? [new() { Thumbs = e.Windows, IconId = id, Text = e.Name }] : [];
    static RectangleF Part(RectangleF r, int i, int n) => new(r.X + i * r.Width / n, r.Y, r.Width / n, r.Height);
    static int PartAt(RectangleF r, int n, PointF p) => r.Contains(p) ? Math.Clamp((int)((p.X - r.X) / r.Width * n), 0, n - 1) : -1;
    void SyncPreviews() {
        if (!IsPeek(panel) || closing || open < 1) { if (previews.Count > 0) previews.Sync([]); return; }
        var o = st.Win.Bounds.Location; var want = new List<(nint, Rectangle)>();
        foreach (var (_, row, r) in RowRects()) if (row.Thumbs is { } t) for (int i = 0; i < t.Count; i++) { if (Native.IsIconic(t[i].Handle)) continue; var c = Part(r, i, t.Count); want.Add((t[i].Handle, Rectangle.Round(new RectangleF(o.X + c.X + 7 * S, o.Y + c.Y + ThumbTitle * S, c.Width - 14 * S, c.Height - (ThumbTitle + 7) * S)))); }
        previews.Sync(want);
    }
    void PaintThumbs(Row row, RectangleF r, float a, Color4 ink, Color4 soft) {
        var t = row.Thumbs!; int over = PartAt(r, t.Count, Pointer);
        for (int i = 0; i < t.Count; i++) {
            var c = Part(r, i, t.Count); if (i == over) paint.Fill(RectangleF.Inflate(c, -2 * S, 0), 12 * S, ink with { A = 0.14f * a }); float x = 0;
            if (i == over) { x = 24 * S; bool on = Cross(c).Contains(Pointer); paint.Text("\uE8BB", Cross(c), (on ? 12.5f : 10.5f) * S, ink, Align.Center, glyph: true); }
            paint.Text(t[i].Title, new(c.X + 10 * S, c.Y, c.Width - 18 * S - x, ThumbTitle * S), 12.5f * S, ink, Align.Left, t[i].Active);
            if (Native.IsIconic(t[i].Handle)) { float s = 44 * S; DrawIcon(row.IconId!, row.Text, new(c.X + (c.Width - s) / 2, c.Y + (c.Height - s) / 2 + 4 * S, s, s), a, ink); paint.Text(L.T("Réduite"), new(c.X, c.Bottom - 34 * S, c.Width, 20 * S), 11.5f * S, soft, Align.Center); }
        }
    }
    RectangleF Cross(RectangleF c) => new(c.Right - 32 * S, c.Y + 2 * S, 26 * S, 26 * S);
    /// Clic dans une rangee decoupee en cases. Vrai s'il a ete traite.
    bool ClickParts(Row row, RectangleF r, PointF p) {
        if (row.Thumbs is { } t) { int i = PartAt(r, t.Count, p); if (i < 0) return true; if (Cross(Part(r, i, t.Count)).Contains(p)) { Native.PostMessageW(t[i].Handle, 0x112, 0xF060, 0); apps.Invalidate(); } else { ClosePanel(); Apps.Activate(t[i].Handle); } return true; }
        if (row.Cells is { } c) { int i = PartAt(r, c.Count, p); if (i >= 0) c[i].Click?.Invoke(); return true; }
        return false;
    }
    void PaintCells(Row row, RectangleF r, float a, Color4 ink) {
        var c = row.Cells!; int over = PartAt(r, c.Count, Pointer);
        for (int i = 0; i < c.Count; i++) {
            var q = Part(r, i, c.Count); float h = r.Height - 4 * S, w = MathF.Min(q.Width - 4 * S, c[i].Glyph ? h : MathF.Max(h, paint.Measure(c[i].Text, 13.5f * S, true) + 20 * S)); var pill = new RectangleF(q.X + (q.Width - w) / 2, q.Y + 2 * S, w, h);
            if (c[i].On) paint.Fill(pill, h / 2, ink with { A = 0.92f * a }); else if (i == over && c[i].Click is not null) paint.Fill(pill, h / 2, ink with { A = 0.14f * a });
            bool black = ink.R < 0.5f; Color4 col = c[i].On ? (black ? new(1, 1, 1, a) : new(0.05f, 0.06f, 0.1f, a)) : ink with { A = a * (c[i].Dim ? 0.5f : 1) }; paint.Text(c[i].Text, q, (c[i].Glyph ? 17 : 13.5f) * S, col, Align.Center, !c[i].Glyph && (c[i].On || c[i].Click is not null), c[i].Glyph);
        }
    }
    // --- Volume par appli ------------------------------------------------------------------
    void OpenMixer() { Open(new("mixer", panel?.Anchor ?? Center(new(HitKind.Status)), 360, MixerRows)); }
    List<Row> MixerRows() {
        var rows = new List<Row> { new() { Header = true, Text = L.T("Volume par appli") } }; var all = sys.Mixer; if (all.Count == 0) rows.Add(new() { Text = L.T("Aucune appli n'utilise le son"), Glyph = "\uE74F" });
        foreach (var s in all) {
            var key = s.Key; AppSound? Now() => sys.Mixer.FirstOrDefault(x => x.Key == key); if (s.Path is not null) LoadIcon(s.Path);
            rows.Add(new() { Text = s.Name, IconId = s.Path, Glyph = s.Path is null ? "\uE977" : null, Detail = s.Muted ? L.T("Muet") : null, Click = () => { sys.SetApp(key, null, !(Now()?.Muted ?? false)); panel?.Update(); } });
            rows.Add(new() { Glyph = "", Get = () => Now() is { Muted: false } n ? n.Volume : 0, Set = v => sys.SetApp(key, v, false) });
        }
        return rows;
    }
    /// Icone d'un programme qui n'est pas dans la barre.
    void LoadIcon(string path) {
        if (!icons.TryAdd(path, null)) return; int px = iconPx;
        var t = new Thread(() => { try { if (ShellItems.Icon(path, px) is { } d) st.Post(() => { if (iconPx == px) icons[path] = paint.Bitmap(d, px); }); } catch (Exception x) { Console.Error.WriteLine($"icone : {x.Message}"); } }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start();
    }
    // --- Minuteur et agenda --------------------------------------------------------------------
    double ringUntil, ringWave; public bool Ringing => Stage.Now < ringUntil; int month;
    TimeSpan? TimerLeft => settings.TimerEnd is { } e ? e - DateTime.UtcNow : null;
    public void StartTimer(TimeSpan t) { settings.TimerEnd = DateTime.UtcNow + t; dirtySettings = true; panel?.Update(); }
    void StepTimer() {
        if (TimerLeft is not { } left || left > TimeSpan.Zero) return; settings.TimerEnd = null; dirtySettings = true; if (left < TimeSpan.FromMinutes(-10)) return;
        ringUntil = Stage.Now + 8; ringWave = 0; if (TestPointer is null) System.Media.SystemSounds.Exclamation.Play(); if (Full || suspended || native.Peeking) return;
        Appear(); Open(new("ring", layout.Bar.X + layout.Bar.W / 2, 300, () => [new() { Header = true, Text = L.T("C'est l'heure !") }, new() { Text = L.T("Encore 5 minutes"), Glyph = "\uE916", Click = () => { StopRing(); StartTimer(TimeSpan.FromMinutes(5)); } }, new() { Text = L.T("Arrêter"), Glyph = "\uE73E", Click = StopRing }]));
    }
    void StopRing() { ringUntil = 0; ClosePanel(); }
    void StepRing(double now) { if (Ringing) { if (st.AnimSeconds > 0 && now > ringWave && now < ringUntil - 2) { ringWave = now + 0.6; waves.Emit(1); } } else if (panel is { Id: "ring" } && !closing) ClosePanel(); }
    void OpenTimer() => Open(new("timer", panel?.Anchor ?? WidgetAnchor, 340, TimerRows));
    List<Row> TimerRows() {
        Cell M(int m) => new($"{m}", () => StartTimer(TimeSpan.FromMinutes(m)));
        List<Row> rows = [new() { Header = true, Text = TimerLeft is { } l ? Countdown.Text(l) : L.T("Minuteur"), Detail = TimerLeft is null ? L.T("en minutes") : null }, new() { Cells = [M(1), M(5), M(10), M(15), M(25), M(45)] }];
        if (TimerLeft is not null) { rows.Add(new() { Text = L.T("Une minute de plus"), Glyph = "\uE710", Click = () => { settings.TimerEnd += TimeSpan.FromMinutes(1); dirtySettings = true; panel?.Update(); } }); rows.Add(new() { Text = L.T("Arrêter le minuteur"), Glyph = "\uE71A", Click = () => { settings.TimerEnd = null; dirtySettings = true; panel?.Update(); } }); }
        return rows;
    }
    bool OnClock(PointF p) => p.X >= layout.Status.Right - 82 * S;
    void OpenCalendar() { month = 0; Open(new("calendar", layout.Status.Right - 40 * S, 340, CalendarRows)); }
    List<Row> CalendarRows() {
        var today = DateOnly.FromDateTime(DateTime.Now); var m = new DateOnly(today.Year, today.Month, 1).AddMonths(month); void Go(int d) { month = d == 0 ? 0 : Math.Clamp(month + d, -1200, 1200); panel?.Update(); } string name = m.ToString("MMMM", L.Culture);
        List<Row> rows = [new() { Header = true, Text = char.ToUpper(name[0]) + name[1..], Detail = m.Year.ToString() }, new() { Cells = [new("‹", () => Go(-1)), new(L.T("Aujourd'hui"), () => Go(0)), new("›", () => Go(1))] }, new() { Cells = L.T("LMMJVSD").Select(c => new Cell(c.ToString(), null, Dim: true)).ToArray() }];
        rows.AddRange(MonthGrid.Weeks(m.Year, m.Month).Select(w => new Row { Cells = w.Select(d => new Cell(d.Day.ToString(), null, d == today, d.Month != m.Month)).ToArray() }));
        rows.Add(new() { Text = L.T("Minuteur"), Detail = TimerLeft is { } l ? Countdown.Text(l) : null, Glyph = "\uE916", Click = OpenTimer }); return rows;
    }
    // --- Themes ----------------------------------------------------------------------------------
    string themeNote = "";
    List<Row> ThemeRows() {
        void Set(Action a) { a(); settings.Clamp(); ApplyLook(); dirtySettings = true; }
        List<Row> rows = [new() { Header = true, Text = L.T("Thème") }, .. Themes.All.Select(t => new Row { Text = L.T(t.Name), Glyph = t.Id switch { "clair" => "\uE706", "sombre" => "\uE708", "colore" => "\uE790", "neon" => "\uE945", _ => "\uE81E" }, Selected = settings.Theme == t.Id, Detail = settings.Theme == t.Id ? L.T("Choisi") : null, Click = () => { Set(() => settings.Theme = t.Id); if (settings.Trophies) Won(trophies.AddOnce("theme", t.Id)); panel?.Update(); } })];
        if (settings.Theme is "colore" or "neon") { rows.Add(new() { Text = L.T("Couleur"), Glyph = "\uE790" }); rows.Add(new() { Glyph = "", Get = () => settings.ThemeHue, Set = v => Set(() => settings.ThemeHue = v), Value = () => "" }); }
        if (settings.Theme != "verre") { rows.Add(new() { Text = L.T("Intensité"), Glyph = "\uE9E9" }); rows.Add(new() { Glyph = "", Get = () => settings.ThemeAmount, Set = v => Set(() => settings.ThemeAmount = v), Value = () => L.Percent(settings.ThemeAmount * 100) }); }
        rows.Add(new() { Text = L.T("Créer un fichier à partager"), Glyph = "\uE72D", Detail = L.T(themeNote), Click = ExportTheme }); rows.Add(new() { Text = L.T("Ouvrir un thème reçu"), Glyph = "\uE8E5", Click = ImportTheme }); return rows;
    }
    void ExportTheme() {
        try { var dir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); string f = Path.Combine(dir, L.T("Mon thème") + ThemeFile.Extension); for (int i = 2; File.Exists(f); i++) f = Path.Combine(dir, L.T("Mon thème") + $" {i}{ThemeFile.Extension}"); File.WriteAllText(f, ThemeFile.Export(settings)); themeNote = "Sur le Bureau"; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { themeNote = "Impossible"; } panel?.Update();
    }
    void ImportTheme() {
        ClosePanel(); var t = new Thread(() => {
            using var d = new OpenFileDialog { Title = L.T("Ouvrir un thème Liquid Windows"), Filter = L.T("Thème") + $"|*{ThemeFile.Extension}" }; if (d.ShowDialog() != DialogResult.OK) return; string text = "";
            try { if (new FileInfo(d.FileName).Length < 100000) text = File.ReadAllText(d.FileName); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            st.Post(() => { if (ApplyTheme(text)) Appear(); else MessageBox.Show(L.T("Ce fichier n'est pas un thème Liquid Windows."), "Liquid Windows"); });
        }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start();
    }
    public bool ApplyTheme(string text) { if (!ThemeFile.Import(text, settings)) return false; ApplyLook(); dirtySettings = true; return true; }
    // --- Presse-papiers ----------------------------------------------------------------------------
    List<Row> ClipRows() {
        List<Row> rows = [new() { Header = true, Text = L.T("Presse-papiers") }]; if (clips.Items.Count == 0) rows.Add(new() { Text = L.T("Copie un texte, il apparaîtra ici"), Glyph = "\uE77F" });
        rows.AddRange(clips.Items.Select(c => new Row { Text = string.Join(' ', c[..Math.Min(c.Length, 200)].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)), Glyph = "\uE8C8", Click = Then(() => clips.Put(c)) })); if (clips.Items.Count > 0) rows.Add(new() { Text = L.T("Tout effacer"), Glyph = "\uE74D", Click = () => { clips.Clear(); panel?.Update(); } }); return rows;
    }
    void OpenClips() => Open(new("clips", panel?.Anchor ?? layout.Bar.X + layout.Bar.W / 2, 360, ClipRows));
    List<Row> AppRows() => [new() { Header = true, Text = L.T("Applis") }, Toggle(L.T("Aperçu des fenêtres"), "\uE7F4", () => settings.Previews, v => settings.Previews = v), Toggle(L.T("Pastilles de notification"), "\uEA8F", () => settings.Badges, v => settings.Badges = v),
        new() { Text = L.T("Ordre"), Detail = settings.Order is null ? L.T("Glisse une appli") : L.T("Remettre celui d'origine"), Glyph = "\uE8CB", Click = () => { settings.Order = null; apps.SetOrder(null); easeUntil = Stage.Now + 0.6; dirtySettings = true; panel?.Update(); } }];
}
