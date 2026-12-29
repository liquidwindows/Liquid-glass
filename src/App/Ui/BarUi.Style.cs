using LiquidWindows.Core;
using LiquidWindows.Shell;

namespace LiquidWindows.Ui;

/// Partage de style : un fichier, ou un code a coller dans un message.
sealed partial class BarUi {
    int shareWhat; string shareNote = "", shareFile = "", takeNote = ""; Style? got; public Style? Received => got;
    static readonly (string Id, string Name)[] Parts = [("tout", "Barre et grand lecteur"), ("barre", "La barre"), ("lecteur", "Le grand lecteur")];
    string MyStyle(int what) => Style.Export(settings, what != 2, what != 1);
    void OpenShare() { shareNote = shareFile = takeNote = ""; Open(new("share", panel?.Anchor ?? layout.Bar.X, 350, ShareRows)); }
    List<Row> ShareRows() {
        List<Row> rows = [new() { Header = true, Text = L.T("Partager mon style") }, new() { Text = L.T("Partager"), Glyph = "\uE771", Detail = L.T(Parts[shareWhat].Name), Click = () => { shareWhat = (shareWhat + 1) % Parts.Length; shareNote = shareFile = ""; panel?.Update(); } },
            new() { Text = L.T("Copier le code"), Glyph = "\uE8C8", Detail = shareNote.Length > 0 ? L.T(shareNote) : null, Click = () => CopyStyle(shareWhat, t => { shareNote = t; if (panel?.Id == "share") panel.Update(); }) }, new() { Text = L.T("Créer un fichier"), Glyph = "\uE72D", Detail = shareFile.Length > 0 ? L.T(shareFile) : null, Click = () => { shareFile = SaveStyle(shareWhat); panel?.Update(); } },
            new() { Text = L.T("Rien de personnel n'est dedans"), Glyph = "\uE72E" }, new() { Header = true, Text = L.T("Style reçu") },
            new() { Text = L.T("Coller un code"), Glyph = "\uE77F", Detail = takeNote.Length > 0 ? L.T(takeNote) : null, Click = PasteStyle }, new() { Text = L.T("Ouvrir un fichier"), Glyph = "\uE8E5", Click = PickStyle }];
        if (Style.CanUndo(settings, false)) rows.Add(new() { Text = L.T("Revenir à mon style d'avant"), Glyph = "\uE7A7", Click = UndoStyle }); return rows;
    }
    void CopyStyle(int what, Action<string> then) { var code = Style.Code(MyStyle(what)); Clip(() => { System.Windows.Forms.Clipboard.SetText(code); return code; }, t => then(t is null ? ClipBusy : "Copié"), code); }
    const string ClipBusy = "Presse-papiers occupé";
    /// Hors du thread d'affichage : Windows attend une seconde quand une autre appli tient le presse-papiers. Null : occupe.
    void Clip(Func<string> job, Action<string?> then, string? put = null) {
        if (TestPointer is not null) { if (put is not null) TestClip = put; then(TestClip); return; }
        var t = new Thread(() => { string? got; try { got = job(); } catch (System.Runtime.InteropServices.ExternalException) { got = null; } st.Post(() => then(got)); }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start();
    }
    void Pasted(Action<string?> then) => Clip(System.Windows.Forms.Clipboard.GetText, then);
    string SaveStyle(int what) {
        try { var dir = TestDesktop ?? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); string name = L.T("Mon style"), f = Path.Combine(dir, name + Style.Extension); for (int i = 2; File.Exists(f); i++) f = Path.Combine(dir, $"{name} {i}{Style.Extension}"); File.WriteAllText(f, MyStyle(what)); return "Sur le Bureau"; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return "Impossible"; }
    }
    /// Essais : ni le Bureau ni le presse-papiers de la personne ne sont touches.
    public string? TestDesktop; public string TestClip = "";
    void PasteStyle() => Pasted(t => { if (panel is not { Id: "share" } p || closing) return; if (t is null) { takeNote = ClipBusy; p.Update(); } else Receive(t); });
    void PickStyle() {
        ClosePanel(); if (TestPointer is not null) return; var t = new Thread(() => { using var d = new OpenFileDialog { Title = L.T("Ouvrir un style Liquid Windows"), Filter = L.T("Style") + $"|*{Style.Extension};*{ThemeFile.Extension}" }; if (d.ShowDialog() == DialogResult.OK) ReadStyle(d.FileName); }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start();
    }
    static bool IsStyle(string path) => path.EndsWith(Style.Extension, StringComparison.OrdinalIgnoreCase) || path.EndsWith(ThemeFile.Extension, StringComparison.OrdinalIgnoreCase);
    void ReadStyle(string path) => Task.Run(() => { string text = ""; try { if (new FileInfo(path).Length <= Style.MaxText * 2) text = File.ReadAllText(path); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } st.Post(() => { Appear(); Receive(text); }); });
    /// Rien ne change avant le choix de la personne.
    public void Receive(string? text) {
        got = Style.Read(text); float a = panel?.Anchor ?? layout.Bar.X; if (got is null) { if (panel is { Id: "share" }) { takeNote = "Style non reconnu"; panel.Update(); } else { OpenShare(); takeNote = "Style non reconnu"; panel!.Update(); } return; }
        takeNote = ""; Open(new("style", a, 340, ReceivedRows));
    }
    List<Row> ReceivedRows() {
        if (got is not { } g) return [new() { Header = true, Text = L.T("Style reçu") }]; Row Use(string text, string glyph, bool bar, bool player) => new() { Text = L.T(text), Glyph = glyph, Click = () => { TakeStyle(g, bar, player); OpenShare(); } }; List<Row> rows = [new() { Header = true, Text = L.T("Style reçu") }];
        if (g.HasBar && g.HasPlayer) rows.Add(Use("Tout appliquer", "\uE73E", true, true)); if (g.HasBar) rows.Add(Use("Appliquer à la barre", "\uE771", true, false)); if (g.HasPlayer) rows.Add(Use("Appliquer au grand lecteur", "\uE740", false, true));
        rows.Add(new() { Text = L.T("Tu pourras revenir en arrière"), Glyph = "\uE946" }); rows.Add(new() { Text = L.T("Annuler"), Glyph = "\uE711", Click = () => { got = null; ClosePanel(); } }); return rows;
    }
    public void TakeStyle(Style g, bool bar, bool player) { g.Take(settings, bar, player); got = null; ApplyLook(); dirtySettings = true; }
    void UndoStyle() { Style.Undo(settings, false); ApplyLook(); dirtySettings = true; panel?.Update(); }
    /// Demandes venues du menu du grand lecteur ; la reponse s'affiche dans l'ecran.
    void ShareFromCinema(string what) => st.Post(() => {
        void Say(string t) => cinema?.Say(L.T(t), 2.5); if (!InCinema) return;
        if (what == "code") CopyStyle(2, t => Say(t == "Copié" ? "Code copié" : t)); else if (what == "fichier") Say(SaveStyle(2));
        else if (what == "retour") { if (Style.Undo(settings, true)) { dirtySettings = true; Say("Style d'avant remis"); } }
        else Pasted(t => { if (!InCinema) return; if (t is null) Say(ClipBusy); else if (Style.Read(t) is not { HasPlayer: true } g) Say("Style non reconnu"); else { TakeStyle(g, false, true); Say("Style appliqué"); } });
    });
}
