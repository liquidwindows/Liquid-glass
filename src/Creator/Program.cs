using System.Diagnostics;
using LiquidWindows.Core;
using LiquidWindows.Creator;

static class Program {
    static string Data => Environment.GetEnvironmentVariable("LIQUID_CREATOR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiquidWindowsCreateur");
    [STAThread] static int Main(string[] a) {
        if (a.FirstOrDefault() == "--pack") { // dossier, sortie, version, adresse : pour les essais
            using var key = new Vault(Data).Key(); Publisher.Pack(a[1], "essai/essai", a[3], "Essai", key, a[2], Console.WriteLine, a[4]).GetAwaiter().GetResult(); return 0;
        }
        if (a.FirstOrDefault() == "--send") { // meme chose, vers un faux GitHub
            using var key = new Vault(Data).Key(); try { var p = Publisher.Pack(a[1], "essai/essai", a[3], "Essai", key, a[2], Console.WriteLine).GetAwaiter().GetResult(); Publisher.Send(p, "essai/essai", "faux-jeton", Console.WriteLine, _ => { }, a[4], a[4]).GetAwaiter().GetResult(); return 0; }
            catch (InvalidOperationException e) { Console.WriteLine(e.Message); return 1; }
        }
        ApplicationConfiguration.Initialize(); var f = new MainForm(new Vault(Data));
        if (a.FirstOrDefault() == "--shot") { f.Shown += async (_, _) => { await Task.Delay(400); using var b = new Bitmap(f.Width, f.Height); f.DrawToBitmap(b, new(Point.Empty, f.Size)); b.Save(a[1]); f.Close(); }; }
        Application.Run(f); return 0;
    }
}
sealed class MainForm : Form {
    static readonly Color Back = Color.FromArgb(18, 20, 28), Card = Color.FromArgb(34, 37, 50), Soft = Color.FromArgb(178, 184, 204), Accent = Color.FromArgb(92, 124, 250);
    readonly Vault vault; readonly TextBox repo, token, version, notes, app; readonly Label state; readonly ProgressBar bar; readonly Button send, pack, copy; readonly FlowLayoutPanel body;
    public MainForm(Vault v) {
        vault = v; Text = "Liquid Windows – Créateur"; BackColor = Back; ForeColor = Color.White; Font = new("Segoe UI", 10); AutoScaleMode = AutoScaleMode.Dpi; AutoScaleDimensions = new(96, 96); FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen; ClientSize = new(580, 690);
        body = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new(28, 18, 28, 12), AutoScroll = true }; Controls.Add(body);
        Add(new Label { Text = "Envoyer une mise à jour", Font = new("Segoe UI Semibold", 18), AutoSize = true, Margin = new(0, 0, 0, 2) });
        Add(new Label { Text = "Tous ceux qui ont Liquid Windows la recevront automatiquement.", ForeColor = Soft, AutoSize = true, Margin = new(0, 0, 0, 10) });
        repo = Field("Dépôt GitHub public (compte/nom)", vault.Repo); token = Field("Jeton GitHub (gardé chiffré sur ce PC)", vault.Token); token.UseSystemPasswordChar = true;
        Links(("Créer un dépôt", () => Open("https://github.com/new")), ("Créer un jeton", () => Open("https://github.com/settings/personal-access-tokens/new")), ("Vérifier l'accès", () => _ = Verify()));
        app = Field("Dossier de l'appli à envoyer", Guess()); Links(("Choisir un autre dossier", Browse));
        version = Field("Numéro de la nouvelle version", Channel.Load(app.Text) is { } now ? Publisher.Next(now.Version) : "1.1.0"); notes = Field("Nouveautés", "", 74);
        var row = new FlowLayoutPanel { AutoSize = true, Margin = new(0, 12, 0, 4) }; Add(row);
        send = Btn("Envoyer à tout le monde", Accent, 226, () => _ = Run(true)); pack = Btn("Préparer", Card, 164, () => _ = Run(false)); copy = Btn("Copier le lien", Card, 126, Copy); row.Controls.AddRange([send, pack, copy]);
        bar = new() { Width = 520, Height = 6, Margin = new(0, 8, 0, 4) }; Add(bar); state = new() { AutoSize = true, MaximumSize = new(520, 0), ForeColor = Soft, Text = "Prêt." }; Add(state);
        Links(("Sauvegarder ma clé", SaveKey), ("Restaurer une clé", LoadKey));
    }
    void Add(Control c) => body.Controls.Add(c);
    TextBox Field(string label, string value, int h = 0) {
        Add(new Label { Text = label, ForeColor = Soft, AutoSize = true, Margin = new(0, 7, 0, 3) });
        var t = new TextBox { Text = value, Width = 520, BackColor = Card, ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle, Margin = new(0), Multiline = h > 0, AccessibleName = label }; if (h > 0) t.Height = h; Add(t); return t;
    }
    void Links(params (string, Action)[] all) { var p = new FlowLayoutPanel { AutoSize = true, Margin = new(0, 3, 0, 0) }; foreach (var (n, a) in all) { var l = new LinkLabel { Text = n, AutoSize = true, LinkColor = Color.FromArgb(150, 172, 255), ActiveLinkColor = Color.White, Margin = new(0, 0, 18, 0) }; l.LinkClicked += (_, _) => a(); p.Controls.Add(l); } Add(p); }
    static Button Btn(string t, Color c, int w, Action a) { var b = new Button { Text = t, BackColor = c, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Width = w - 6, Height = 40, Margin = new(0, 0, 6, 0) }; b.FlatAppearance.BorderSize = 0; b.Click += (_, _) => a(); return b; }
    static void Open(string u) => Process.Start(new ProcessStartInfo(u) { UseShellExecute = true });
    static string Guess() => new[] { Path.Combine(AppContext.BaseDirectory, "..", "LiquidWindows"), AppContext.BaseDirectory }.Select(Path.GetFullPath).FirstOrDefault(d => File.Exists(Path.Combine(d, "LiquidWindows.exe"))) ?? "";
    void Say(string s) { if (InvokeRequired) BeginInvoke(() => Say(s)); else state.Text = s; }
    void Browse() { using var d = new FolderBrowserDialog { SelectedPath = app.Text }; if (d.ShowDialog(this) == DialogResult.OK) app.Text = d.SelectedPath; }
    void Copy() { var r = Publisher.CleanRepo(repo.Text); if (!Publisher.ValidRepo(r)) { Say("Remplis d'abord le dépôt."); return; } Clipboard.SetText(Publisher.DownloadPage(r)); Say("Lien copié : envoie-le à ceux qui n'ont pas encore l'appli."); }
    async Task Verify() {
        try { var r = Publisher.CleanRepo(repo.Text); if (!Publisher.ValidRepo(r)) { Say("Écris le dépôt sous la forme compte/nom."); return; } Say("Vérification…"); var l = await Publisher.Latest(r, token.Text.Trim()); Remember(r); if (l is not null) version.Text = Publisher.Next(l); Say(l is null ? "Dépôt trouvé. Aucune version en ligne pour l'instant." : $"Dépôt trouvé. Version en ligne : {l}."); }
        catch (Exception e) when (e is InvalidOperationException or HttpRequestException or TaskCanceledException) { Say(e is InvalidOperationException ? e.Message : "Pas de connexion à GitHub."); }
    }
    void Remember(string r) { vault.Repo = r; vault.Token = token.Text.Trim(); }
    async Task Run(bool online) {
        string r = Publisher.CleanRepo(repo.Text), v = version.Text.Trim(), t = token.Text.Trim();
        if (!Publisher.ValidRepo(r)) { Say("Écris le dépôt sous la forme compte/nom."); return; } if (!Publisher.ValidVersion(v)) { Say("Le numéro doit ressembler à 1.2.0."); return; } if (online && t.Length == 0) { Say("Il manque le jeton GitHub."); return; }
        if (online && MessageBox.Show(this, $"Envoyer la version {v} à tous les utilisateurs ?\n\nElle sera publique sur github.com/{r} et s'installera toute seule chez eux.", "Envoyer à tout le monde", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        send.Enabled = pack.Enabled = false; bar.Style = ProgressBarStyle.Marquee; bool first = !vault.HasKey;
        try {
            Remember(r); using var key = vault.Key(); var output = Path.Combine(vault.Dir, "envoi"); var p = await Publisher.Pack(app.Text, r, v, notes.Text.Trim(), key, output, Say);
            if (online) { bar.Style = ProgressBarStyle.Continuous; await Publisher.Send(p, r, t, Say, n => BeginInvoke(() => bar.Value = Math.Clamp(n, 0, 100))); try { p.Channel.Save(app.Text); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } Say($"Version {v} en ligne. Les barres la cherchent au démarrage, puis toutes les 6 heures."); version.Text = Publisher.Next(v); }
            else { Say($"Fichier prêt, rien n'a été envoyé : {p.Zip}"); Process.Start("explorer.exe", $"/select,\"{p.Zip}\""); }
            if (first) MessageBox.Show(this, "Une clé secrète vient d'être créée pour signer tes mises à jour.\n\nClique sur « Sauvegarder ma clé » : si tu la perds, tu ne pourras plus mettre à jour ceux qui ont déjà l'appli.", "Pense à sauvegarder ta clé");
        } catch (Exception e) { Say(e switch { InvalidOperationException => e.Message, HttpRequestException or TaskCanceledException => "La connexion à GitHub a échoué. Rien n'a été mis en ligne.", _ => "Échec : " + e.Message }); }
        finally { send.Enabled = pack.Enabled = true; bar.Style = ProgressBarStyle.Continuous; bar.Value = 0; }
    }
    string? AskPassword(string title) {
        using var f = new Form { Text = title, ClientSize = new(360, 120), FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, BackColor = Back, ForeColor = Color.White, Font = Font, MinimizeBox = false, MaximizeBox = false };
        var l = new Label { Text = "Mot de passe de la sauvegarde (8 caractères au moins)", Location = new(16, 14), AutoSize = true }; var t = new TextBox { UseSystemPasswordChar = true, Location = new(16, 40), Width = 328 }; var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new(264, 78), Size = new(80, 30), BackColor = Accent, FlatStyle = FlatStyle.Flat };
        f.Controls.AddRange([l, t, ok]); f.AcceptButton = ok; if (f.ShowDialog(this) != DialogResult.OK) return null; if (t.Text.Length >= 8) return t.Text; Say("Mot de passe trop court."); return null;
    }
    void SaveKey() { using var d = new SaveFileDialog { FileName = "cle-liquid-windows.pem", Filter = "Clé|*.pem" }; if (d.ShowDialog(this) == DialogResult.OK && AskPassword("Sauvegarder ma clé") is { } p) try { vault.Export(d.FileName, p); Say("Clé sauvegardée. Garde ce fichier en lieu sûr et ne le partage pas."); } catch (Exception e) { Say("Échec : " + e.Message); } }
    void LoadKey() {
        if (vault.HasKey && MessageBox.Show(this, "Remplacer la clé actuelle ?\n\nSi elle a déjà servi et n'est pas sauvegardée, tu ne pourras plus mettre à jour ceux qui ont l'appli.", "Restaurer une clé", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        using var d = new OpenFileDialog { Filter = "Clé|*.pem" }; if (d.ShowDialog(this) == DialogResult.OK && AskPassword("Restaurer une clé") is { } p) try { vault.Import(d.FileName, p); Say("Clé restaurée."); } catch (Exception) { Say("Fichier ou mot de passe incorrect."); }
    }
}
