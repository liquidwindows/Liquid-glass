using LiquidWindows.Core;
using LiquidWindows.Glass;
using LiquidWindows.Shell;
using LiquidWindows.SystemState;
using Vortice.Direct2D1;
using Color4 = LiquidWindows.Ui.Ink;

namespace LiquidWindows.Ui;

/// Musique de la 1.3 : contours a la couleur de la pochette, grand lecteur, annonce, historique, paroles et arret programme.
sealed partial class BarUi {
    static readonly Rgb White = new(1, 1, 1);
    ID2D1Bitmap? cover, oldCover, back; bool backDark; int coverId = -1; double flipAt = -9, songWave; float spin, spinSpeed;
    // --- Pochette et couleurs ------------------------------------------------------
    Rgb a0 = White, b0 = White, a1 = White, b1 = White; float rim, beat, front, blend = 1; bool sweeping; public float RimForce => rim; public (Rgb A, Rgb B) RimColors => (a1, b1); public bool Sweeping => sweeping; public float Spin => spin;
    void SwapCover(Track t) {
        coverId = t.CoverId; oldCover?.Dispose(); oldCover = cover; back?.Dispose(); back = null; cover = null; if (t.Cover is not { } px) return;
        cover = paint.Bitmap(px, Track.CoverPx); tint = CoverTint.Pick(px); if (settings.CoverFlip && !quiet && st.AnimSeconds > 0) flipAt = Stage.Now;
        var (a, b) = Palette.Two(px); if (rim < 0.03f) { (a0, b0, a1, b1, sweeping, blend) = (a, b, a, b, false, 1); return; }
        // Changement en plein changement : on repart de la couleur affichee.
        float k = sweeping ? 1 : blend; (a0, b0, a1, b1) = (a0.To(a1, k), b0.To(b1, k), a, b); blend = 0; front = 0; sweeping = settings.RimWave && st.Shown && !quiet && st.AnimSeconds > 0; if (sweeping) { waves.Emit(0.9f); songWave = Stage.Now + 2.5; }
    }
    void StepMusic(float dt, double now) {
        if (track is { } t && t.CoverId != coverId) SwapCover(t); bool play = track is { Playing: true }, fx = !quiet && st.AnimSeconds > 0; float jump = st.AnimSeconds > 0 ? dt : 1;
        rim += ((settings.Rim && play && cover is not null && !quiet ? 1 : 0) - rim) * MathF.Min(1, jump * 4); if (rim < 0.01f && !play) rim = 0;
        float hit = fx && settings.RimBeat && Song ? TestBass ?? bass.Level : 0; beat = hit > beat ? hit : MathF.Max(0, beat - dt * 3.5f);
        if (sweeping) { front += dt * BassWaves.Speed * S; if (front > st.Win.Bounds.Width) { sweeping = false; blend = 1; } } else blend = MathF.Min(1, blend + jump * 1.4f);
        Rgb x0 = a0, y0 = b0, x1 = a1, y1 = b1; if (!sweeping) { x0 = x1 = a0.To(a1, blend); y0 = y1 = b0.To(b1, blend); } if (!settings.RimDuo) { y0 = x0; y1 = x1; }
        float force = rim * settings.RimPower * (settings.RimBeat ? 0.64f + 0.45f * beat : 0.75f); float phase = fx && settings.RimDuo ? (float)(now * 0.55 % (2 * Math.PI)) : 0;
        st.Glass.Rim = new(x0, y0, x1, y1, MathF.Min(1, force), phase, sweeping ? front : 1e6f, waveFrom);
        spinSpeed += ((settings.Vinyl && play && fx ? 1 : 0) - spinSpeed) * MathF.Min(1, dt * 1.6f); if (spinSpeed < 0.004f && !play) spinSpeed = 0; spin = settings.Vinyl ? (spin + dt * spinSpeed * 1.9f) % (2 * MathF.PI) : 0;
        if (swiping) swipeX = Pointer.X - swipeFrom; else swipeX += (0 - swipeX) * MathF.Min(1, dt * 14);
        st.Glass.Progress = settings.RimProgress && !quiet && track is { Duration: > 0 } d && player.Shape is { } s && player.Usable ? (Swell(Moved(s)), (float)(d.Now / d.Duration), 1) : default;
        sys.MixerOn = InCinema || panel is { Id: "mixer" or "big" } && !closing || hover.Kind == HitKind.Media && settings.PlayerWheel || sleep.Near(DateTime.UtcNow);
        if (Stage.Now < announceUntil && (panel is not null && NearPlayer(panel.Id) || player.Free && player.Shape is { } on && Rect(on).Contains(Pointer))) announceUntil = Math.Max(announceUntil, now + 1.5);
        StepLyrics(dt);
    }
    /// Quelque chose bouge dans le lecteur, meme seul dans son coin.
    bool MusicBusy => quiet ? false : swiping || Stage.Now - flipAt < 0.7 || spinSpeed > 0.01f || rim is > 0.01f and < 0.99f || beat > 0.03f || track is { Playing: true } && (settings.Equalizer || rim > 0 && settings.RimDuo || lineShape.W > 0);
    /// Pochette, avec retournement au changement de morceau et rotation facon vinyle.
    void PaintCover(RectangleF r, float a, Color4 ink) {
        double t = (Stage.Now - flipAt) / 0.55; var b = cover; float sx = 1; if (t is >= 0 and < 1) { sx = MathF.Max(0.02f, MathF.Abs(MathF.Cos((float)t * MathF.PI))); if (t < 0.5 && oldCover is not null) b = oldCover; }
        float radius = settings.Vinyl ? r.Width / 2 : MathF.Min(0.22f * r.Width, 16 * S);
        if (b is null) { paint.Fill(r, radius, ink with { A = 0.18f * a }); paint.Text("\uE8D6", r, 0.4f * r.Width, ink with { A = a }, Align.Center, glyph: true); return; }
        paint.Cover(b, r, radius, a, sx, settings.Vinyl ? spin : 0); if (!settings.Vinyl) return;
        float h = r.Width * 0.2f; var hub = new RectangleF(r.X + (r.Width - h * sx) / 2, r.Y + (r.Height - h) / 2, h * sx, h); paint.Fill(hub, h / 2, new(0.05f, 0.06f, 0.08f, 0.8f * a)); float k = h * 0.36f; paint.Fill(new(r.X + (r.Width - k * sx) / 2, r.Y + (r.Height - k) / 2, k * sx, k), k / 2, new(1, 1, 1, 0.85f * a));
    }
    /// Pochette tres floue dans le verre du lecteur.
    void PaintBack(GlassShape s, float a, bool dark) {
        if (!settings.CoverBack || lastTrack?.Cover is not { } px || cover is null) return; if (back is null || backDark != dark) { back?.Dispose(); backDark = dark; back = paint.Bitmap(Palette.Blur(px, Track.CoverPx, 6, dark), 6); }
        float e = 1.5f * S; paint.Spread(back, RectangleF.Inflate(Rect(s), -e, -e), s.Radius - e, 0.72f * a);
    }
    float Band(int i) => TestBass is { } b ? b * (1 - 0.13f * i) : Song && !quiet ? bass.Bands[i] : 0; readonly float[] bars = new float[Equalizer.Bands];
    void PaintBars(RectangleF r, Color4 ink) {
        int n = Equalizer.Bands; float gap = r.Width * 0.1f, w = (r.Width - gap * (n - 1)) / n;
        for (int i = 0; i < n; i++) { bars[i] += (Band(i) - bars[i]) * 0.35f; float h = MathF.Max(w, r.Height * MathF.Min(1, bars[i])); paint.Fill(new(r.X + i * (w + gap), r.Bottom - h, w, h), w / 2, ink); }
    }
    bool BarsOn => settings.Equalizer && !quiet && st.AnimSeconds > 0 && track is { Playing: true };

