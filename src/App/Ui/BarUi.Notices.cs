using LiquidWindows.Core;
using LiquidWindows.Glass;
using LiquidWindows.Shell;
using Color4 = LiquidWindows.Ui.Ink;

namespace LiquidWindows.Ui;

/// Notifications de Windows dans l'ile, et « Ne pas deranger » de la barre.
sealed partial class BarUi {
    readonly Inbox inbox = new(); NoticeReader? reader; Calm calm; readonly Dictionary<string, string> noticeApps = new(StringComparer.OrdinalIgnoreCase); System.Media.SoundPlayer? chime; float chimeAt = -1;
    (string App, string Head, string Body)? note; float noteW, noteH; double noteSeen = -1; bool noteSliding;
    public Inbox Notices => inbox; public Calm Calm => calm; public string NoteText => islandOut > 0.5f && note is { } n ? n.Head + " | " + n.Body : ""; public GlassShape IslandShape => islandShape; public bool NoteIcon => note is { } n && icons.TryGetValue(@"shell:AppsFolder\" + n.App, out var b) && b is not null;
    public Func<List<Row>> ControlForTest => ControlRows; public Func<List<Row>> CalmForTest => CalmRows;
    /// Essais : remplace l'ouverture de l'appli.
    public Action<string>? TestNotice;
    /// Le lecteur en plein ecran est devant : il montre les messages lui-meme.
    bool CinemaFront => InCinema && cinema!.InFront;
    bool Secret => !settings.ShowNoticeText;
    Row FilmedRow() => new() { Text = L.T("Visible aussi dans les partages d'écran"), Glyph = "\uE7BA" };
    NoticeGroup? NoteNow() => inbox.Now is { } g && !suspended && !native.Peeking && !CinemaFront && panel is null && !off.Warns(DateTime.UtcNow) && (notices.Count == 0 || calm != Calm.None || Full) ? g : null;

    public void Arrive(IReadOnlyList<Notice> list) {
        if (!settings.Notices) return; bool ring = false; StepCalm();
        foreach (var n in list) {
            if (n.App.Length > 0 && !noticeApps.ContainsKey(n.App) && icons.TryGetValue(@"shell:AppsFolder\" + n.App, out var had) && had is null) icons.Remove(@"shell:AppsFolder\" + n.App); // son logo vient peut-etre d'arriver
            if (n.App.Length > 0) noticeApps[n.App] = n.Name.Length > 0 ? n.Name : n.App; var rule = DoNotDisturb.Rule(settings, n.App); if (rule == "non") continue;
            bool held = calm != Calm.None && rule != "toujours" && !suspended && !SaverNotes; if (Absent && !held) away.Add(n, DateTime.Now); if (suspended || SaverNotes) { ring |= calm == Calm.None || SaverNotes && calm == Calm.Full || rule == "toujours"; continue; } // la bulle les compte deja
            if (calm != Calm.None && rule != "toujours") { inbox.Miss(n); continue; }
            if (CinemaFront) { string what = Secret || n.Title.Length + n.Body.Length == 0 ? L.T("Nouvelle notification") : n.Title.Length == 0 ? n.Body : n.Title; cinema!.Say(L.T("{0} : {1}", n.Name.Length > 0 ? n.Name : L.T("Notification"), what), settings.NoticeSeconds); ring = true; continue; }
            inbox.Add(n, settings.NoticeSeconds); ring = true;
        }
        if (ring) Ring(); if (!st.Live && KeepUp) { Prepare(); st.Stay = true; }
    }
    void Ring() {
        if (settings.NoticeSound <= 0 || TestPointer is not null) return;
        try { if (chime is null || chimeAt != settings.NoticeSound) { chime?.Dispose(); chime = new(new MemoryStream(Chime.Wav(settings.NoticeSound))); chimeAt = settings.NoticeSound; } chime.Play(); } catch (InvalidOperationException e) { Console.Error.WriteLine($"son : {e.Message}"); }
    }
    void StepCalm() {
        var now = DateTime.Now; if (settings.QuietUntil is { } u && now >= u) { settings.QuietUntil = null; dirtySettings = true; }
        var c = DoNotDisturb.Now(settings, now, Full || CinemaFront); if (c == calm) return; bool begins = calm == Calm.None; calm = c;
        if (begins) inbox.Hush(a => DoNotDisturb.Rule(settings, a) == "toujours"); if (dragRow < 0 && panel is { Id: "calm" or "control" } p) p.Update();
    }
    /// Une fois par seconde.
    void StepNotices(bool real) {
        StepCalm(); StepAway(); if (!settings.Notices) { if (inbox.Now is not null || inbox.Missed > 0) inbox.Clear(); } if (real && (settings.Notices || reader is not null)) { reader ??= new(l => st.Post(() => Arrive(l))); if (reader.On != settings.Notices) { reader.On = settings.Notices; if (panel is { Id: "notices" } q) q.Update(); } }
        if (calm != Calm.None || inbox.Missed == 0 || inbox.Now is not null || notices.Count >= 4) return; // le resume attend qu'une place se libere
        string who = string.Join(", ", inbox.MissedNames.Take(2)) + (inbox.MissedNames.Count > 2 ? "…" : ""); string text = L.T(inbox.Missed == 1 ? "{0} notification en attente" : "{0} notifications en attente", inbox.Missed) + (who.Length > 0 ? L.T(" : {0}", who) : "");
        inbox.Forget(); tellClicks[text] = () => OpenUri("ms-actioncenter:"); Tell(text);
    }
    readonly Dictionary<string, Action> tellClicks = new();
    Action? TellClick(string text) => tellClicks.TryGetValue(text, out var a) ? () => { if (notices.Count > 0 && notices.Peek() == text) { notices.Dequeue(); noticeFrom = -1; } a(); } : null;

    /// Taille et contenu de l'ile quand elle montre une notification ; rend faux sinon.
    bool StepNote(float dt, bool still) {
        double t = Stage.Now, passed = noteSeen < 0 || note is null ? 0 : Math.Min(1.5, t - noteSeen); noteSeen = t;
        if (NoteNow() is { } g) {
            var n = g.Last; string head = n.Name.Length > 0 ? n.Name : L.T("Notification"); if (g.Count > 1) head += L.T(", {0} messages", g.Count);
            string body = Secret ? L.T("Nouvelle notification") : NoticeLine.Of(n);
            note = (n.App, head, body); inbox.Step(passed, islandOut >= 1, Rect(islandShape).Contains(Pointer) || islandPress, settings.NoticeSeconds);
        } else if (islandOut <= 0 || IslandNow() is not null) note = null;
        if (note is not { } x) { noteW = noteH = 0; noteSliding = false; return false; }
        float w = Math.Clamp(MathF.Max(paint.Measure(x.Head, 14 * S, true), paint.Measure(x.Body, 13 * S)) + 78 * S, 180 * S, 420 * S), k = still || noteW <= 0 || islandOut < 0.3f ? 1 : MathF.Min(1, dt * 14); noteW += (w - noteW) * k; noteH = 58 * S; noteSliding = MathF.Abs(w - noteW) > 0.5f; return true;
    }
    void PaintNote(Color4 ink, float a) {
        var (app, head, body) = note!.Value; var r = Rect(islandShape); float i = 32 * S, x = r.X + 14 * S; string key = @"shell:AppsFolder\" + app; if (app.Length > 0 && iconPx > 0) LoadIcon(key);
        if (icons.TryGetValue(key, out var b) && b is not null) paint.Image(b, new(x, r.Y + (r.Height - i) / 2, i, i), a); else paint.Text("\uEA8F", new(x, r.Y, i, r.Height), 20 * S, ink with { A = a }, Align.Center, glyph: true);
        float tx = x + i + 12 * S, tw = MathF.Max(1, r.Right - 18 * S - tx); paint.Text(head, new(tx, r.Y + 9 * S, tw, 20 * S), 14 * S, ink with { A = a }, Align.Left, true); paint.Text(body, new(tx, r.Y + 29 * S, tw, 19 * S), 13 * S, ink with { A = a * 0.86f }, Align.Left);
    }
    void OpenNote(NoticeGroup g) { if (inbox.Now == g) inbox.Next(settings.NoticeSeconds); OpenApp(g.Last.App, g.Ids); }
    void OpenApp(string app, IReadOnlyList<uint> ids) {
        if (TestNotice is { } t) { t(app); return; } if (app.Length == 0) { OpenUri("ms-actioncenter:"); return; }
        apps.Refresh(); // barre cachee, la liste des fenetres peut dater
        if (Find(app)?.Windows.Where(w => Native.IsWindow(w.Handle)).ToList() is { Count: > 0 } open) { Apps.Activate((open.FirstOrDefault(w => w.Active) ?? open[0]).Handle); NoticeReader.Remove(ids); }
        else Apps.Open(@"shell:AppsFolder\" + app, () => NoticeReader.Remove(ids), () => st.Post(() => OpenUri("ms-actioncenter:"))); // rien a ouvrir : le message reste dans la liste de Windows
    }
    /// Clic droit sur l'ile : cette appli n'y passe plus.
    bool NoteRight(PointF p) {
        if (islandShape.W <= 0 || !Rect(islandShape).Contains(p)) return false; if (NoteNow() is not { Last.App.Length: > 0 } g) return true;
        DoNotDisturb.SetRule(settings, g.Last.App, g.Last.Name, "non"); dirtySettings = true; inbox.Drop(g.Last.App, settings.NoticeSeconds); away.Drop(g.Last.App); Tell(L.T("{0} ne passera plus dans l'île", g.Last.Name)); return true;
    }

    // --- Reglages -------------------------------------------------------------------------
    static string Clock(DateTime t) => t.ToShortTimeString();
    string CalmText() => calm switch { Calm.Asked => settings.QuietOn || settings.QuietUntil is null ? L.T("Sans limite") : L.T("Jusqu'à {0}", Clock(settings.QuietUntil.Value)), Calm.Hours => L.T("Jusqu'à {0}", Clock(DoNotDisturb.EndOfHours(settings.QuietTo, DateTime.Now))), Calm.Full => L.T("Plein écran"), _ => L.T("Non") };
    Row CalmRow() => new() { Text = L.T("Ne pas déranger"), Glyph = "\uE708", Selected = calm != Calm.None, Detail = CalmText(), Click = () => Open(new("calm", panel?.Anchor ?? layout.Bar.X, 340, CalmRows)) };
    void Hush(DateTime? until) { DoNotDisturb.Start(settings, until); dirtySettings = true; StepCalm(); panel?.Update(); }
    List<Row> CalmRows() {
        Cell C(int h) => new($"{h} h", () => Hush(DateTime.Now.AddHours(h))); var morning = DoNotDisturb.Tomorrow(DateTime.Now, settings.QuietTo);
        List<Row> rows = [new() { Header = true, Text = L.T("Ne pas déranger"), Detail = CalmText() }, new() { Cells = [C(1), C(2), C(4)] },
            new() { Text = L.T("Jusqu'à demain"), Glyph = "\uE706", Detail = Clock(morning), Click = () => Hush(morning) }, new() { Text = L.T("Sans limite"), Glyph = "\uE945", Selected = settings.QuietOn, Click = () => Hush(null) }];
        if (calm is Calm.Asked or Calm.Hours) rows.Add(new() { Text = L.T("Reprendre maintenant"), Glyph = "\uEA8F", Click = () => { DoNotDisturb.Stop(settings, DateTime.Now); dirtySettings = true; StepCalm(); panel?.Update(); } });
        Toggle(rows, L.T("Tous les jours, à heures fixes"), "\uE823", () => settings.QuietHours, v => { settings.QuietHours = v; settings.QuietSkip = null; StepCalm(); });
        if (settings.QuietHours) { rows.Add(Hour(L.T("Début"), () => settings.QuietFrom, h => settings.QuietFrom = h)[0]); rows.Add(Hour("", () => settings.QuietFrom, h => settings.QuietFrom = h)[1]); var end = Hour(L.T("Fin"), () => settings.QuietTo, h => settings.QuietTo = h)[0]; if (settings.QuietFrom == settings.QuietTo) end.Detail = L.T("Jamais"); rows.Add(end); rows.Add(Hour("", () => settings.QuietTo, h => settings.QuietTo = h)[1]); }
        Toggle(rows, L.T("Pendant un jeu ou un film"), "\uE7FC", () => settings.QuietFull, v => { settings.QuietFull = v; StepCalm(); });
        rows.Add(Sub(L.T("Applis autorisées"), "\uE71D", null, "noticeapps", NoticeAppRows)); return rows;
    }
    void Toggle(List<Row> rows, string text, string glyph, Func<bool> get, Action<bool> set) => rows.Add(Toggle(text, glyph, get, set));
    Row[] Hour(string text, Func<int> get, Action<int> set) => [new() { Text = text, Glyph = "\uE916" }, new() { Glyph = "", Get = () => get() / 23f, Set = v => { set((int)MathF.Round(v * 23)); settings.QuietSkip = null; dirtySettings = true; }, Value = () => $"{get()} h", Done = () => { StepCalm(); panel?.Update(); } }];
    List<Row> NoticeRows() {
        List<Row> rows = [new() { Header = true, Text = L.T("Notifications") }, Toggle(L.T("Afficher dans l'île"), "\uEA8F", () => settings.Notices, v => { settings.Notices = v; StepNotices(TestPointer is null); })];
        if (settings.Notices) {
            if (reader?.State == ReaderState.Denied) rows.Add(new() { Text = L.T("Windows refuse l'accès"), Glyph = "\uE7BA", Detail = L.T("Autoriser"), Click = () => OpenUri("ms-settings:privacy-notifications") });
            if (reader?.State == ReaderState.Down) rows.Add(new() { Text = L.T("Windows ne répond pas, j'attends"), Glyph = "\uE7BA" });
            rows.Add(new() { Text = L.T("Couper les bulles de Windows"), Glyph = "\uE8A7", Detail = L.T("Ouvrir"), Click = () => { settings.NoticeAlone = true; dirtySettings = true; panel?.Update(); OpenUri("ms-settings:notifications"); } });
            Toggle(rows, L.T("Montrer le texte"), "\uE8BD", () => settings.ShowNoticeText, v => settings.ShowNoticeText = v); if (settings.Record && settings.ShowNoticeText) rows.Add(FilmedRow());
            rows.Add(new() { Text = L.T("Durée"), Glyph = "\uE916" }); rows.Add(new() { Glyph = "", Get = () => (settings.NoticeSeconds - 2) / 13f, Set = v => { settings.NoticeSeconds = 2 + (int)MathF.Round(v * 13); dirtySettings = true; }, Value = () => $"{settings.NoticeSeconds} s" });
            rows.Add(new() { Text = L.T("Son de l'île"), Glyph = "\uE767" }); rows.Add(new() { Glyph = "", Get = () => settings.NoticeSound, Set = v => { settings.NoticeSound = MathF.Round(v * 20) / 20; dirtySettings = true; }, Value = () => settings.NoticeSound <= 0 ? L.T("Coupé") : L.Percent(settings.NoticeSound * 100), Done = Ring });
            rows.Add(Sub(L.T("Choisir les applis"), "\uE71D", null, "noticeapps", NoticeAppRows)); rows.Add(SaverRow());
        }
        else if (settings.NoticeAlone) rows.Add(new() { Text = L.T("Les bulles de Windows sont coupées"), Glyph = "\uE7BA", Detail = L.T("Ouvrir"), Click = () => OpenUri("ms-settings:notifications") });
        if (settings.Notices || settings.NoticeAlone) Toggle(rows, L.T("Me le rappeler avant de quitter"), "\uE7E8", () => settings.NoticeAlone, v => settings.NoticeAlone = v);
        rows.Add(CalmRow()); return rows;
    }
    /// Applis vues depuis le lancement, et celles qui ont une regle. Un clic passe a la regle suivante.
    List<Row> NoticeAppRows() {
        var all = new Dictionary<string, string>(noticeApps, StringComparer.OrdinalIgnoreCase); foreach (var r in settings.NoticeRules) all.TryAdd(r.Id, r.Name); List<Row> rows = [new() { Header = true, Text = L.T("Applis") }];
        foreach (var (id, name) in all.OrderBy(k => k.Value, StringComparer.CurrentCultureIgnoreCase)) {
            string key = @"shell:AppsFolder\" + id, rule = DoNotDisturb.Rule(settings, id); if (iconPx > 0) LoadIcon(key);
            rows.Add(new() { Text = name, IconId = key, Selected = rule == "toujours", Detail = rule == "non" ? L.T("Jamais") : rule == "toujours" ? L.T("Toujours") : L.T("Oui"), Click = () => { DoNotDisturb.SetRule(settings, id, name, rule == "oui" ? "toujours" : rule == "toujours" ? "non" : "oui"); if (rule == "toujours") { inbox.Drop(id, settings.NoticeSeconds); away.Drop(id); } dirtySettings = true; panel?.Update(); } });
        }
        rows.Add(new() { Text = all.Count == 0 ? L.T("Elles arrivent avec leurs messages") : L.T("Toujours : passe aussi au calme"), Glyph = "\uE946" }); return rows;
    }
    /// Les bulles de Windows ont ete coupees pour l'ile : sans la barre, plus rien ne s'afficherait.
    void AskQuit() { if (!settings.NoticeAlone) { st.Quit(); return; } Open(new("quit", panel?.Anchor ?? layout.Bar.X, 340, QuitRows)); }
    List<Row> QuitRows() => [new() { Header = true, Text = L.T("Avant de quitter") }, new() { Text = L.T("Les bulles de Windows sont coupées"), Glyph = "\uE7BA" }, new() { Text = L.T("Les remettre"), Glyph = "\uE713", Detail = L.T("Ouvrir"), Click = () => OpenUri("ms-settings:notifications") }, new() { Text = L.T("Quitter"), Glyph = "\uE7E8", Click = st.Quit }];
}
