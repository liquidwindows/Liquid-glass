using System.Net.NetworkInformation;
using System.Text.Json;
using LiquidWindows.Core;
using LiquidWindows.Glass;
using LiquidWindows.Tools;
using Color4 = LiquidWindows.Ui.Ink;

namespace LiquidWindows.Ui;

/// Jeux et cours ajoutes pour la 2.0 : roulette, temps de jeu, succes, et les widgets horloge liquide, ping et prochain cours.
sealed partial class BarUi {
    GameShelf games = null!; Trophies trophies = new(); bool trophyDirty; public Trophies TrophiesNow => trophies; public GameShelf Games => games; string TrophyFile => Path.Combine(dataDir, "succes.json");
    bool trophyLocked;
    void LoadTrophies() {
        try { if (File.Exists(TrophyFile)) trophies = JsonSerializer.Deserialize<Trophies>(File.ReadAllText(TrophyFile)) ?? new(); trophies.Count ??= new(); trophies.Seen ??= new(); }
        catch (JsonException) { try { File.Copy(TrophyFile, TrophyFile + ".bak", true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { trophyLocked = true; } }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { trophyLocked = true; }
    }
    void SaveTrophies() { if (!trophyDirty || trophyLocked) return; trophyDirty = false; try { Directory.CreateDirectory(dataDir); File.WriteAllText(TrophyFile + ".tmp", JsonSerializer.Serialize(trophies)); File.Move(TrophyFile + ".tmp", TrophyFile, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Console.Error.WriteLine($"succes : {e.Message}"); } }
    void Award(string id, int n = 1) { if (!settings.Trophies || trophies.Has(id)) return; int had = trophies.At(id); var t = trophies.Add(id, n); if (trophies.At(id) != had) Won(t); }
    void Won(Trophy? t) { trophyDirty = true; if (t is not null) { Tell(L.T("Succès : {0}", L.T(t.Name)), true); SaveTrophies(); } }
    static string Gift(string? g) => g switch { "lunettes" => L.T("Lunettes"), "casque" => L.T("Casque"), "noeud" => L.T("Nœud papillon"), "couronne" => L.T("Couronne"), _ => "" };
    List<Row> TrophyRows() => [new() { Header = true, Text = L.T("Succès"), Detail = $"{Trophies.All.Count(t => trophies.Has(t.Id))} / {Trophies.All.Length}" }, .. Trophies.All.OrderByDescending(t => trophies.Has(t.Id)).Select(t => { bool won = trophies.Has(t.Id); return new Row { Tall = 50, Draw = (r, a, ink) => PaintTrophy(t, won, r, a, ink) }; })];
    void PaintTrophy(Trophy t, bool won, RectangleF r, float a, Color4 ink) {
        float dim = won ? 1 : 0.72f; var name = !won && t.Secret ? L.T("Succès secret") : L.T(t.Name); var what = !won && t.Secret ? L.T("À découvrir") : L.T(t.What); string n = won || t.Goal == 1 ? "" : t.Id.StartsWith("jeu") ? $"{trophies.At(t.Id) / 60} / {t.Goal / 60} h" : $"{trophies.At(t.Id)} / {t.Goal}";
        paint.Text(won ? "\uE735" : t.Secret ? "\uE72E" : "\uE734", new(r.X, r.Y, 44 * S, r.Height), 17 * S, won ? new(0.95f, 0.72f, 0.2f, a) : ink with { A = a * dim }, Align.Center, glyph: true); float w = t.Gift is not null ? 104 * S : n.Length == 0 ? 0 : 74 * S;
        paint.Text(name, new(r.X + 48 * S, r.Y + 5 * S, r.Width - 56 * S - w, 21 * S), 14 * S, ink with { A = a * dim }, Align.Left, true); paint.Text(what, new(r.X + 48 * S, r.Y + 25 * S, r.Width - 56 * S - w, 18 * S), 12 * S, ink with { A = a * 0.82f }); if (n.Length > 0) paint.Text(n, new(r.Right - w - 8 * S, r.Y + (t.Gift is null ? 0 : 5 * S), w, t.Gift is null ? r.Height : 21 * S), 12.5f * S, ink with { A = a * 0.82f }, Align.Right); if (t.Gift is not null) paint.Text(Gift(t.Gift), new(r.Right - w - 8 * S, r.Y + (n.Length == 0 ? 0 : 25 * S), w, n.Length == 0 ? r.Height : 18 * S), 12 * S, ink with { A = a * 0.82f }, Align.Right);
    }

    // --- Roulette --------------------------------------------------------------------------
    Roulette? wheel; double wheelAt; int lastPick = -1; IReadOnlyList<Game> wheelGames = []; IReadOnlyList<Game> GameList => wheel is null ? games.All ?? [] : wheelGames; bool Turning => wheel is not null && !Roulette.Done(Stage.Now - wheelAt); const float CoverCell = 92; public int WheelPick => wheel?.Pick ?? -1; public Action<Game>? TestLaunch;
    void OpenRoulette() { if (!Turning) wheel = null; games.Refresh(() => st.Post(() => panel?.Update())); Open(new("roulette", panel?.Anchor ?? layout.Bar.X + layout.Bar.W / 2, 420, RouletteRows)); }
    void SpinWheel() { if (Turning) return; wheel = null; wheelGames = games.All ?? []; int n = wheelGames.Count; if (n == 0) return; lastPick = Roulette.Draw(n, lastPick, Random.Shared); wheel = new(n, lastPick, Math.Max(2, 28 / n)); wheelAt = Stage.Now; Award("roulette"); panel?.Update(); }
    List<Row> RouletteRows() {
        List<Row> rows = [new() { Header = true, Text = L.T("Roulette des jeux") }]; if (games.All is null) { rows.Add(new() { Text = L.T("Chargement…"), Glyph = "\uE895" }); return rows; } if (GameList.Count == 0) { rows.Add(new() { Text = L.T("Aucun jeu trouvé (Steam, Epic, Riot)"), Glyph = "\uE946" }); return rows; }
        rows.Add(new() { Tall = 152, Draw = PaintRoulette }); bool done = wheel is not null && Roulette.Done(Stage.Now - wheelAt); if (done && wheel!.Pick < GameList.Count) { var g = GameList[wheel.Pick]; rows.Add(new() { Text = L.T("Jouer à {0}", g.Name), Glyph = "\uE768", Selected = true, Click = () => { ClosePanel(); (TestLaunch ?? GameShelf.Launch)(g); } }); }
        rows.Add(new() { Text = L.T(done ? "Relancer" : "Lancer la roulette"), Glyph = "\uE72C", Click = SpinWheel }); return rows;
    }
    void PaintRoulette(RectangleF r, float a, Color4 ink) {
        var g = GameList; if (g.Count == 0) return; double at = wheel is null ? 0 : st.AnimSeconds <= 0 ? wheel.At(99) : wheel.At(Stage.Now - wheelAt); float cell = CoverCell * S, mid = r.X + r.Width / 2, h = r.Height - 14 * S, w = h * 2 / 3; int first = (int)Math.Floor(at); paint.Clip(r);
        for (int k = -3; k <= 3; k++) {
            int i = first + k; float x = mid + (float)(i - at) * cell, near = Math.Clamp(1 - MathF.Abs(x - mid) / (cell * 2.6f), 0, 1), z = 0.8f + 0.2f * near * near, cw = w * z, ch = h * z; if (x + cw < r.X || x - cw > r.Right) continue; if (g.Count == 1 && i != first) continue;
            var game = g[((i % g.Count) + g.Count) % g.Count]; var c = new RectangleF(x - cw / 2, r.Y + (r.Height - ch) / 2, cw, ch); float o = a * (0.25f + 0.75f * near); var t = game.Cover is { } f ? Thumb(f, 400) : default;
            if (t.Image is not null) paint.Spread(t.Image, c, 9 * S, o); else { paint.Fill(c, 9 * S, ink with { A = 0.16f * o }); var words = game.Name.Split(' ', 3); for (int q = 0; q < words.Length; q++) paint.Text(words[q], new(c.X + 5 * S, c.Y + ch / 2 + (q - words.Length / 2f) * 18 * S, cw - 10 * S, 18 * S), 12 * S, ink with { A = o }, Align.Center, true); }
            if (wheel is not null && Roulette.Done(Stage.Now - wheelAt) && k == 0) paint.Outline(RectangleF.Inflate(c, 3 * S, 3 * S), 11 * S, 2 * S, ink with { A = a });
        }
        paint.Unclip();
    }

    // --- Temps de jeu ---------------------------------------------------------------------------
    int week; bool forget; double gameTick;
    void StepGames(bool real) {
        if (real) games.Step(settings.PlayTime); if (!real || Stage.Now < gameTick) return; gameTick = Stage.Now + 60; SaveTrophies(); int min = games.Time.All / 60; foreach (var id in new[] { "jeu10", "jeu100" }) if (min > trophies.At(id)) Award(id, min - trophies.At(id));
        if (!settings.PlayTime) return; var monday = PlayTime.Monday(DateTime.Now); string key = monday.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture); if (settings.WeekTold == key) return; bool first = settings.WeekTold.Length == 0; settings.WeekTold = key; dirtySettings = true; if (first) return;
        int s = games.Time.Total(monday.AddDays(-7), monday); if (s >= 60) Tell(L.T("Semaine dernière : {0} de jeu", PlayTime.Text(s))); else if (games.Time.All > 0) Award("pause");
    }
    List<Row> TimeRows() {
        var from = PlayTime.Monday(DateTime.Now).AddDays(7 * week); var to = from.AddDays(7); void Go(int d) { week = Math.Clamp(week + d, -52, 0); forget = false; panel?.Update(); } int total = games.Time.Total(from, to); string name = week == 0 ? L.T("Cette semaine") : week == -1 ? L.T("Semaine dernière") : from.ToString(L.English ? "MMM d" : "d MMM", L.Culture);
        List<Row> rows = [new() { Header = true, Text = L.T("Temps de jeu"), Detail = total > 0 ? PlayTime.Text(total) : null }, new() { Cells = [new("‹", () => Go(-1)), new(name, () => Go(-week)), new("›", () => Go(1))] }]; if (!settings.PlayTime) { rows.Add(new() { Text = L.T("Le compteur est désactivé"), Glyph = "\uE946" }); return rows; }
        if (total == 0) rows.Add(new() { Text = L.T("Rien pour l'instant"), Glyph = "\uE7FC" }); else { rows.Add(new() { Tall = 104, Draw = (r, a, ink) => PaintWeek(from, r, a, ink) }); rows.AddRange(games.Time.Top(from, to).Take(6).Select(g => new Row { Text = g.Name, Detail = PlayTime.Text(g.Seconds), Glyph = "\uE7FC" })); }
        if (games.Time.All > 0) rows.Add(new() { Text = L.T(forget ? "Sûr ? Clique encore" : "Tout effacer"), Glyph = "\uE74D", Click = () => { if (forget) games.Forget(); forget = !forget; panel?.Update(); } }); return rows;
    }
    void PaintWeek(DateTime from, RectangleF r, float a, Color4 ink) {
        var d = Enumerable.Range(0, 7).Select(i => games.Time.Total(from.AddDays(i), from.AddDays(i + 1))).ToArray(); float top = Math.Max(1, d.Max()), cell = r.Width / 7, w = 22 * S, room = r.Height - 30 * S;
        for (int i = 0; i < 7; i++) { float x = r.X + cell * i + (cell - w) / 2, h = d[i] == 0 ? 3 * S : MathF.Max(6 * S, room * d[i] / top); bool today = from.AddDays(i) == DateTime.Now.Date; paint.Fill(new(x, r.Y + 6 * S + room - h, w, h), MathF.Min(6 * S, h / 2), ink with { A = a * (d[i] == 0 ? 0.25f : today ? 1 : 0.6f) }); paint.Text(L.T("LMMJVSD")[i].ToString(), new(r.X + cell * i, r.Bottom - 22 * S, cell, 18 * S), 12 * S, ink with { A = a * (today ? 1 : 0.75f) }, Align.Center, today); }
    }
    List<Row> PlayRows() => [new() { Header = true, Text = L.T("Jeux") }, new() { Text = L.T("Roulette des jeux"), Glyph = "\uE8B1", Click = OpenRoulette }, new() { Text = L.T("Temps de jeu"), Glyph = "\uE916", Detail = games.Time.Total(PlayTime.Monday(DateTime.Now), DateTime.Now.AddDays(1)) is > 0 and var s ? PlayTime.Text(s) : null, Click = () => { week = 0; forget = false; Open(new("playtime", panel!.Anchor, 340, TimeRows)); } }, Sub(L.T("Succès"), "\uE734", $"{Trophies.All.Count(t => trophies.Has(t.Id))} / {Trophies.All.Length}", "trophies", TrophyRows, 360)];

    // --- Horloge liquide ----------------------------------------------------------------------------
    readonly int[] digitNow = [-1, -1, -1, -1], digitWas = [0, 0, 0, 0]; readonly double[] digitAt = new double[4]; public string? TestClock;
    void PaintLiquidClock(Core.GlassShape s, Color4 ink) {
        string t = TestClock ?? DateTime.Now.ToString("HHmm", System.Globalization.CultureInfo.InvariantCulture); float h = 32 * S, u = h / LiquidDigits.Tall, gap = 9 * S, dots = 13 * S, all = 4 * u + 2 * gap + dots + 2 * gap, x = s.X + (s.W - all) / 2, y = s.Y + (s.H - h) / 2; double now = Stage.Now;
        for (int i = 0; i < 4; i++) {
            int d = t[i] - '0'; if (d != digitNow[i]) { digitWas[i] = digitNow[i] < 0 ? d : digitNow[i]; digitNow[i] = d; digitAt[i] = now; } float k = st.AnimSeconds <= 0 ? 1 : (float)((now - digitAt[i]) / LiquidDigits.Melt); var p = LiquidDigits.Between(digitWas[i], d, k); var q = new PointF[p.Length]; for (int j = 0; j < p.Length; j++) q[j] = new(x + p[j].X * u, y + p[j].Y * u);
            paint.Path(q, (4.6f + 1.6f * MathF.Sin(Math.Clamp(k, 0, 1) * MathF.PI)) * S, ink); x += u + gap; if (i != 1) continue; float r = 2.6f * S; foreach (float f in new[] { 0.32f, 0.68f }) paint.Fill(new(x + dots / 2 - r - gap / 2 + 1 * S, y + h * f - r, 2 * r, 2 * r), r, ink); x += dots;
        }
    }

    // --- Ping --------------------------------------------------------------------------------------------
    double pingNext; int pinging; readonly List<int> pings = new(); public Func<int>? TestPing;
    void StepPing(bool real) {
        if (settings.Widget != "ping") { pings.Clear(); return; } if (TestPing is { } f) { AddPing(f()); return; } if (!real || !st.Shown || quiet || Stage.Now < pingNext || Interlocked.Exchange(ref pinging, 1) != 0) return; pingNext = Stage.Now + 3;
        Task.Run(async () => { int ms = -1; try { using var p = new Ping(); var r = await p.SendPingAsync("1.1.1.1", 1500).ConfigureAwait(false); if (r.Status == IPStatus.Success) ms = (int)r.RoundtripTime; } catch (Exception e) when (e is PingException or InvalidOperationException) { } pinging = 0; st.Post(() => AddPing(ms)); });
    }
    void AddPing(int ms) { pings.Add(ms); if (pings.Count > 24) pings.RemoveAt(0); if (ms is >= 0 and < 10) Award("ping"); }
    void PaintPing(RectangleF icon, RectangleF text, Color4 ink) {
        int ms = pings.Count > 0 ? pings[^1] : -2; int bars = ms < 0 ? 0 : ms < 30 ? 4 : ms < 60 ? 3 : ms < 110 ? 2 : 1; for (int i = 0; i < 4; i++) { float w = 5 * S, h = (7 + i * 5) * S; paint.Fill(new(icon.X + 5 * S + i * 8 * S, icon.Y + icon.Height / 2 + 11 * S - h, w, h), 2 * S, ink with { A = ink.A * (i < bars ? 1 : 0.28f) }); }
        TwoLines(ms >= 0 ? $"{ms} ms" : ms == -2 ? "…" : L.T("Pas de réseau"), ms < 0 ? "Ping" : L.T(ms < 30 ? "Excellent" : ms < 60 ? "Bon" : ms < 110 ? "Moyen" : "Lent"), text, ink, ms >= 0 ? 17 : 14);
    }

    // --- Prochain cours ---------------------------------------------------------------------------------------
    static readonly HttpClient web = new(Net.Handler()) { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 12_000_000 }; Lessons? lessons; IReadOnlyList<Lesson> soon = []; double lessonsNext, soonAt; int soonBusy; int lessonsBusy; bool lessonsFailed; string lessonNote = ""; public Lessons? TestLessons { set { lessons = value; soonAt = 0; } }
    static List<Lesson> Upcoming(Lessons l) { try { return l.Next(DateTime.Now, 6); } catch (Exception e) when (e is ArgumentException or OverflowException) { return []; } }
    /// Prochains cours, prepares hors du dessin et relus chaque minute.
    void StepSoon() { if (lessons is not { } l) { soon = []; return; } if (Stage.Now < soonAt || Interlocked.Exchange(ref soonBusy, 1) != 0) return; soonAt = Stage.Now + 60; Task.Run(() => { var r = Upcoming(l); soonBusy = 0; st.Post(() => { if (lessons == l) { soon = r; panel?.Update(); } }); }); }
    List<Lesson> SoonNow => soon.Where(x => x.End > DateTime.Now).ToList();
    void StepLessons(bool real) {
        if (settings.Widget == "cours" || panel is { Id: "lessons" }) StepSoon();
        if (settings.Lessons is not { } link) { return; } if (!real || settings.Widget != "cours" && panel is not { Id: "lessons" } || Stage.Now < lessonsNext || Interlocked.Exchange(ref lessonsBusy, 1) != 0) return; lessonsNext = Stage.Now + 3 * 3600;
        Task.Run(async () => { Lessons? got = null; try { got = Lessons.Parse(await web.GetStringAsync(link).ConfigureAwait(false)); } catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidOperationException or ArgumentException) { } finally { lessonsBusy = 0; } st.Post(() => { if (settings.Lessons != link) return; lessonsFailed = got is null; if (got is null) lessonsNext = Stage.Now + 300; else { lessons = got; soonAt = 0; if (got.Count > 0) Award("cours"); } panel?.Update(); }); });
    }
    static string When(Lesson l) { var now = DateTime.Now; if (l.Start <= now) return L.T("jusqu'à {0}", l.End.ToShortTimeString()); var d = l.Start - now; return d.TotalMinutes < 60 ? L.T("dans {0} min", (int)Math.Ceiling(d.TotalMinutes)) : l.Start.Date == now.Date ? l.Start.ToShortTimeString() : l.Start.ToString("ddd", L.Culture) + " " + l.Start.ToShortTimeString(); }
    void PaintLesson(RectangleF icon, RectangleF text, Color4 ink) {
        paint.Text("\uE7BE", icon, 22 * S, ink, Align.Center, glyph: true); if (settings.Lessons is null && lessons is null) { TwoLines(L.T("Prochain cours"), L.T("Ajouter"), text, ink); return; } if (lessons is null) { TwoLines(L.T("Prochain cours"), L.T(lessonsFailed ? "Pas de réseau" : "Chargement…"), text, ink); return; }
        if (SoonNow is not [var l, ..]) { TwoLines(L.T("Aucun cours"), L.T("ces deux semaines"), text, ink); return; } TwoLines(l.Title, When(l) + (l.Place.Length > 0 ? ", " + l.Place : ""), text, ink);
    }
    List<Row> LessonRows() {
        List<Row> rows = [new() { Header = true, Text = L.T("Emploi du temps") }]; if (lessons is not null) { var next = SoonNow; rows.AddRange(next.Select(l => new Row { Text = l.Title, Detail = When(l), Glyph = "\uE7BE" })); if (next.Count == 0) rows.Add(new() { Text = L.T("Aucun cours"), Glyph = "\uE946" }); }
        else if (settings.Lessons is not null) rows.Add(new() { Text = L.T(lessonsFailed ? "Pas de connexion, réessaie" : "Chargement…"), Glyph = "\uE895" }); else rows.Add(new() { Text = L.T("Copie ton lien iCal, puis colle-le"), Glyph = "\uE946" });
        rows.Add(new() { Text = L.T("Coller le lien"), Glyph = "\uE77F", Detail = lessonNote.Length > 0 ? L.T(lessonNote) : null, Click = PasteLessons }); if (settings.Lessons is not null) rows.Add(new() { Text = L.T("Retirer l'emploi du temps"), Glyph = "\uE74D", Click = () => { settings.Lessons = null; lessons = null; dirtySettings = true; panel?.Update(); } }); rows.Add(Sub(L.T("Changer de widget"), "\uE8AB", null, "widget", WidgetRows, 300)); return rows;
    }
    void PasteLessons() { string t = ""; try { t = System.Windows.Forms.Clipboard.GetText(); } catch (System.Runtime.InteropServices.ExternalException) { } if (Lessons.Link(t) is not { } link) { lessonNote = "Lien non reconnu"; panel?.Update(); return; } lessonNote = ""; settings.Lessons = link; lessons = null; lessonsFailed = false; lessonsNext = 0; dirtySettings = true; panel?.Update(); }
    void OpenLessons() { lessonNote = ""; Open(new("lessons", WidgetAnchor, 360, LessonRows)); }
}