    // --- Gestes sur le lecteur --------------------------------------------------------
    bool swiping; float swipeFrom, swipeX; public bool TestShift; bool ShiftDown => TestShift || TestPointer is null && Native.GetAsyncKeyState(0x10) < 0; double volumeUntil;
    float SwipeShift => Math.Clamp(swipeX * 0.3f, -16 * S, 16 * S);
    void StartSwipe(PointF p) { swiping = true; swipeFrom = p.X; Native.SetCapture(st.Win.Handle); }
    bool EndSwipe(PointF p) { if (!swiping) return false; swiping = false; Native.ReleaseCapture(); float d = p.X - swipeFrom; if (d < -45 * S) media.Next(); else if (d > 45 * S) media.Previous(); return true; }
    AppSound? PlayerSound => (track ?? lastTrack) is { App.Length: > 0 } t ? sys.Mixer.FirstOrDefault(m => m.Path is { } p && Players.Owns(t.App, p)) : null;
    void PlayerVolume(float v) { if (PlayerSound is not { } s) return; sys.SetApp(s.Key, Math.Clamp(v, 0, 1), false); volumeUntil = Stage.Now + 1.3; }
    bool ShowsVolume => Stage.Now < volumeUntil && PlayerSound is not null; string VolumeText => "Volume " + L.Percent((PlayerSound?.Volume ?? 0) * 100);

