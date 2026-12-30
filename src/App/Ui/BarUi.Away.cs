using LiquidWindows.Core;

namespace LiquidWindows.Ui;

/// Notifications arrivees pendant une absence : bulle de l'ecran de veille, puis rappel dans l'ile au retour.
sealed partial class BarUi {
    /// Sans toucher au PC depuis `AwayIdle` secondes, il n'y a plus personne. Le rappel reste `AwayShow` secondes devant quelqu'un.
    const double AwayIdle = 60; const int AwayShow = 20; readonly AwayList away = new(); AwayView awayShown = AwayView.Empty; bool awayTell; int awaySeen;
    public AwayView AwayNow => away.View; public bool AwayTold => awayTell;
    bool SaverUp => cinema is { Alive: true, Saver: true };
    /// L'ecran de veille montre lui-meme les notifications.
    bool SaverNotes => SaverUp && settings.Cinema.Notes.On;
    double Idle => TestIdle ?? Native.IdleSeconds();
    bool Absent => suspended || SaverUp || Idle >= AwayIdle;
    string AwayText => L.T(away.View.Count == 1 ? "{0} notification pendant ton absence" : "{0} notifications pendant ton absence", away.View.Count);
    /// La session s'ouvre de nouveau, ou l'ecran se rallume.
    void Back() { if (away.View.Count > 0) { awayTell = true; awaySeen = 0; } }
    /// Une fois par seconde.
    void StepAway() {
        if (!settings.Notices) { away.Clear(); awayTell = false; return; } if (away.View.Count == 0) { awayTell = false; return; } if (Absent || Idle > 5) return;
        if (!awayTell) { away.Clear(); return; } // deja vues dans l'ecran de veille ou dans l'ile
        if (islandOut >= 1 && IslandNow() is { } now && now.Text == AwayText && ++awaySeen >= AwayShow) { awayTell = false; away.Clear(); }
    }
    void OpenAway() { awayShown = away.View; awayTell = false; away.Clear(); ShowBar(() => Open(new("away", layout.Bar.X + layout.Bar.W / 2, 400, AwayRows))); }
    List<Row> AwayRows() {
        List<Row> rows = [new() { Header = true, Text = L.T("Pendant ton absence"), Detail = NoticeLine.Count(awayShown.Count) }];
        foreach (var g in awayShown.Groups) {
            string key = @"shell:AppsFolder\" + g.App; if (g.App.Length > 0 && iconPx > 0) LoadIcon(key); void Go() { ClosePanel(); OpenApp(g.App, g.Ids.ToList()); }
            rows.Add(new() { Text = NoticeLine.App(g.Name), IconId = g.App.Length > 0 ? key : null, Glyph = g.App.Length > 0 ? null : "\uEA8F", Selected = true, Detail = Secret ? NoticeLine.New(g.Total) : null, Click = Go }); if (Secret) continue;
            foreach (var i in g.Items) rows.Add(new() { Text = NoticeLine.Of(i.Note), Glyph = "", Detail = i.At.ToShortTimeString(), Click = Go });
        }
        return rows;
    }
    // --- Reglages de l'ecran de veille ---------------------------------------------------------
    Row SaverRow() => Sub(L.T("Écran de veille"), "\uE7F4", settings.Cinema.Saver ? L.T("Oui") : L.T("Non"), "saver", SaverRows);
    List<Row> SaverRows() {
        var c = settings.Cinema; List<Row> rows = [new() { Header = true, Text = L.T("Écran de veille") }, Toggle(L.T("S'ouvrir tout seul"), "\uE708", () => c.Saver, v => { c.Saver = v; Watch(st.Shown); })]; if (!c.Saver) return rows;
        rows.Add(new() { Text = L.T("S'ouvre sans toucher au PC"), Glyph = "\uE916" }); rows.Add(new() { Glyph = "", Get = () => (c.SaverMinutes - 1) / 29f, Set = v => { c.SaverMinutes = 1 + (int)MathF.Round(v * 29); dirtySettings = true; }, Value = () => $"{c.SaverMinutes} min" });
        Toggle(rows, L.T("Aussi sans musique"), "\uE823", () => c.SaverAlone, v => c.SaverAlone = v); Toggle(rows, L.T("Bulle des notifications"), "\uEA8F", () => c.Notes.On, v => c.Notes.On = v); if (!c.Notes.On) return rows;
        if (!settings.Notices) { Toggle(rows, L.T("Lire les notifications de Windows"), "\uE7BA", () => settings.Notices, v => { settings.Notices = v; StepNotices(TestPointer is null); }); return rows; }
        Toggle(rows, L.T("Montrer les messages"), "\uE8BD", () => settings.ShowSaverText, v => settings.ShowSaverText = v); if (settings.Record && settings.ShowSaverText) rows.Add(FilmedRow()); rows.Add(new() { Text = L.T("Taille de la bulle"), Glyph = "\uE740" }); rows.Add(new() { Glyph = "", Get = () => (c.Notes.Size - 0.6f) / 1.4f, Set = v => { c.Notes.Size = MathF.Round((0.6f + v * 1.4f) * 20) / 20; dirtySettings = true; }, Value = () => L.Percent(c.Notes.Size * 100) });
        rows.Add(new() { Text = L.T("Placer la bulle"), Glyph = "\uE7C2", Click = () => { OpenCinema(); cinema!.Arrange(); } }); return rows;
    }
}
