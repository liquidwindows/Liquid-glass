using LiquidWindows.Core;
using LiquidWindows.Glass;
using LiquidWindows.Shell;
using LiquidWindows.Tools;
using Vortice.Direct2D1;
using Color4 = LiquidWindows.Ui.Ink;

namespace LiquidWindows.Ui;

/// Outils ajoutes pour la 2.0 : ile, etagere, captures, telephone, mini-fenetre, extinction, PC eveille et applis bloquees.
sealed partial class BarUi {
    Folders folders = new(); readonly ShutdownPlan off = new(); readonly AwakePlan awake = new(); readonly Shelf shelf = new(); MiniWindow? mini; PhoneShare? phone; Qr? phoneCode; bool phoneFailed, warnedOff; string dataDir = "";
    public ShutdownPlan Off => off; public AwakePlan AwakeNow => awake; public Shelf Files => shelf; public MiniWindow? Mini => mini; public PhoneShare? Phone => phone;
    /// Pour les essais : extinction simulee, dossiers d'essai, branchement simule.
    public Action? TestOff; public (int Level, bool Plugged)? TestPower; public Folders? TestFolders { set { folders.Dispose(); folders = value!; realFolders = true; } } bool realFolders;
    void InitTools() { dataDir = Path.GetDirectoryName(settingsPath)!; games = new(Path.Combine(dataDir, "temps-de-jeu.json")); LoadTrophies(); }
    void AcceptFiles() { DragFiles.Accept(st.Win.Handle, OverFiles, DropFiles); DragFiles.Accept(edge.Handle, on => { if (on) edge.Touch(); }, DropFiles); WatchSuction(); }
    void CloseTools() { CloseVoice(); reader?.Dispose(); chime?.Dispose(); DragFiles.Refuse(st.Win.Handle); DragFiles.Refuse(edge.Handle); folders.Dispose(); mini?.Dispose(); phone?.Dispose(); Tools.Power.Awake(false); games.Save(); SaveTrophies(); EndSuction(); foreach (var t in thumbs.Values) t.Image?.Dispose(); fogImage?.Dispose(); }

