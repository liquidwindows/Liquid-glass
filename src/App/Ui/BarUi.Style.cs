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
            new() { Text = L.T("Copier le code"), Glyph = "\uE8C8", Detail = shareNote.Length > 0 ? L.T(shareNote) : null, Click = () => { shareNote = CopyStyle(shareWhat); panel?.Update(); } }, new() { Text = L.T("Créer un fichier"), Glyph = "\uE72D", Detail = shareFile.Length > 0 ? L.T(shareFile) : null, Click = () => { shareFile = SaveStyle(shareWhat); panel?.Update(); } },
            new() { Text = L.T("Rien de personnel n'est dedans"), Glyph = "\uE72E" }, new() { Header = true, Text = L.T("Style reçu") },
            new() { Text = L.T("Coller un code"), Glyph = "\uE77F", Detail = takeNote.Length > 0 ? L.T(takeNote) : null, Click = PasteStyle }, new() { Text = L.T("Ouvrir un fichier"), Glyph = "\uE8E5", Click = PickStyle }];
        if (settings.StyleBefore is not null) rows.Add(new() { Text = L.T("Revenir à mon style d'avant"), Glyph = "\uE7A7", Click = UndoStyle }); return rows;
    }
    string CopyStyle(int what) { if (TestPointer is not null) { TestClip = Style.Code(MyStyle(what)); return "Copié"; } try { System.Windows.Forms.Clipboard.SetText(Style.Code(MyStyle(what))); return "Copié"; } catch (System.Runtime.InteropServices.ExternalException) { return "Impossible"; } }
    string SaveStyle(int what) {
        try { var dir = TestDesktop ?? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); string name = L.T("Mon style"), f = Path.Combine(dir, name + Style.Extension); for (int i = 2; File.Exists(f); i++) f = Path.Combine(dir, $"{name} {i}{Style.Extension}"); File.WriteAllText(f, MyStyle(what)); return "Sur le Bureau"; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return "Impossible"; }
    }
    /// Essais : ni le Bureau ni le presse-papiers de la personne ne sont touches.
    public string? TestDesktop; public string TestClip = "";
    string Pasted() { if (TestPointer is not null) return TestClip; try { return System.Windows.Forms.Clipboard.GetText(); } catch (System.Runtime.InteropServices.ExternalException) { return ""; } }
    void PasteStyle() { string t = Pasted(); Receive(t); }
    void PickStyle() {
        ClosePanel(); var t = new Thread(() => { using var d = new OpenFileDialog { Title = L.T("Ouvrir un style Liquid Windows"), Filter = L.T("Style") + $"|*{Style.Extension};*{ThemeFile.Extension}" }; if (d.ShowDialog() == DialogResult.OK) ReadStyle(d.FileName); }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start();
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
    public void TakeStyle(Style g, bool bar, bool player) { settings.StyleBefore = MyStyle(0); g.Apply(settings, bar, player); got = null; ApplyLook(); dirtySettings = true; }
    /// Un deuxieme clic revient au style recu.
    void UndoStyle() { if (Style.Read(settings.StyleBefore) is { } b) TakeStyle(b, true, true); else { settings.StyleBefore = null; dirtySettings = true; } panel?.Update(); }
    /// Demandes venues du menu du grand lecteur ; la reponse s'affiche dans l'ecran.
    void ShareFromCinema(string what) => st.Post(() => {
        if (!InCinema) return; string say; if (what == "code") say = CopyStyle(2) == "Copié" ? "Code copié" : "Impossible"; else if (what == "fichier") say = SaveStyle(2);
        else if (what == "retour") { if (Style.Read(settings.StyleBefore) is not { } b) return; TakeStyle(b, false, true); say = "Style d'avant remis"; }
        else { string t = Pasted(); if (Style.Read(t) is not { HasPlayer: true } g) say = "Style non reconnu"; else { TakeStyle(g, false, true); say = "Style appliqué"; } }
        cinema!.Say(L.T(say), 2.5);
    });
}