    // --- Annonce et historique ----------------------------------------------------------
    double announceUntil; string lastSong = ""; SongLog? songs; public SongLog Songs => songs ??= new(Path.Combine(Path.GetDirectoryName(settingsPath)!, "morceaux.json")); public bool Announcing => Stage.Now < announceUntil;
    void StepSong() {
        if (track is not { Playing: true, Web: false } t) return; string key = t.Title + "\n" + t.Artist; if (key == lastSong) return; bool first = lastSong.Length == 0; lastSong = key;
        if (settings.SongHistory) Songs.Add(t.Title, t.Artist, DateTime.UtcNow); if (!first && settings.Announce && !st.Shown && !Full && !InCinema) announceUntil = Stage.Now + 5;
    }
    void SaveSongs() { if (songs is { Dirty: true }) try { songs.Save(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Console.Error.WriteLine($"historique : {e.Message}"); } }
    List<Row> SongRows() {
        List<Row> rows = [new() { Header = true, Text = L.T("Derniers morceaux") }]; if (Songs.Songs.Count == 0) rows.Add(new() { Text = settings.SongHistory ? L.T("Rien pour l'instant") : L.T("L'historique est désactivé"), Glyph = "\uE81C" });
        rows.AddRange(Songs.Songs.Select(s => new Row { Text = s.Title, Detail = s.Artist, Glyph = "\uE8D6", Click = Then(() => Apps.Open("spotify:search:" + Uri.EscapeDataString($"{s.Title} {s.Artist}"))) })); if (Songs.Songs.Count > 0) rows.Add(new() { Text = L.T("Tout effacer"), Glyph = "\uE74D", Click = () => { Songs.Clear(); panel?.Update(); } }); return rows;
    }
    // --- Paroles ----------------------------------------------------------------------------
    const float Bigger = 0.42f; readonly Lyrics lyrics = new(); public Lyrics LyricStore => lyrics; LyricLine? line; float lineWidth, lineShift; float[] wordWidth = []; double lineTime; GlassShape lineShape; float wordSize;
    public string Line => lineShape.W > 0 ? line?.Text ?? "" : ""; public float WordGrow(int i) => line is { } l && i < l.Words.Count ? l.Grow(i, lineTime) : 0; public double LineTime => lineTime;
    void StepLyrics(float dt) {
        lineShape = default; if (!settings.Lyrics || quiet || panel is not null || track is not { Playing: true } t || player.Shape is not { } s || !player.Usable) { lineWidth = 0; return; }
        lineTime = t.Now + settings.LyricShift; if (lyrics.For(t)?.LineAt(lineTime) is not { } now) { lineWidth = 0; return; } float size = 15.5f * settings.LyricSize * S;
        if (!ReferenceEquals(now, line) || size != wordSize) { line = now; wordSize = size; wordWidth = now.Words.Select(w => paint.Measure(w.Text, size, true)).ToArray(); lineShift = 0; }
        // La largeur tient compte du plus grand mot grossi : la goutte ne respire pas a chaque mot.
        float extra = settings.Karaoke && wordWidth.Length > 0 ? wordWidth.Max() * Bigger : 0, to = MathF.Min(wordWidth.Sum() + Space * (wordWidth.Length - 1) + extra + 38 * S, MathF.Min(680 * S, st.Win.Bounds.Width - 12)); lineWidth = lineWidth == 0 || st.AnimSeconds <= 0 ? to : lineWidth + (to - lineWidth) * MathF.Min(1, dt * 14);
        s = Moved(s); float h = size * 2 + 13 * S, x = Math.Clamp(s.X + s.W / 2 - lineWidth / 2, 6, st.Win.Bounds.Width - lineWidth - 6), y = s.Y - h - PanelGap * S; if (y < 4) y = s.Bottom + PanelGap * S; lineShape = new(x, y, lineWidth, h, h / 2);
    }
    float Space => wordSize * 0.29f;
    /// Chaque mot grossit quand il est chante et pousse ses voisins ; ceux qui restent a chanter sont plus pales.
    void PaintLine(bool dark, Color4 ink) {
        if (lineShape.W <= 0 || line is not { } l) return; Backdrop(lineShape, dark, 1); bool grow = settings.Karaoke && st.AnimSeconds > 0; var box = RectangleF.Inflate(Rect(lineShape), -15 * S, 0); int n = wordWidth.Length;
        float all = Space * (n - 1), focus = 0; Span<float> g = n <= 64 ? stackalloc float[n] : new float[n]; for (int i = 0; i < n; i++) { g[i] = grow ? l.Grow(i, lineTime) : 0; if (l.Words[i].At <= lineTime + 0.09) focus = all + wordWidth[i] / 2 - Space * (n - 1); all += wordWidth[i] * (1 + Bigger * g[i]); }
        // Phrase trop longue : elle defile pour garder le mot chante au milieu.
        float want = all <= box.Width ? 0 : Math.Clamp(focus + Space * Math.Max(0, IndexAt(l)) - box.Width / 2, 0, all - box.Width); lineShift += (want - lineShift) * 0.14f;
        float x = all <= box.Width ? box.X + (box.Width - all) / 2 : box.X - lineShift, y = lineShape.Y + lineShape.H / 2; paint.Clip(RectangleF.Inflate(box, 9 * S, 0));
        for (int i = 0; i < n; i++) { float w = wordWidth[i] * (1 + Bigger * g[i]); if (x + w > box.X - 20 * S && x < box.Right + 20 * S) paint.Word(l.Words[i].Text, new(x + w / 2, y), wordWidth[i], wordSize, 1 + Bigger * g[i], ink with { A = ink.A * (grow ? 0.55f + 0.45f * l.Sung(i, lineTime) : 1) }); x += w + Space; }
        paint.Unclip();
    }
    int IndexAt(LyricLine l) { int k = 0; for (int i = 0; i < l.Words.Count; i++) if (l.Words[i].At <= lineTime + 0.09) k = i; return k; }
    List<Row> LyricRows() {
        List<Row> rows = [new() { Header = true, Text = L.T("Paroles") }, Toggle(L.T("Afficher les paroles"), "\uED1E", () => settings.Lyrics, v => settings.Lyrics = v), new() { Text = L.T("Titre, artiste, durée envoyés à LRCLIB"), Glyph = "\uE946" }]; if (!settings.Lyrics) return rows;
        rows.AddRange([Toggle(L.T("Le mot chanté grossit"), "\uE8E8", () => settings.Karaoke, v => settings.Karaoke = v),
            new() { Text = L.T("Taille"), Glyph = "\uE8E9" }, new() { Glyph = "", Get = () => settings.LyricSize - 0.8f, Set = v => { settings.LyricSize = MathF.Round((0.8f + v) * 20) / 20; dirtySettings = true; }, Value = () => L.Percent(settings.LyricSize * 100) },
            new() { Text = L.T("Décalage"), Glyph = "\uE916", Detail = settings.LyricShift == 0 ? L.T("En retard : vers la droite") : L.T("Remettre à zéro"), Click = () => { settings.LyricShift = 0; dirtySettings = true; panel?.Update(); } }, new() { Glyph = "", Get = () => (settings.LyricShift + 1.5f) / 3, Set = v => { settings.LyricShift = MathF.Round((v * 3 - 1.5f) * 20) / 20; dirtySettings = true; }, Value = () => $"{settings.LyricShift:+0.00;-0.00;0} s" },
            new() { Text = track is { } t && lyrics.For(t) is { } l ? l.Exact ? L.T("Ce morceau : chaque mot est minuté") : L.T("Ce morceau : mots estimés") : L.T("Ce morceau : pas de paroles"), Glyph = "\uE8D6" }]); return rows;
    }

    // --- Arret programme -----------------------------------------------------------------------
    readonly SleepFade sleep = new(); public SleepFade Sleep => sleep; string? sleepKey;
    void StepSleep() {
        if (sleep.End is null) return; var now = DateTime.UtcNow; if (sleep.Near(now)) { sys.MixerOn = true; if (PlayerSound is { } s) sleepKey = s.Key; }
        var (v, pause) = sleep.Step(now, track is { Playing: true }, PlayerSound?.Volume); if (v is { } x && sleepKey is { } k) sys.SetApp(k, x, null); if (pause) media.Pause();
    }
    /// Marche aussi session verrouillee ou ecran eteint : c'est la qu'il sert.
    internal void StopSleep(DateTime? next = null) { var v = next is { } n ? sleep.Start(n) : sleep.Cancel(); if (v is { } x && sleepKey is { } k) sys.SetApp(k, x, null); Watch(st.Shown); panel?.Update(); }
    string? SleepText => sleep.End is { } e ? Countdown.Text(e - DateTime.UtcNow) : null;
    List<Row> SleepRows() {
        Cell M(int m) => new($"{m}", () => StopSleep(DateTime.UtcNow.AddMinutes(m))); List<Row> rows = [new() { Header = true, Text = SleepText ?? L.T("Arrêt programmé"), Detail = sleep.End is null ? L.T("en minutes") : null }, new() { Cells = [M(15), M(30), M(45), M(60), M(90)] }, new() { Text = L.T("Le son baisse, puis la musique s'arrête"), Glyph = "\uE708" }];
        if (sleep.End is not null) rows.Add(new() { Text = L.T("Annuler"), Glyph = "\uE711", Click = () => StopSleep() }); return rows;
    }
    // --- Grand lecteur ----------------------------------------------------------------------------
    static bool NearPlayer(string id) => id is "player" or "big" or "sleep" or "songs" or "sources" or "effects" or "lyrics"; float? seekTo; float PlayerAnchor => player.Shape is { } s ? s.X + s.W / 2 : layout.Bar.X + layout.Bar.W / 2;
    void OpenBig() { seekTo = null; Open(new("big", PlayerAnchor, 330, BigRows)); }
    void OpenNear(string id, Func<List<Row>> rows) => Open(new(id, panel?.Anchor ?? PlayerAnchor, 340, rows));
    List<Row> BigRows() {
        if ((track ?? lastTrack) is not { } t) return [new() { Header = true, Text = L.T("Aucun morceau") }]; Track Now() => track ?? lastTrack ?? t;
        List<Row> rows = [new() { Art = true, Text = t.Title, Detail = t.Artist }];
        if (t.Duration > 0) rows.Add(new() { Glyph = "", Get = () => seekTo ?? (float)(Now().Now / Math.Max(1, Now().Duration)), Set = v => { if (Now().CanSeek) seekTo = v; }, Done = () => { if (seekTo is { } v) media.Seek(v * Now().Duration); seekTo = null; }, Value = () => Timeline.Text(seekTo is { } v ? v * Now().Duration : Now().Now) });
        Cell C(string g, Action? a, bool on = false) => new(g, a, on, a is null, true);
        rows.Add(new() { Cells = [C("\uE8B1", t.CanShuffle ? () => { media.Shuffle(!Now().Shuffle); panel?.Update(); } : null, t.Shuffle), C("\uF8AC", t.CanPrev ? media.Previous : null), C(t.Playing ? "\uF8AE" : "\uF5B0", () => { media.Toggle(); panel?.Update(); }), C("\uF8AD", t.CanNext ? media.Next : null), C(t.Repeat == 1 ? "\uE8ED" : "\uE8EE", t.CanRepeat ? () => { media.SetRepeat((Now().Repeat + 2) % 3); panel?.Update(); } : null, t.Repeat != 0)] });
        if (PlayerSound is not null) rows.Add(new() { Glyph = PlayerSound is { Muted: true } ? "\uE74F" : "\uE995", GlyphClick = () => { if (PlayerSound is { } s) sys.SetApp(s.Key, null, !s.Muted); }, Get = () => PlayerSound is { Muted: false } s ? s.Volume : 0, Set = PlayerVolume });
        rows.Add(CinemaRow()); if (media.Sources.Count > 1) rows.Add(new() { Text = L.T("Lecteur"), Detail = L.T(Players.Name(t.App)), Glyph = "\uE8AB", Click = () => OpenNear("sources", SourceRows) });
        rows.Add(new() { Text = L.T("Arrêt programmé"), Detail = SleepText, Glyph = "\uE708", Click = () => OpenNear("sleep", SleepRows) }); rows.Add(new() { Text = L.T("Derniers morceaux"), Glyph = "\uE81C", Click = () => OpenNear("songs", SongRows) });
        rows.Add(new() { Text = L.T("Ouvrir {0}", L.T(Players.Name(t.App))), Glyph = "\uE8A7", Click = Then(OpenPlayerApp) }); rows.Add(new() { Text = L.T("Réglages du lecteur"), Glyph = "\uE713", Click = () => OpenNear("player", PlayerRows) }); return rows;
    }
    List<Row> SourceRows() => [new() { Header = true, Text = L.T("Lecteur") }, new() { Text = L.T("Automatique"), Glyph = "\uE895", Selected = media.Chosen is null, Detail = media.Chosen is null ? L.T("Choisi") : null, Click = () => { media.Choose(null); panel?.Update(); } },
        .. media.Sources.Select(s => new Row { Text = L.T(Players.Name(s.Id)), Glyph = "\uE8D6", Selected = media.Chosen == s.Id, Detail = media.Chosen == s.Id ? L.T("Choisi") : s.Playing ? L.T("En lecture") : null, Click = () => { media.Choose(s.Id); panel?.Update(); } })];
    void PaintArt(Row row, RectangleF r, float a, Color4 ink, Color4 soft) {
        float k = 158 * S; PaintCover(new(r.X + (r.Width - k) / 2 + SwipeShift, r.Y + 6 * S, k, k), a, ink); float y = r.Y + k + 14 * S; paint.Text(row.Text, new(r.X + 10 * S, y, r.Width - 20 * S, 26 * S), 17 * S, ink, Align.Center, true);
        paint.Text(row.Detail ?? "", new(r.X + 34 * S, y + 25 * S, r.Width - 68 * S, 20 * S), 13 * S, soft, Align.Center); if (BarsOn) PaintBars(new(r.Right - 34 * S, y + 26 * S, 24 * S, 16 * S), ink with { A = a });
    }
    // --- Reglages -------------------------------------------------------------------------------------
    List<Row> EffectRows() {
        List<Row> rows = [new() { Header = true, Text = L.T("Couleurs et effets") }, Toggle(L.T("Contours de la pochette"), "\uE790", () => settings.Rim, v => settings.Rim = v)];
        if (settings.Rim) { rows.Add(new() { Glyph = "", Get = () => (settings.RimPower - 0.3f) / 1.2f, Set = v => { settings.RimPower = MathF.Round((0.3f + v * 1.2f) * 20) / 20; dirtySettings = true; }, Value = () => L.Percent(settings.RimPower * 100) });
            rows.AddRange([Toggle(L.T("Battent avec les basses"), "\uE95E", () => settings.RimBeat, v => settings.RimBeat = v), Toggle(L.T("Deux couleurs qui tournent"), "\uE895", () => settings.RimDuo, v => settings.RimDuo = v), Toggle(L.T("Vague au nouveau morceau"), "\uE945", () => settings.RimWave, v => settings.RimWave = v)]); }
        rows.AddRange([Toggle(L.T("Progression sur le contour"), "\uE916", () => settings.RimProgress, v => settings.RimProgress = v), Toggle(L.T("Pochette floue en fond"), "\uE7B3", () => settings.CoverBack, v => settings.CoverBack = v), Toggle(L.T("Teinte unie en fond"), "\uE771", () => settings.PlayerTint, v => settings.PlayerTint = v),
            Toggle(L.T("Vinyle qui tourne"), "\uE93C", () => settings.Vinyl, v => settings.Vinyl = v), Toggle(L.T("Pochette qui se retourne"), "\uE7AD", () => settings.CoverFlip, v => settings.CoverFlip = v), Toggle(L.T("Égaliseur"), "\uE9E9", () => settings.Equalizer, v => settings.Equalizer = v)]); return rows;
    }
    IEnumerable<Row> MusicRows() => [Go(L.T("Couleurs et effets"), "\uE790", null, "effects", EffectRows), Toggle(L.T("Annoncer le morceau"), "\uE789", () => settings.Announce, v => settings.Announce = v), Toggle(L.T("Molette : son du lecteur"), "\uE995", () => settings.PlayerWheel, v => settings.PlayerWheel = v),
        Toggle(L.T("Tous les lecteurs"), "\uE8FD", () => settings.AllPlayers, v => settings.AllPlayers = v), Toggle(L.T("Garder les derniers morceaux"), "\uE81C", () => settings.SongHistory, v => settings.SongHistory = v), Go(L.T("Paroles"), "\uED1E", settings.Lyrics ? L.T("Oui") : L.T("Non"), "lyrics", LyricRows)];
}