    // --- Une fois par seconde -----------------------------------------------------
    bool plugged, powerKnown; int powerLevel = 100; double chargeAt = -99, awakeShown = -99;
    DateTime stepAt = DateTime.UtcNow; int pruning; double pruneAt;
    /// Fichiers disparus : verifie hors du thread d'affichage, car un dossier reseau absent peut bloquer longtemps.
    void PruneShelf() {
        if (Stage.Now < pruneAt || shelf.Items.Count == 0 || Interlocked.Exchange(ref pruning, 1) != 0) return; pruneAt = Stage.Now + 3; var list = shelf.Items.ToList();
        Task.Run(() => { var gone = list.Where(p => !File.Exists(p) && !Directory.Exists(p)).ToHashSet(StringComparer.OrdinalIgnoreCase); pruning = 0; if (gone.Count > 0) st.Post(() => { if (shelf.Prune(p => !gone.Contains(p)) && panel is { Id: "shelf" } p) p.Update(); }); });
    }
    void StepTools() {
        bool real = TestPointer is null; var now = DateTime.UtcNow;
        folders.Watch = (real || realFolders) && (settings.Island && settings.Follow || off.AfterDownload); folders.Captures = (real || realFolders) && panel is { Id: "shelf" } && !closing;
        if ((now - stepAt).TotalSeconds > 10) off.Resumed(now); stepAt = now;
        if (off.Step(now, folders.Now.Pending > 0)) { SaveIfNeeded(true); games.Save(); SaveTrophies(); (TestOff ?? Tools.Power.Off)(); }
        if (!off.Warns(now)) { if (warnedOff && panel is { Id: "offwarn" }) ClosePanel(); warnedOff = false; } else if (!warnedOff) { warnedOff = true; if (real) System.Media.SystemSounds.Exclamation.Play(); if (!Full && !suspended && !native.Peeking && !InCinema) { Appear(); Open(new("offwarn", layout.Bar.X + layout.Bar.W / 2, 320, WarnRows)); } }
        if (TestPower is { } tp) Plug(tp.Level, tp.Plugged); else if (real) { var w = SystemInformation.PowerStatus; if (w.BatteryLifePercent <= 1 && !w.BatteryChargeStatus.HasFlag(BatteryChargeStatus.NoSystemBattery)) Plug((int)MathF.Round(w.BatteryLifePercent * 100), w.PowerLineStatus == PowerLineStatus.Online); }
        bool was = awake.On; bool enough = plugged || !powerKnown || powerLevel >= AwakePlan.LowBattery;
        Tools.Power.Awake(awake.Step(now, powerLevel, plugged || !powerKnown) | (off.At is not null || off.AfterDownload && (folders.Now.Pending > 0 || off.Seen)) && enough); if (panel is { Id: "shelf" }) PruneShelf(); if (was && !awake.On) Tell(L.T("Le PC peut se remettre en veille"));
        mini?.Step(); if (mini is { Alive: false }) mini = null; if (phone is { Over: true }) StopPhone(); if (phone is { Sent: > 0 }) Award("telephone");
        StepNotices(real); StepGames(real); StepLessons(real); StepPing(real); StepVoice(); if (!st.Live && KeepUp) { Prepare(); st.Stay = true; }
    }
    void Plug(int level, bool on) {
        if (powerKnown && on && !plugged) { if (powerLevel < 5) Award("limite"); chargeAt = Stage.Now; if (settings.Charge && !Full && !suspended && !native.Peeking && !InCinema) Appear(); }
        if (powerKnown && on && level >= 100 && powerLevel < 100) Award("charge"); (powerLevel, plugged, powerKnown) = (level, on, true);
    }
    bool Charging => settings.Charge && !quiet && Stage.Now - chargeAt < ChargeFill.Rise + ChargeFill.Hold;
    void StepFluid(double now) {
        var (level, alpha) = settings.Charge && !quiet ? ChargeFill.At(now - chargeAt, powerLevel) : default; if (st.AnimSeconds <= 0 && alpha > 0) level = powerLevel / 100f;
        st.Glass.Fluid = (level, alpha, (float)(now % 1000), new(0.2f, 0.74f, 0.42f)); st.Glass.Matter = quiet || settings.Matter == "verre" ? default : (settings.Matter == "metal" ? 1 : 2, settings.MatterPower, st.AnimSeconds > 0 ? (float)(now % 1000) : 0);
    }

    // --- Ile ----------------------------------------------------------------------------
    GlassShape islandShape; float islandOut; (string Glyph, string Text, Action? Click) islandWas; readonly HashSet<string> starred = new(); readonly Queue<string> notices = new(); double noticeFrom = -1; bool islandPress;
    public string IslandText => islandOut > 0.5f ? islandWas.Text : "";
    /// Un mot bref : succes, resume de la semaine...
    public void Tell(string text, bool star = false) { if (star) starred.Add(text); if (notices.Count < 4 && !notices.Contains(text)) notices.Enqueue(text); }
    void ShowBar(Action then) { Appear(); then(); }
    (string Glyph, string Text, Action? Click)? IslandNow() {
        if (suspended || native.Peeking || CinemaFront) return null; var now = DateTime.UtcNow; bool warn = off.Warns(now); if (NoteNow() is { } g) return ("", g.Last.Name, () => OpenNote(g)); if (Full && !warn) return null; bool up = BarUp;
        if (warn && !up) return ("\uE7E8", L.T("Extinction dans {0}, clique pour annuler", Countdown.Text(TimeSpan.FromSeconds(off.Left(now) ?? 0))), CancelOff);
        if (notices.Count > 0 && panel is null && !warn && calm == Calm.None) return (starred.Contains(notices.Peek()) ? "\uE734" : "\uE946", notices.Peek(), TellClick(notices.Peek())); if (awayTell && away.View.Count > 0 && panel is null && !warn && calm == Calm.None) return ("\uEA8F", AwayText, OpenAway); if (up || !settings.Island) return null;
        var pick = Island.Pick([off.Left(now) is { } l ? new(ActivityKind.Shutdown, Left: l) : default, TimerLeft is { } t && t > TimeSpan.Zero ? new(ActivityKind.Timer, Left: t.TotalSeconds) : default, settings.Follow && folders.Now.Active > 0 ? new(ActivityKind.Download) : default,
            !settings.Charge && Stage.Now - chargeAt < 4 ? new(ActivityKind.Charge) : default, awake.On && Stage.Now - awakeShown < 6 ? new(ActivityKind.Awake) : default]); string Left() => Countdown.Text(TimeSpan.FromSeconds(pick.Left));
        return pick.Kind switch {
            ActivityKind.Shutdown => ("\uE7E8", Left(), () => ShowBar(() => Open(new("off", layout.Bar.X + layout.Bar.W / 2, 340, OffRows)))), ActivityKind.Timer => ("\uE916", Left(), () => ShowBar(OpenTimer)),
            ActivityKind.Download => ("\uE896", (folders.Now.Name.Length > 0 ? Short(folders.Now.Name, 28) + "  " : "") + Downloads.Weight(folders.Now.Bytes, L.English), () => ShowBar(() => Open(new("off", layout.Bar.X + layout.Bar.W / 2, 340, OffRows)))),
            ActivityKind.Charge => ("\uEA93", L.Percent(powerLevel), null), ActivityKind.Awake => ("\uE7B3", L.T("Le PC reste éveillé"), null), _ => null };
    }
    bool BarUp => st.Wanted || st.Shown && lastE > 0.02f;
    static string Short(string s, int n) => s.Length <= n ? s : s[..(n - 1)].TrimEnd() + "…";
    /// Quelque chose doit rester affiche alors que la barre est descendue.
    bool KeepUp => islandOut > 0 || IslandNow() is not null || !suspended && !native.Peeking && (DropAway || Sucking) || PetKeeps || PongOn || PetPlays || OrbKeeps;
    bool ToolsBusy => OrbMoves || PongOn || PetMoves || PetAlone && PetListens && PetNods && PetBass > 0.05f || noteSliding || islandOut is > 0 and < 1 || (islandOut > 0) != (IslandNow() is not null) || DropAway || Sucking || islandShape.W > 0 && Rect(islandShape).Contains(Pointer);
    bool ToolsHold => st.Shown && (petHead.Width > 0 && !PetKeeps && petHead.Contains(Pointer) || dropShape.W > 0 && !DropAway && Rect(dropShape).Contains(Pointer)) || fileOver || Charging || holdingDrop || pressPet || petThrown || play is not null && playAsked && !playedOut || pressFile is not null || wiping;
    void StepIsland(Scene scene, float dt) {
        var now = IslandNow(); if (now is { } n) islandWas = n; float k = st.AnimSeconds <= 0 ? 1 : dt / 0.32f; islandOut = Math.Clamp(islandOut + (now is null ? -k * 1.6f : k), 0, 1); if (suspended || native.Peeking) islandOut = 0;
        if (notices.Count > 0 && now is { } m && m.Text == notices.Peek()) { if (noticeFrom < 0) noticeFrom = Stage.Now; else if (Stage.Now - noticeFrom > 4.5) { notices.Dequeue(); noticeFrom = -1; } } else noticeFrom = -1;
        bool noted = StepNote(dt, st.AnimSeconds <= 0); if (islandOut <= 0) { islandShape = default; return; }
        float e = 1 - MathF.Pow(1 - islandOut, 3), h = noted ? noteH : 40 * S, w = (noted ? noteW : paint.Measure(Digits0(islandWas.Text), 14 * S, true) + 62 * S) * Mix(0.35f, 1, e), W = st.Win.Bounds.Width, H = st.Win.Bounds.Height; bool up = BarUp;
        bool pet = settings.Pet != "aucun" && !quiet && panel is null && MathF.Abs(W / 2 - layout.Status.X - 26 * S) < w / 2 + 36 * S; float y = up ? layout.Bar.Y - Mix(-10, h + (pet ? 64 : 14) * S, e) : settings.IslandTop ? Mix(-h - 26 * S, 10 * S, e) : H - Mix(-30 * S, h + 14 * S, e); islandShape = new((W - w) / 2, y, w, h, h / 2); scene.Shapes.Add(islandShape);
    }
    /// Meme largeur quel que soit le chiffre : l'ile ne tremble pas a chaque seconde.
    static string Digits0(string s) => string.Concat(s.Select(c => char.IsDigit(c) ? '0' : c));
    void PaintIsland(bool dark, Color4 ink) {
        if (islandShape.W <= 0) return; float a = Math.Clamp((islandOut - 0.5f) * 2, 0, 1); Backdrop(islandShape, dark, 0.8f); var r = Rect(islandShape); if (a <= 0) return; paint.Clip(r); if (note is not null) { PaintNote(ink, a); paint.Unclip(); return; }
        paint.Text(islandWas.Glyph, new(r.X + 14 * S, r.Y, 24 * S, r.Height), 16 * S, ink with { A = a }, Align.Center, glyph: true); paint.Text(islandWas.Text, new(r.X + 44 * S, r.Y, MathF.Max(1, r.Width - 58 * S), r.Height), 14 * S, ink with { A = a }, Align.Left, true); paint.Unclip();
    }

    // --- Etagere et captures ----------------------------------------------------------------
    bool fileOver, droppedHere; string? pressFile; PointF pressFileAt; readonly Dictionary<string, (ID2D1Bitmap? Image, int W, int H)> thumbs = new(StringComparer.OrdinalIgnoreCase);
    void OverFiles(bool on) { fileOver = on; if (on && !suspended && !native.Peeking) { Appear(); if (panel is not { Id: "shelf" }) OpenShelf(); } }
    internal void DropFiles(string[] paths) { if (paths is [var one] && IsStyle(one)) { ReadStyle(one); return; } droppedHere = true; int n = shelf.Add(paths); if (n > 0) Award("etagere", n); if (!st.Shown) Appear(); if (panel is { Id: "shelf" } p && !closing) p.Update(); else OpenShelf(); }
    internal void OpenShelf() => Open(new("shelf", panel?.Anchor ?? layout.Bar.X + layout.Bar.W / 2, 360, ShelfRows));
    List<Row> ShelfRows() {
        List<Row> rows = [new() { Header = true, Text = L.T("Étagère"), Detail = shelf.Items.Count > 0 ? L.T("clic droit : retirer") : null }];
        if (shelf.Items.Count == 0) rows.Add(new() { Text = L.T(fileOver ? "Lâche ici" : "Glisse un fichier sur la barre"), Glyph = "\uE8B7" });
        foreach (var f in shelf.Items) { LoadIcon(f); rows.Add(new() { Text = Path.GetFileName(f.TrimEnd('\\')), IconId = f, Drag = f, Click = () => { ClosePanel(); Apps.Open(f); } }); }
        if (shelf.Items.Count > 0) { rows.Add(new() { Text = L.T("Envoyer au téléphone"), Glyph = "\uE8EA", Click = OpenPhone }); rows.Add(new() { Text = L.T("Vider l'étagère"), Glyph = "\uE74D", Click = () => { shelf.Clear(); panel?.Update(); } }); }
        if (folders.Shots is { Count: > 0 } shots) { rows.Add(new() { Header = true, Text = L.T("Dernières captures") }); foreach (var c in shots.Chunk(3)) rows.Add(new() { Files = c, Tall = 82 }); } return rows;
    }
    /// Petite image d'un fichier, lue hors du thread d'affichage.
    (ID2D1Bitmap? Image, int W, int H) Thumb(string path, int most) {
        string k = most + path; if (thumbs.TryGetValue(k, out var t)) return t; if (thumbs.Count > 60) { foreach (var o in thumbs.Values) o.Image?.Dispose(); thumbs.Clear(); } thumbs[k] = default;
        Task.Run(() => { try {
            using var b = new Bitmap(path); float z = MathF.Min(1, most / (float)Math.Max(b.Width, b.Height)); int w = Math.Max(1, (int)(b.Width * z)), h = Math.Max(1, (int)(b.Height * z)); using var s = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(s)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality; g.DrawImage(b, 0, 0, w, h); }
            var d = s.LockBits(new(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.ReadOnly, s.PixelFormat); var px = new byte[w * h * 4]; System.Runtime.InteropServices.Marshal.Copy(d.Scan0, px, 0, px.Length); s.UnlockBits(d); st.Post(() => { if (thumbs.TryGetValue(k, out var had) && had.Image is null) thumbs[k] = (paint.Bitmap(px, w, h), w, h); });
        } catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException or System.Runtime.InteropServices.ExternalException or OutOfMemoryException) { } }); return default;
    }
    void PaintFiles(IReadOnlyList<string> files, RectangleF r, float a, Color4 ink) {
        int over = PartAt(r, 3, Pointer); for (int i = 0; i < files.Count; i++) {
            var c = RectangleF.Inflate(Part(r, i, 3), -4 * S, -4 * S); paint.Fill(c, 9 * S, ink with { A = (i == over ? 0.24f : 0.12f) * a }); var t = Thumb(files[i], 360); if (t.Image is null) continue;
            float k = MathF.Min((c.Width - 6 * S) / t.W, (c.Height - 6 * S) / t.H), w = t.W * k, h = t.H * k; paint.Spread(t.Image, new(c.X + (c.Width - w) / 2, c.Y + (c.Height - h) / 2, w, h), 6 * S, a);
        }
    }
    string? FileAt(PointF p) { if (panel is not { Id: "shelf" } || closing || !Viewport.Contains(p)) return null; foreach (var (_, row, r) in RowRects()) if (r.Contains(p)) return row.Drag ?? (row.Files is { } f && PartAt(r, 3, p) is var i && i < f.Count ? f[i] : null); return null; }
    void StepFile(PointF p) {
        if (pressFile is not { } f || MathF.Abs(p.X - pressFileAt.X) + MathF.Abs(p.Y - pressFileAt.Y) < 9 * S || TestPointer is not null) return; bool shot = !shelf.Items.Contains(f); pressFile = null; droppedHere = false;
        // Hors de l'image en cours : le glisser de Windows a sa propre boucle.
        st.Post(() => { Native.ReleaseCapture(); bool ok = st.Nested(() => DragFiles.Out(f)); fileOver = false; if (ok && !droppedHere && shot) Award("capture"); });
    }

    // --- Envoi au telephone --------------------------------------------------------------------
    int phoneTry;
    void OpenPhone() {
        StopPhone(); phoneFailed = false; int me = ++phoneTry; var list = shelf.Items.ToList(); var at = TestPointer is null ? null : System.Net.IPAddress.Loopback; bool en = L.English;
        Task.Run(() => { var got = PhoneShare.Start(list, en, at); st.Post(() => { if (me != phoneTry || panel is not { Id: "phone" } p || closing) { got?.Dispose(); return; } phone = got; phoneFailed = got is null; phoneCode = got is null ? null : new(got.Url); p.Update(); }); }); Open(new("phone", panel?.Anchor ?? layout.Bar.X + layout.Bar.W / 2, 320, PhoneRows));
    }
    void StopPhone() { phoneTry++; phone?.Dispose(); phone = null; phoneCode = null; if (panel is { Id: "phone" }) ClosePanel(); }
    List<Row> PhoneRows() {
        List<Row> rows = [new() { Header = true, Text = L.T("Envoyer au téléphone") }]; if (phone is null) { rows.Add(new() { Text = L.T(phoneFailed ? "Aucun fichier, ou pas de réseau" : "Chargement…"), Glyph = phoneFailed ? "\uE946" : "\uE895" }); return rows; }
        rows.Add(new() { Tall = 236, Draw = PaintQr }); rows.Add(new() { Text = L.T("Scanne, sur le même Wi-Fi"), Glyph = "\uE701" }); rows.Add(new() { Text = L.T("Se ferme dans {0}", Countdown.Text(phone.End - DateTime.UtcNow)), Glyph = "\uE916" }); rows.Add(new() { Text = L.T("Arrêter le partage"), Glyph = "\uE71A", Click = StopPhone }); return rows;
    }
    void PaintQr(RectangleF r, float a, Color4 ink) {
        if (phoneCode is not { } q) return; float m = MathF.Max(1, MathF.Floor(216 * S / (q.Size + 6))), side = m * (q.Size + 6), x0 = MathF.Round(r.X + (r.Width - side) / 2), y0 = MathF.Round(r.Y + (r.Height - side) / 2); paint.Fill(new(x0, y0, side, side), 12 * S, new(1, 1, 1, a));
        for (int y = 0; y < q.Size; y++) for (int x = 0; x < q.Size; x++) if (q[x, y]) { int n = x; while (x + 1 < q.Size && q[x + 1, y]) x++; paint.Fill(new(x0 + (n + 3) * m, y0 + (y + 3) * m, (x - n + 1) * m, m), 0, new(0, 0, 0, a)); }
    }

    // --- Extinction, veille, mini-fenetre ------------------------------------------------------------
    void CancelOff() { off.Cancel(); if (panel is { Id: "off" }) panel.Update(); else if (panel is { Id: "offwarn" }) ClosePanel(); }
    List<Row> WarnRows() => [new() { Header = true, Text = L.T("Extinction dans {0}", Countdown.Text(TimeSpan.FromSeconds(off.Left(DateTime.UtcNow) ?? 0))) }, new() { Text = L.T("Annuler"), Glyph = "\uE711", Click = CancelOff }];
    static string Span(int m) => m < 60 ? $"{m} min" : $"{m / 60} h";
    List<Row> OffRows() {
        Cell M(int m) => new(Span(m), () => { off.In(TimeSpan.FromMinutes(m), DateTime.UtcNow); if (DateTime.Now.Hour < 5) Award("nuit"); panel?.Update(); }); var left = off.Left(DateTime.UtcNow);
        List<Row> rows = [new() { Header = true, Text = L.T("Extinction programmée"), Detail = left is { } l ? Countdown.Text(TimeSpan.FromSeconds(l)) : null }, new() { Cells = [M(15), M(30), M(60), M(120), M(180)] },
            new() { Text = L.T("Après le téléchargement"), Glyph = "\uE896", Selected = off.AfterDownload, Detail = off.AfterDownload ? folders.Now.Active > 0 ? Downloads.Weight(folders.Now.Bytes, L.English) : L.T("J'attends qu'il commence") : null, Click = () => { off.WhenDownloaded(); panel?.Update(); } }];
        if (off.Armed) rows.Add(new() { Text = L.T("Annuler l'extinction"), Glyph = "\uE711", Click = CancelOff }); return rows;
    }
    List<Row> AwakeRows() {
        void Go(int? m) { awake.Start(m is { } x ? TimeSpan.FromMinutes(x) : null, DateTime.UtcNow); awakeShown = Stage.Now; panel?.Update(); } List<Row> rows = [new() { Header = true, Text = L.T("PC éveillé"), Detail = !awake.On ? null : awake.Until is { } u ? Countdown.Text(u - DateTime.UtcNow) : L.T("Sans limite") }, new() { Cells = [new(Span(30), () => Go(30)), new(Span(60), () => Go(60)), new(Span(120), () => Go(120))] }, new() { Text = L.T("Sans limite"), Glyph = "\uE945", Click = () => Go(null) }];
        if (awake.On) rows.Add(new() { Text = L.T("Laisser le PC dormir"), Glyph = "\uE708", Click = () => { awake.Stop(); panel?.Update(); } }); rows.Add(new() { Text = L.T("S'arrête seul à 15 % de batterie"), Glyph = "\uE851" }); return rows;
    }
    internal void OpenMini(nint window) { ClosePanel(); mini?.Dispose(); mini = MiniWindow.Open(window, st.Screen, (int)(settings.MiniWidth * st.Scale), f => st.Nested(f)); if (mini is not null) { var m = mini; m.Closed += () => { int w = (int)(m.LastWidth / st.Scale); if (w >= 160) { settings.MiniWidth = w; settings.Clamp(); dirtySettings = true; } }; Award("mini"); } }
    List<Row> MiniRows() {
        List<Row> rows = [new() { Header = true, Text = L.T("Mini-fenêtre") }, .. apps.Entries.SelectMany(e => e.Windows.Select(w => new Row { Text = w.Title, IconId = e.AppId, Click = () => OpenMini(w.Handle) }))]; if (rows.Count == 1) rows.Add(new() { Text = L.T("Aucune fenêtre ouverte"), Glyph = "\uE946" });
        if (mini is { Alive: true }) rows.Add(new() { Text = L.T("Fermer la mini-fenêtre"), Glyph = "\uE8BB", Click = () => { mini?.Dispose(); mini = null; ClosePanel(); } }); return rows;
    }
    Row Sub(string text, string glyph, string? detail, string id, Func<List<Row>> rows, float width = 340) => new() { Text = text, Glyph = glyph, Detail = detail, Click = () => Open(new(id, panel?.Anchor ?? layout.Bar.X, width, rows)) };
    List<Row> ToolRows() => [new() { Header = true, Text = L.T("Outils") }, new() { Text = L.T("Étagère"), Glyph = "\uE8B7", Detail = shelf.Items.Count > 0 ? $"{shelf.Items.Count}" : null, Click = OpenShelf }, Sub(L.T("Mini-fenêtre"), "\uE8A7", mini is { Alive: true } ? L.T("Oui") : null, "mini", MiniRows),
        Sub(L.T("Extinction programmée"), "\uE916", off.Left(DateTime.UtcNow) is { } l ? Countdown.Text(TimeSpan.FromSeconds(l)) : null, "off", OffRows), Sub(L.T("PC éveillé"), "\uE7B3", awake.On ? L.T("Oui") : null, "awake", AwakeRows), new() { Text = L.T("Dessiner dans la buée"), Glyph = "\uE76D", Click = OpenFog }];
    /// Lignes ajoutees au menu d'une appli.
    IEnumerable<Row> MoreAppRows(AppEntry e) {
        if (e.Windows.Count > 0) yield return new() { Text = L.T("Mini-fenêtre"), Glyph = "\uE8A7", Click = () => OpenMini((e.Windows.FirstOrDefault(w => w.Active) ?? e.Windows[0]).Handle) };
        if (e.Windows.FirstOrDefault(w => Native.IsHungAppWindow(w.Handle)) is not { } hung) { sure = 0; yield break; }
        yield return new() { Text = L.T(sure == hung.Handle ? "Sûr ? Clique encore" : "Forcer la fermeture"), Glyph = "\uE7BA", Detail = sure == hung.Handle ? null : L.T("bloquée"), Click = () => { if (sure != hung.Handle) { sure = hung.Handle; panel?.Update(); return; } sure = 0; ClosePanel(); Tools.Power.Kill(hung.Handle); apps.Invalidate(); } };
    }
    nint sure;

    // --- Souris -----------------------------------------------------------------------------------------
    bool ToolsDown(PointF p) {
        if (OrbDown(p)) return true;
        if (islandShape.W > 0 && Rect(islandShape).Contains(p)) { islandPress = true; Native.SetCapture(st.Win.Handle); return true; }
        if (PongDown(p)) return true;
        if (panel is not null && Rect(panelShape).Contains(p)) { if (FogDown(p)) return true; if (FileAt(p) is { } f) { pressFile = f; pressFileAt = p; Native.SetCapture(st.Win.Handle); return true; } return false; }
        return PetDown(p);
    }
    bool ToolsUp(PointF p) {
        if (OrbUp(p)) return true;
        if (islandPress) { islandPress = false; Native.ReleaseCapture(); if (Rect(islandShape).Contains(p)) islandWas.Click?.Invoke(); return true; }
        if (pressFile is { } f) { pressFile = null; Native.ReleaseCapture(); if (FileAt(p) == f) { if (panel!.Rows.FirstOrDefault(r => r.Drag == f) is { } row) row.Click?.Invoke(); else { ClosePanel(); Apps.Open(f); } } return true; }
        return PetUp();
    }
    bool ToolsRight(PointF p) { if (panel is not { Id: "shelf" } || RowAt(p) is not (>= 0 and var i) || panel.Rows[i].Drag is not { } f) return false; shelf.Remove(f); panel.Update(); return true; }
    void ToolsLost() { islandPress = orbPress = false; pressFile = null; PetUp(false); }
}
