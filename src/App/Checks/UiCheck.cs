using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using LiquidWindows.Core;
using LiquidWindows.Glass;
using LiquidWindows.Shell;
using LiquidWindows.SystemState;
using LiquidWindows.Ui;
using Vortice.Direct3D11;

namespace LiquidWindows.Checks;

/// Pilote la barre avec une souris fictive, sur une image de fond generee : ni l'ecran ni la vraie souris ne sont utilises.
static class UiCheck {
    public static int Dummy(string title) {
        Application.Run(new Form { Text = title, StartPosition = FormStartPosition.Manual, Bounds = new(200, 200, 320, 160) }); return 0;
    }
    /// Faux lecteur : deux morceaux muets, visibles par Windows comme ceux d'une vraie appli.
    public static int DummyMedia() {
        var dir = Directory.CreateTempSubdirectory("lwson"); var wav = Path.Combine(dir.FullName, "a.wav");
        using (var f = new BinaryWriter(File.Create(wav))) { int n = 8000 * 90; f.Write("RIFF"u8); f.Write(36 + n); f.Write("WAVEfmt "u8); f.Write(16); f.Write((short)1); f.Write((short)1); f.Write(8000); f.Write(8000); f.Write((short)1); f.Write((short)8); f.Write("data"u8); f.Write(n); var b = new byte[n]; Array.Fill(b, (byte)128); f.Write(b); }
        var png = Path.Combine(dir.FullName, "a.png"); using (var b = new Bitmap(300, 300)) { using var g = Graphics.FromImage(b); g.Clear(Color.OrangeRed); g.FillEllipse(Brushes.Gold, 60, 60, 180, 180); b.Save(png, ImageFormat.Png); }
        var list = new Windows.Media.Playback.MediaPlaybackList();
        foreach (var t in new[] { "Premier morceau au titre vraiment tres long", "Deuxieme morceau" }) {
            var i = new Windows.Media.Playback.MediaPlaybackItem(Windows.Media.Core.MediaSource.CreateFromUri(new Uri(wav))); var p = i.GetDisplayProperties(); p.Type = Windows.Media.MediaPlaybackType.Music; p.MusicProperties.Title = t; p.MusicProperties.Artist = "Artiste d'essai";
            if (list.Items.Count == 1) { png = Path.Combine(dir.FullName, "b.png"); using var b = new Bitmap(300, 300); using var g = Graphics.FromImage(b); g.Clear(Color.RoyalBlue); g.FillEllipse(Brushes.LimeGreen, 60, 60, 180, 180); b.Save(png, ImageFormat.Png); }
            p.Thumbnail = Windows.Storage.Streams.RandomAccessStreamReference.CreateFromFile(Windows.Storage.StorageFile.GetFileFromPathAsync(png).AsTask().Result); i.ApplyDisplayProperties(p); list.Items.Add(i);
        }
        using var player = new Windows.Media.Playback.MediaPlayer { Source = list, Volume = 0 }; player.Play(); using var end = new System.Windows.Forms.Timer { Interval = 105000, Enabled = true }; end.Tick += (_, _) => Application.Exit(); Application.Run(); return 0;
    }
    static int Backdrop(int x, int y, bool light) {
        double a = Math.Sin(x * 0.006) * Math.Cos(y * 0.011) * 0.5 + 0.5, b = Math.Sin((x + y) * 0.02) * 0.5 + 0.5; int bump = light ? 150 : 0;
        if ((x + y * 2) % 120 < 5) return unchecked((int)0xFFFFFFFF);
        int r = Math.Min(255, bump + (int)(30 + 150 * a)), g = Math.Min(255, bump + (int)(30 + 70 * b)), bl = Math.Min(255, bump + (int)(100 + 100 * (1 - a)));
        return 255 << 24 | r << 16 | g << 8 | bl;
    }
    static byte[] Dot(int n) { const int k = TrayIcon.Px; var o = new byte[k * k * 4]; for (int y = 0; y < k; y++) for (int x = 0; x < k; x++) if ((x - 15.5) * (x - 15.5) + (y - 15.5) * (y - 15.5) < 230) { int i = (y * k + x) * 4; o[i] = (byte)(n * 30); o[i + 1] = (byte)(255 - n * 25); o[i + 2] = (byte)(n % 2 * 220); o[i + 3] = 255; } return o; }
    static T On<T>(Stage st, Func<T> f) { T r = default!; Exception? x = null; using var done = new ManualResetEventSlim(); st.Post(() => { try { r = f(); } catch (Exception e) { x = e; } done.Set(); }); if (!done.Wait(5000)) throw new TimeoutException("boucle bloquee pendant : " + Stage.Mark); if (x is not null) throw x; return r; }
    /// Tous les panneaux dans les deux langues : rien d'oublie, rien de coupe. Photos de l'anglais dans out/langue-*.png.
    public static int Languages() {
        Directory.CreateDirectory("out"); var c = new Checker(); var dir = Directory.CreateTempSubdirectory("lw"); using var song = Process.Start(Environment.ProcessPath!, ["--dummy-media"]); Thread.Sleep(1500);
        var settings = new Settings { Pinned = Apps.ImportPins(), Announce = false, Clipboard = false, Lyrics = true, Voice = true, Theme = "neon", TimerEnd = DateTime.UtcNow.AddMinutes(12), City = new("Paris", "Île-de-France", 48.85, 2.35) };
        using var st = new Stage(); using var native = new NativeTaskbar(); using var sys = new SystemMonitor(); using var media = new MediaWatcher("LiquidWindows"); using var widgets = new WidgetData(); using var updates = new Updater(() => false); using var apps = new Apps(settings.Pinned);
        int w = st.Win.Bounds.Width, h = st.Win.Bounds.Height; var back = new int[w * h]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) back[y * w + x] = Backdrop(x, y, false);
        using var tex = st.Dev.CreateTexture2D(Gpu.Desc(w, h, BindFlags.ShaderResource)); st.TestSource = tex; st.Dev.ImmediateContext.UpdateSubresource(back, tex, 0, (uint)w * 4);
        using var tray = new Tray { Items = [new TrayIcon(0, 1, Guid.Empty, 0, 0, false, "Discord", Dot(1), 1)] };
        using var ui = new BarUi(st, apps, settings, Path.Combine(dir.FullName, "reglages.json"), native, sys, media, widgets, updates, false, tray); ui.TestPointer = new(-1, -1); ui.TestBass = ui.TestVoice = 0; string? shot = null; var saved = new ManualResetEventSlim();
        st.AfterFrame = () => { if (shot is null) return; Save(Gpu.Read(st.Dev, st.Win.Buffer), back, w, h, $"out/{shot}.png"); shot = null; saved.Set(); };
        new Thread(() => {
            try {
                st.Post(() => { ui.Appear(); var s = ui.Layout.Start; ui.TestPointer = new(s.X + s.Width / 2, s.Y + s.Height / 2); }); Thread.Sleep(2500); c.Check("barre affichee", On(st, () => st.Shown));
                foreach (var lang in new[] { "fr", "en" }) {
                    int n = On(st, () => { L.Set(lang); settings.Language = lang; return ui.AllPanels().Count; }); var left = new List<string>(); var cut = new List<string>();
                    for (int i = 0; i < n; i++) {
                        int k = i; string id = On(st, () => { var p = ui.AllPanels()[k]; cut.AddRange(ui.TooLong(p).Where(t => !t.StartsWith("Premier morceau")).Select(t => p.Id + " : " + t)); foreach (var r in p.Rows) foreach (var t in new[] { r.Text, r.Detail }) if (lang == "en" && t is not null && L.Words.TryGetValue(t, out var e) && e != t && !L.Words.Values.Contains(t)) left.Add(p.Id + " : " + t); ui.CloseNow(); ui.Show(p); return p.Id; });
                        if (lang == "fr") continue; Thread.Sleep(420); saved.Reset(); st.Post(() => shot = $"langue-{k:00}-{id}"); if (!saved.Wait(1500)) c.Check("photo " + id, false);
                    }
                    c.Check($"{lang} : {n} panneaux, aucun texte oublie {string.Join(" | ", left)}", left.Count == 0); c.Check($"{lang} : aucun texte coupe {string.Join(" | ", cut)}", cut.Count == 0);
                }
                st.Post(ui.CloseNow); foreach (var k in new[] { "meteo", "horloge", "systeme", "minuteur", "note" }) { st.Post(() => { settings.Widget = k; if (k == "minuteur") settings.TimerEnd = null; st.Refresh(1); }); Thread.Sleep(1100); saved.Reset(); st.Post(() => shot = "langue-w-" + k); if (!saved.Wait(1500)) c.Check("photo " + k, false); }
            } catch (Exception e) { c.Check(e.ToString(), false); }
            st.Post(st.Quit);
        }) { IsBackground = true }.Start();
        st.Run(); try { song.Kill(); } catch (InvalidOperationException) { } return c.Done("LANGUES");
    }
    public static int Run(bool player = false, bool fresh = false, bool music = false, bool assist = false) {
        L.Set("fr"); Directory.CreateDirectory("out"); var c = new Checker(); var dir = Directory.CreateTempSubdirectory("lw"); var file = Path.Combine(dir.FullName, "reglages.json");
        using var song = Process.Start(Environment.ProcessPath!, ["--dummy-media"]); var dummies = new[] { "Essai un", "Essai deux" }.Select(t => Process.Start(Environment.ProcessPath!, ["--dummy", t])).ToList(); Thread.Sleep(1200);
        var settings = new Settings { Pinned = Apps.ImportPins(), Announce = false, SongHistory = music };
        using var st = new Stage(); using var native = new NativeTaskbar(); using var sys = new SystemMonitor(); using var media = new MediaWatcher("LiquidWindows"); using var widgets = new WidgetData(); using var updates = new Updater(() => false); using var apps = new Apps(settings.Pinned);
        int w = st.Win.Bounds.Width, h = st.Win.Bounds.Height; int[] back = [];
        using var tex = st.Dev.CreateTexture2D(Gpu.Desc(w, h, BindFlags.ShaderResource)); st.TestSource = tex;
        void SetBack(bool light) { back = new int[w * h]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) back[y * w + x] = Backdrop(x, y, light); st.Dev.ImmediateContext.UpdateSubresource(back, tex, 0, (uint)w * 4); }
        SetBack(false);
        using var tray = new Tray { Items = Enumerable.Range(0, 8).Select(i => new TrayIcon(0, (uint)i, Guid.Empty, 0, 0, false, "Appli de fond " + i, Dot(i), i + 1)).ToList() };
        using var ui = new BarUi(st, apps, settings, file, native, sys, media, widgets, updates, false, tray); ui.TestPointer = new(-1, -1); ui.TestBass = ui.TestVoice = 0; string? shot = null; var saved = new ManualResetEventSlim();
        st.AfterFrame = () => { if (shot is null) return; Save(Gpu.Read(st.Dev, st.Win.Buffer), back, w, h, $"out/{shot}.png"); shot = null; saved.Set(); };
        void Shot(string n) { saved.Reset(); st.Post(() => shot = n); saved.Wait(3000); }

        PointF Mid(RectangleF r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);
        void Move(PointF p, int ms = 500) { st.Post(() => ui.TestPointer = p); Thread.Sleep(ms); }
        void Click(PointF p, bool right = false) { nint l = (int)p.Y << 16 | (int)p.X & 0xFFFF; Native.PostMessageW(st.Win.Handle, right ? 0x205u : 0x201u, 0, l); if (!right) Native.PostMessageW(st.Win.Handle, 0x202, 0, l); Thread.Sleep(550); }
        int me = -1; RectangleF Cell() => On(st, () => { me = ui.Entries.ToList().FindIndex(e => e.Windows.Any(x => x.Title.StartsWith("Essai"))); return me < 0 ? default : ui.Layout.Icons[me]; });
        PointF RowPoint(int i, float fx = 0.5f) => On(st, () => ui.RowCenter(i, fx));
        PointF RowOf(string t, float fx = 0.5f, int plus = 0) => On(st, () => { int i = ui.OpenPanel?.Rows.FindIndex(r => r.Text == t) ?? -1; if (i < 0) throw new InvalidOperationException($"ligne absente : {t} dans {ui.OpenPanel?.Id ?? "rien"}"); return ui.RowCenter(i + plus, fx); });
        Exception? error = null;
        new Thread(() => {
            try {
                st.Post(ui.Appear); var start = On(st, () => ui.Layout.Start); Move(Mid(start), 900);
                c.Check("barre affichee", On(st, () => st.Reveal == 1)); c.Check("icones chargees", On(st, () => ui.IconsReady)); Shot("ui-barre");
                PointF Btn(int i) => On(st, () => Mid(ui.Layout.Media![i]));
                if (music) {
                    PointF At(float dx) => On(st, () => { var s = ui.Layout.Right!.Value; return new PointF(s.X + dx * s.H, s.Y + s.H / 2); }); string Title() => On(st, () => media.Now?.Title ?? ""); static bool Near(Rgb a, Rgb b) => MathF.Abs(a.R - b.R) + MathF.Abs(a.G - b.G) + MathF.Abs(a.B - b.B) < 0.25f;
                    void Wheel(int n) { Native.PostMessageW(st.Win.Handle, 0x20A, n * 120 << 16, 0); Thread.Sleep(400); } var start1 = Mid(start);
                    bool Wait(Func<bool> f, int ms = 4000) { var w0 = Stopwatch.StartNew(); while (w0.ElapsedMilliseconds < ms) { if (On(st, f)) return true; Thread.Sleep(60); } return false; }
                    // Contours
                    Thread.Sleep(900); var c1 = On(st, () => ui.RimColors); c.Check($"contours rouge et or ({c1.A.R:F1} {c1.A.G:F1} {c1.A.B:F1})", On(st, () => ui.RimForce) > 0.9f && c1.A.R > 0.8f && c1.A.B < 0.5f); Shot("music-contours"); st.Post(() => ui.TestBass = 1); Thread.Sleep(300); Shot("music-basse"); st.Post(() => ui.TestBass = 0); Thread.Sleep(500);
                    // Changement de morceau par Maj + glisser
                    var from = At(0.5f); Move(from, 200); st.Post(() => ui.TestShift = true); Thread.Sleep(60); Native.PostMessageW(st.Win.Handle, 0x201, 0, (int)from.Y << 16 | (int)from.X); Move(new(from.X - 120, from.Y), 250); Shot("music-glisse"); Native.PostMessageW(st.Win.Handle, 0x202, 0, (int)from.Y << 16 | (int)from.X - 120); st.Post(() => ui.TestShift = false);
                    c.Check("Maj + glisser a gauche : morceau suivant", Wait(() => media.Now?.Title.StartsWith("Deux") == true)); c.Check("le lecteur n'a pas bouge", !settings.PlayerPlaced); c.Check("la couleur se propage", Wait(() => ui.Sweeping, 2500)); Thread.Sleep(350); Shot("music-vague"); Thread.Sleep(2200); var c2 = On(st, () => ui.RimColors); c.Check("nouvelle couleur", !Near(c1.A, c2.A) && c2.A.R < 0.6f && !On(st, () => ui.Sweeping));
                    // Grand lecteur
                    var cov = At(0.5f); Move(cov, 200); Click(cov); c.Check("clic sur la pochette : grand lecteur", On(st, () => ui.OpenPanel?.Id) == "big"); Thread.Sleep(900); Shot("music-grand");
                    Click(RowOf("Plein écran")); c.Check("grand lecteur : plein ecran ouvert", Wait(() => ui.CinemaNow is { Alive: true, Frames: > 5 }, 6000)); Native.PostMessageW(ui.CinemaNow!.Handle, 0x100, 27, 0); c.Check("plein ecran ferme avec Echap", Wait(() => ui.CinemaNow is { Alive: false })); c.Check("la barre marche toujours", On(st, () => st.Shown || st.Live)); Move(cov, 300); Click(cov); c.Check("grand lecteur rouvert", On(st, () => ui.OpenPanel?.Id) == "big"); Thread.Sleep(500);
                    int cells = On(st, () => ui.OpenPanel!.Rows.FindIndex(r => r.Cells is not null)); PointF Cel(int i) => On(st, () => ui.RowCenter(cells, (i + 0.5f) / 5)); var can = On(st, () => (media.Now?.CanShuffle, media.Now?.CanRepeat, media.Now?.Duration)); Console.WriteLine($"(faux lecteur : aleatoire {can.CanShuffle}, repetition {can.CanRepeat}, duree {can.Duration})");
                    Click(Cel(2)); c.Check("grand lecteur : pause", Wait(() => media.Now is { Playing: false })); Click(Cel(2)); c.Check("grand lecteur : lecture", Wait(() => media.Now is { Playing: true }));
                    if (can.CanShuffle == true) { Click(Cel(0)); Thread.Sleep(1600); c.Check("aleatoire", On(st, () => media.Now is { Shuffle: true })); Click(Cel(0)); } if (can.CanRepeat == true) { Click(Cel(4)); Thread.Sleep(1600); c.Check("repetition", On(st, () => media.Now is { Repeat: not 0 })); }
                    int vol = On(st, () => ui.OpenPanel!.Rows.FindIndex(r => r.GlyphClick is not null)); c.Check("volume du lecteur seul", vol > 0); if (vol > 0) { Click(RowPoint(vol, 0.5f)); Thread.Sleep(1200); var v = Mixer.Read().Where(m => m.Name.Contains("Liquid")).Select(m => m.Volume).FirstOrDefault(); c.Check($"volume a la moitie ({v:F2})", Math.Abs(v - 0.5f) < 0.06f); }
                    st.Post(ui.CloseNow); Move(At(2.2f), 900); Wheel(2); Thread.Sleep(900); var v2 = Mixer.Read().Where(m => m.Name.Contains("Liquid")).Select(m => m.Volume).FirstOrDefault(); c.Check($"molette : volume du lecteur ({v2:F2})", v2 is > 0.54f and < 0.65f); Move(start1, 300);
                    // Arret programme
                    st.Post(() => ui.StopSleep(DateTime.UtcNow.AddSeconds(8))); Native.PostMessageW(st.Win.Handle, 0x2B1, 7, 0); Thread.Sleep(6600); c.Check("session verrouillee : rien d'affiche", On(st, () => !st.Live)); var low = Mixer.Read().Where(m => m.Name.Contains("Liquid")).Select(m => m.Volume).FirstOrDefault(); c.Check($"arret programme : le son baisse ({low:F2})", low < 0.2f); c.Check("arret programme : pause", Wait(() => media.Now is { Playing: false })); Thread.Sleep(3600); var up = Mixer.Read().Where(m => m.Name.Contains("Liquid")).Select(m => m.Volume).FirstOrDefault(); c.Check($"arret programme : volume rendu ({up:F2})", Math.Abs(up - v2) < 0.03f && On(st, () => ui.Sleep.End is null)); Native.PostMessageW(st.Win.Handle, 0x2B1, 8, 0); st.Post(ui.Appear); Thread.Sleep(2200); c.Check("musique arretee : contours eteints", On(st, () => ui.RimForce) < 0.1f); st.Post(media.Toggle); Wait(() => media.Now is { Playing: true });
                    // Paroles, vinyle, fond, historique
                    c.Check("paroles eteintes au depart", !new Settings().Lyrics); st.Post(() => { settings.Lyrics = true; settings.Vinyl = settings.CoverBack = true; ui.LyricStore.Put(media.Now!, "[00:00.00]Une phrase d'essai\n[00:08.00]Puis une autre, un peu plus longue\n[00:16.00]Encore une\n[00:24.00]Et la suite\n[00:32.00]Presque fini\n[00:40.00]Fin de l'essai\n[00:50.00]Bis"); }); c.Check("paroles au-dessus du lecteur", Wait(() => ui.Line.Length > 0)); float s0 = On(st, () => ui.Spin); Thread.Sleep(700); c.Check("vinyle tourne", On(st, () => ui.Spin) != s0); Shot("music-paroles"); SetBackOn(true); Shot("music-clair"); SetBackOn(false);
                    // Karaoke : mots minutes, puis phrase plus longue que l'ecran ne le permet
                    string Yaml(string text, double step) { var w = text.Split(' '); var sb = new System.Text.StringBuilder("version: \"1.0\"\nlines:\n"); for (double t0 = 0; t0 < 90; t0 += w.Length * step) { sb.Append("- text: x\n  words:\n"); for (int i = 0; i < w.Length; i++) sb.Append($"  - text: \"{w[i]} \"\n    start_ms: {(int)((t0 + i * step) * 1000)}\n    end_ms: {(int)((t0 + (i + 1) * step) * 1000)}\n"); } return sb.ToString(); }
                    st.Post(() => ui.LyricStore.Put(media.Now!, Yaml("Chaque mot grossit au bon moment", 0.5))); Wait(() => ui.Line.StartsWith("Chaque")); int good = 0, seen = 0; var big = new HashSet<int>();
                    for (int k = 0; k < 60; k++) { var (at, gr) = On(st, () => (ui.LineTime, Enumerable.Range(0, 6).Select(ui.WordGrow).ToArray())); double inWord = at % 0.5; int on = (int)(at % 3 / 0.5); if (inWord is > 0.02 and < 0.38) { seen++; if (gr[on] > 0.99f && Array.IndexOf(gr, gr.Max()) == on) { good++; big.Add(on); } } Thread.Sleep(50); if (k is 10 or 26 or 42) Shot($"karaoke-{k}"); }
                    c.Check($"le mot chante est le plus gros ({good}/{seen}, {big.Count} mots)", seen > 15 && good == seen && big.Count == 6);
                    st.Post(() => { settings.LyricSize = 1.6f; ui.LyricStore.Put(media.Now!, Yaml("Une phrase beaucoup trop longue pour tenir entierement dans la petite goutte de verre au-dessus du lecteur", 0.35)); }); Wait(() => ui.Line.StartsWith("Une phrase")); Thread.Sleep(3200); Shot("karaoke-long"); SetBackOn(true); Shot("karaoke-clair"); SetBackOn(false); st.Post(() => settings.LyricSize = 1);
                    c.Check("historique : 2 morceaux, le dernier devant", On(st, () => ui.Songs.Songs.Count == 2 && ui.Songs.Songs[0].Title.StartsWith("Deux")));
                    Click(At(0.5f), true); c.Check("reglages du lecteur", On(st, () => ui.OpenPanel?.Id) == "player"); Click(RowOf("Couleurs et effets") is var q && q.Y > 0 && On(st, () => ui.OpenPanel!.ContentHeight > LiquidWindows.Ui.Panel.MaxHeight) ? Reach("Couleurs et effets") : q); c.Check("page des effets", On(st, () => ui.OpenPanel?.Id) == "effects"); Shot("music-effets"); Click(RowOf("Contours de la pochette")); Thread.Sleep(1800); st.Post(() => ui.OpenPanel!.Scroll = 0); c.Check("contours coupes", !settings.Rim && On(st, () => ui.RimForce) < 0.05f); st.Post(() => { settings.Rim = true; settings.Lyrics = false; ui.CloseNow(); });
                    // Annonce, barre cachee
                    st.Post(() => settings.Announce = true); Move(new(5, 5), 1600); c.Check("barre cachee, rien d'affiche", On(st, () => !st.Shown && !st.Live)); media.Previous(); Thread.Sleep(300); c.Check("nouveau morceau : annonce dans le coin", Wait(() => ui.Announcing && st.Live && !st.Shown && ui.Player.Free, 6000)); Thread.Sleep(900); Shot("music-annonce"); c.Check("puis elle repart", Wait(() => !st.Live, 8000));
                    PointF Reach(string t) { st.Post(() => ui.OpenPanel!.Scroll = 9999); Thread.Sleep(50); st.Post(() => ui.OpenPanel!.Update()); Thread.Sleep(200); return RowOf(t); } void SetBackOn(bool l) { st.Post(() => SetBack(l)); Thread.Sleep(900); }
                    return;
                }
                if (assist) {
                    bool Wait(Func<bool> f, int ms = 5000) { var w0 = Stopwatch.StartNew(); while (w0.ElapsedMilliseconds < ms) { if (On(st, f)) return true; Thread.Sleep(60); } return false; }
                    void Type(string t) { foreach (char ch in t) Native.PostMessageW(st.Win.Handle, 0x102, ch, 0); Thread.Sleep(350); } void Press(int k) { Native.PostMessageW(st.Win.Handle, 0x100, k, 0); Thread.Sleep(200); }
                    FoundApp? started = null; st.Post(() => ui.TestStart = a => started = a); List<Row> Rows() => On(st, () => ui.OpenPanel?.Rows.ToList() ?? []);
                    // Recherche
                    var loupe = Mid(On(st, () => ui.Layout.Search!.Value)); Move(loupe, 400); Shot("aide-loupe"); Click(loupe); c.Check("loupe : recherche ouverte", On(st, () => ui.OpenPanel?.Id) == "search"); Thread.Sleep(600); Shot("aide-recherche-vide"); c.Check($"liste des applis lue ({Catalog.All?.Count})", Wait(() => Catalog.All is { Count: > 20 }));
                    float tall = On(st, () => ui.OpenPanel!.ContentHeight); Type("param"); var r1 = Rows(); c.Check($"param : {string.Join(", ", r1.Skip(2).Where(r => r.Text.Length > 0).Select(r => r.Text))}", r1.Count > 2 && r1[2].Text.StartsWith("Param")); Thread.Sleep(700); Shot("aide-recherche"); c.Check("le panneau garde sa hauteur", On(st, () => ui.OpenPanel!.ContentHeight) == tall);
                    Press(40); c.Check("fleche bas : ligne suivante", Rows().FindIndex(r => r.Hot) == Math.Min(3, 1 + Rows().Count(r => r.Click is not null))); Press(38); Type("\r"); c.Check($"Entree : ouvre {started?.Name}", started?.Name.StartsWith("Param") == true && Wait(() => ui.OpenPanel is null));
                    started = null; Click(loupe); Type("zzqqxx"); c.Check("rien : message", Rows().Any(r => r.Text == "Aucune appli trouvée")); Type("\r"); c.Check("rien : Entree ne lance rien", started is null); for (int i = 0; i < 9; i++) Type("\b"); Type("\uD83D\uDE00"); c.Check("emoji : la barre tient", Rows().Count == 8); Type("\b"); c.Check("effacer un emoji", On(st, () => ui.OpenPanel!.Rows[1].Input!()) == ""); Type("essai"); c.Check("fenetre ouverte trouvee ou message", Rows().Count == 8); Type("\u001b"); c.Check("Echap ferme", Wait(() => ui.OpenPanel is null));
                    int starts = 0; st.Post(() => ui.TestStart = _ => starts++); Click(loupe); Type("e"); var hit = On(st, () => ui.RowCenter(4, 0.5f)); Move(hit, 300); c.Check("souris : une seule ligne marquee, celle d'Entree", Rows().FindIndex(r => r.Hot) == 4); Press(38); c.Check("les fleches reprennent la main", Rows().FindIndex(r => r.Hot) == 3); Shot("aide-choix");
                    foreach (int _ in new int[2]) Native.PostMessageW(st.Win.Handle, 0x102, 13, 0); Thread.Sleep(600); c.Check($"double Entree : une seule ouverture ({starts})", starts == 1); Click(loupe); Type("e"); foreach (int _ in new int[2]) { nint l = (int)hit.Y << 16 | (int)hit.X; Native.PostMessageW(st.Win.Handle, 0x201, 0, l); Native.PostMessageW(st.Win.Handle, 0x202, 0, l); Thread.Sleep(120); } Thread.Sleep(500); c.Check($"double-clic : une seule ouverture ({starts})", starts == 2);
                    st.Post(() => settings.Search = false); Thread.Sleep(500); c.Check("loupe retiree", On(st, () => ui.Layout.Search is null)); st.Post(() => settings.Search = true); Thread.Sleep(400);
                    // Reflet
                    st.Post(ui.Appear); Move(loupe, 1200); c.Check("barre la pour le reflet", On(st, () => st.Shown));
                    var on = On(st, () => ui.Layout.Bar); var edge = new PointF(on.X + on.W * 0.42f, on.Y + 8); Move(edge, 900); var sh = On(st, () => st.Glass.Shine); c.Check($"reflet sous la souris ({sh.X - edge.X:F0} {sh.Y - edge.Y:F0}, force {sh.Force:F2})", MathF.Abs(sh.X - edge.X) < 2 && sh.Force > 0.9f); Shot("aide-reflet"); st.Post(() => SetBack(true)); Thread.Sleep(900); Shot("aide-reflet-clair"); st.Post(() => SetBack(false)); st.Post(() => settings.Shine = false); Thread.Sleep(900); c.Check("reflet retire", On(st, () => st.Glass.Shine.Force) == 0); Shot("aide-sans-reflet"); st.Post(() => settings.Shine = true);
                    // Batterie
                    st.Post(() => { ui.TestFull = false; ui.TestPointer = new(5, 5); }); c.Check("barre cachee", Wait(() => !st.Shown)); st.Post(() => ui.TestBattery = (60, false)); Thread.Sleep(2200); c.Check("60 % : rien", On(st, () => !st.Shown && !ui.BatteryLow)); st.Post(() => ui.TestBattery = (18, false)); c.Check("18 % : la barre monte", Wait(() => st.Shown && ui.BatteryLow)); Thread.Sleep(900); Shot("aide-batterie"); c.Check("puis elle repart", Wait(() => !st.Shown, 13000)); Thread.Sleep(2500); c.Check("une seule fois", On(st, () => !st.Shown));
                    st.Post(() => ui.TestBattery = (13, false)); c.Check("13 % : nouveau rappel", Wait(() => st.Shown)); st.Post(() => ui.TestBattery = (13, true)); c.Check("chargeur branche : fini", Wait(() => !ui.BatteryLow && !st.Shown, 6000)); st.Post(() => { ui.TestFull = true; ui.TestBattery = (9, false); }); Thread.Sleep(2600); c.Check("plein ecran : pas de barre", On(st, () => !st.Shown && ui.BatteryLow)); st.Post(() => ui.TestFull = false); c.Check("film fini : l'alerte arrive", Wait(() => st.Shown)); st.Post(() => settings.BatteryAlert = false); Thread.Sleep(1500); c.Check("alerte retiree", On(st, () => !ui.BatteryLow));
                    // Lecteur ouvert a la main : il est lui-meme en plein ecran, et c'est lui qui previent.
                    st.Post(() => { ui.TestTrack = new Track("Morceau d'essai", "Artiste", true, true, true, null, 0, 20, 200, true); ui.TestBattery = (60, false); settings.BatteryAlert = true; ui.OpenCinema(); }); c.Check("lecteur en plein ecran ouvert", Wait(() => ui.CinemaNow is { Alive: true, Frames: > 5 }, 8000)); st.Post(() => { ui.TestFull = true; ui.TestBattery = (17, false); }); c.Check("batterie faible : le lecteur previent", Wait(() => ui.CinemaNow!.Toast.StartsWith("Batterie faible"))); c.Check("et la barre reste cachee", On(st, () => !st.Shown)); ui.CinemaNow!.Close(); Wait(() => ui.CinemaNow is { Alive: false }); st.Post(() => { ui.TestFull = false; settings.BatteryAlert = false; ui.TestTrack = null; }); Thread.Sleep(800);
                    // Ecran de veille
                    var tune = new Track("Morceau d'essai", "Artiste", true, true, true, null, 0, 20, 200, true); st.Post(() => { ui.TestTrack = tune; ui.TestIdle = 900; }); Thread.Sleep(2500); c.Check("eteint au depart : rien", On(st, () => ui.CinemaNow is not { Alive: true })); st.Post(() => { settings.Cinema.Saver = true; ui.TestIdle = 100; }); Thread.Sleep(2200); c.Check("pas encore l'heure", On(st, () => ui.CinemaNow is not { Alive: true }));
                    st.Post(() => { ui.TestTrack = tune with { Video = true }; ui.TestIdle = 900; }); Thread.Sleep(2200); c.Check("film dans une fenetre : rien", On(st, () => ui.CinemaNow is not { Alive: true })); st.Post(() => ui.TestTrack = tune with { Playing = false }); Thread.Sleep(1500); c.Check("musique en pause : rien", On(st, () => ui.CinemaNow is not { Alive: true })); st.Post(() => { ui.TestTrack = tune; ui.TestFull = true; }); Thread.Sleep(2200); c.Check("jeu en plein ecran : rien", On(st, () => ui.CinemaNow is not { Alive: true })); st.Post(() => ui.TestFull = false);
                    c.Check("musique et personne : il s'ouvre", Wait(() => ui.CinemaNow is { Alive: true, Saver: true, Frames: > 5 }, 8000)); (uint, int, int, bool) act = (1, 500, 500, false); ui.CinemaNow!.TestInput = () => act; Thread.Sleep(500); act = (2, 503, 500, false); Thread.Sleep(400); act = (3, 503, 500, true); Thread.Sleep(400); c.Check("ni un tremblement ni une touche de volume ne le ferment", On(st, () => ui.CinemaNow is { Alive: true }));
                    act = (4, 560, 500, false); c.Check("souris bougee : ferme", Wait(() => ui.CinemaNow is { Alive: false })); Thread.Sleep(3000); c.Check("il ne se rouvre pas aussitot", On(st, () => ui.CinemaNow is { Alive: false }));
                    return;
                }
                if (fresh) {
                    void Down(PointF p) => Native.PostMessageW(st.Win.Handle, 0x201, 0, (int)p.Y << 16 | (int)p.X & 0xFFFF);
                    void Up(PointF p) { Native.PostMessageW(st.Win.Handle, 0x202, 0, (int)p.Y << 16 | (int)p.X & 0xFFFF); Thread.Sleep(500); }
                    void Drag(PointF a, PointF b) { Move(a, 200); Down(a); Thread.Sleep(100); for (int i = 1; i <= 12; i++) Move(new(a.X + (b.X - a.X) * i / 12, a.Y + (b.Y - a.Y) * i / 12), 30); Thread.Sleep(200); Up(b); }
                    string Ids() => On(st, () => string.Join("|", ui.Entries.Select(e => e.AppId)));
                    // Applis
                    var spot = Cell(); Move(Mid(spot), 1100); c.Check("apercu ouvert au survol", On(st, () => ui.OpenPanel?.Id.StartsWith("p:") == true)); int n = On(st, () => ui.OpenPanel?.Rows[0].Thumbs?.Count ?? 0), live = On(st, () => ui.Previews.Count); c.Check($"miniatures en direct : {live} sur {n}", n >= 2 && live == n);
                    var at = On(st, () => ui.Previews.Places.Select(r => { r.Offset(-st.Win.Bounds.X, -st.Win.Bounds.Y); return (RectangleF)r; }).ToArray()); c.Check("miniatures au-dessus de la barre", at.All(r => r.Bottom < spot.Y && r.Y > 0)); Shot("neuf-apercu");
                    // Seule la zone des miniatures d'essai est relue a l'ecran.
                    if (Environment.GetEnvironmentVariable("GLASS_NO_EXCLUDE") is not null) { int k = 0; foreach (var r in On(st, () => ui.Previews.Places.ToArray())) { using var b = new Bitmap(r.Width, r.Height); using (var gr = Graphics.FromImage(b)) gr.CopyFromScreen(r.Location, Point.Empty, r.Size); b.Save($"out/miniature-{k++}.png"); } return; }
                    Move(new(5, 5), 200); st.Post(() => ui.TestPointer = Mid((ui.Layout.Start))); Thread.Sleep(900); c.Check("souris partie : apercu ferme, miniatures rendues", On(st, () => ui.OpenPanel is null && ui.Previews.Count == 0));
                    var before = Ids(); int count = On(st, () => ui.Layout.Icons.Count); Drag(Mid(On(st, () => ui.Layout.Icons[0])), Mid(On(st, () => ui.Layout.Icons[2])) is var to ? new PointF(to.X + 12, to.Y) : default); var after = Ids(); var was = before.Split('|'); c.Check("appli glissee de la 1re a la 3e place", after.Split('|')[2] == was[0] && after.Split('|')[0] == was[1]); c.Check("ordre retenu", settings.Order?[2] == was[0]); c.Check("glisser n'ouvre rien", On(st, () => ui.OpenPanel is null && ui.Dragging is null));
                    st.Post(() => { settings.Order = null; apps.SetOrder(null); }); Thread.Sleep(200); c.Check("ordre d'origine rendu", Ids() == before);
                    var d3 = Process.Start(Environment.ProcessPath!, ["--dummy", "(3) Essai trois"]); dummies.Add(d3); Thread.Sleep(2600); c.Check("pastille : 3", On(st, () => ui.Entries.Max(e => ui.BadgeOf(e))) == 3); Shot("neuf-pastille"); d3.Kill(); Thread.Sleep(900); c.Check("pastille partie avec la fenetre", On(st, () => ui.Entries.All(e => ui.BadgeOf(e) <= 0)));
                    // Agenda, minuteur, volumes
                    var clock = On(st, () => new PointF(ui.Layout.Status.Right - 30, ui.Layout.Status.Y + ui.Layout.Status.Height / 2)); Move(clock, 200); Click(clock); c.Check("clic sur l'heure : agenda", On(st, () => ui.OpenPanel?.Id) == "calendar"); c.Check("aujourd'hui marque une fois", On(st, () => ui.OpenPanel!.Rows.Where(r => r.Cells is not null).Sum(r => r.Cells!.Count(x => x.On))) == 1); Shot("neuf-agenda");
                    var title = On(st, () => ui.OpenPanel!.Rows[0].Text); Click(RowPoint(1, 0.9f)); c.Check("mois suivant", On(st, () => ui.OpenPanel!.Rows[0].Text) != title);
                    Click(On(st, () => ui.RowCenter(ui.OpenPanel!.Rows.Count - 1, 0.5f))); c.Check("minuteur ouvert", On(st, () => ui.OpenPanel?.Id) == "timer"); Click(RowPoint(1, 0.25f)); double left = On(st, () => (settings.TimerEnd - DateTime.UtcNow)?.TotalMinutes ?? 0); c.Check($"minuteur de 5 minutes ({left:F2})", left is > 4.9 and <= 5); Shot("neuf-minuteur");
                    st.Post(() => { ui.CloseNow(); ui.TestPointer = new(5, 5); }); Thread.Sleep(1300); c.Check("barre masquee avant la fin", On(st, () => !st.Shown)); st.Post(() => ui.StartTimer(TimeSpan.FromSeconds(1))); Thread.Sleep(3000); c.Check("fin du minuteur : la barre monte et previent", On(st, () => st.Shown && ui.Ringing && ui.OpenPanel?.Id == "ring")); c.Check("fin du minuteur : vague", On(st, () => ui.BassLook.Wave) > 0.5f || On(st, () => ui.BassLook.Wave) > 0.5f); Shot("neuf-fin"); Click(RowPoint(2)); c.Check("arrete", On(st, () => !ui.Ringing && settings.TimerEnd is null));
                    var vol = On(st, () => ui.Layout.Status); Move(new(vol.X + 20, vol.Y + vol.Height / 2), 200); st.Post(ui.Appear); Thread.Sleep(600); Click(new(vol.X + 20, vol.Y + vol.Height / 2)); int mix = On(st, () => ui.OpenPanel!.Rows.FindIndex(r => r.Text == "Volume par appli")); Click(RowPoint(mix)); Thread.Sleep(1500);
                    var own = On(st, () => sys.Mixer.ToArray()).FirstOrDefault(x => x.Name.Contains("Liquid")); c.Check("volumes : le faux lecteur est liste", own is not null); Shot("neuf-volumes");
                    if (own is not null) { sys.SetApp(own.Key, 0.4f, null); Thread.Sleep(900); var read = Mixer.Read().First(x => x.Key == own.Key); c.Check($"volume d'une seule appli change ({read.Volume:F2})", Math.Abs(read.Volume - 0.4f) < 0.02f); sys.SetApp(own.Key, own.Volume, own.Muted); Thread.Sleep(900); c.Check("volume rendu", Math.Abs(Mixer.Read().First(x => x.Key == own.Key).Volume - own.Volume) < 0.02f); }
                    // Themes
                    foreach (var t in Themes.All) { st.Post(() => { settings.Theme = t.Id; settings.ThemeAmount = 0.7f; ui.ApplyTheme(ThemeFile.Export(settings)); }); Thread.Sleep(500); if (t.Id != "verre") Shot("neuf-theme-" + t.Id); } c.Check("fichier etranger refuse", !On(st, () => ui.ApplyTheme("{}"))); st.Post(() => { settings.Theme = "verre"; ui.ApplyTheme(ThemeFile.Export(settings)); ui.CloseNow(); });
                    // Presse-papiers : la vraie copie de l'utilisateur n'est pas touchee.
                    On(st, () => { ui.Clipboard.Add("secret"); return 0; }); c.Check("presse-papiers eteint au depart", !settings.Clipboard); On(st, () => { ui.Clipboard.Watch(true); for (int i = 0; i < 20; i++) ui.Clipboard.Add("texte " + i); ui.Clipboard.Add("texte 10"); return 0; }); c.Check("15 textes, le dernier devant, sans doublon", On(st, () => ui.Clipboard.Items.Count == 15 && ui.Clipboard.Items[0] == "texte 10" && ui.Clipboard.Items.Distinct().Count() == 15)); On(st, () => { ui.Clipboard.Watch(false); return 0; }); c.Check("desactive : tout est oublie", On(st, () => ui.Clipboard.Items.Count) == 0);
                    // Lecteur
                    st.Post(() => { ui.TestTrack = new Track("Morceau d'essai", "Artiste", true, true, true, null, 0, 20, 200, true) ; settings.PlayerFold = false; ui.TestPointer = Mid((ui.Layout.Start)); ui.Appear(); }); Thread.Sleep(1500);
                    GlassShape Pl() => On(st, () => ui.Player.Shape ?? default); var p0 = Pl(); c.Check("lecteur sorti", p0.W > 100); Drag(new(p0.X + p0.H + 10, p0.Y + 20), new(500, 300)); var p1 = Pl(); c.Check($"lecteur pose en ({p1.X:F0}, {p1.Y:F0})", settings.PlayerPlaced && settings.PlayerStay && p1.Y < h / 2 && p1.X < w / 2); Shot("neuf-lecteur");
                    Click(new(p1.X + 40, p1.Y + p1.H / 2), true); c.Check("clic droit : reglages a cote de lui", On(st, () => ui.OpenPanel?.Id) == "player"); Move(new(p1.X + 60, p1.Bottom + 120), 400); Shot("neuf-lecteur-menu"); st.Post(ui.CloseNow);
                    Move(new(w - 5, 5), 1800); var p2 = Pl(); c.Check("barre partie : il reste a sa place", On(st, () => !st.Shown && st.Live) && p2.Y < h / 2); st.Post(() => { ui.TestPointer = Mid((ui.Layout.Start)); ui.Appear(); }); Thread.Sleep(2500); c.Check("barre montee : il la rejoint", On(st, () => ui.Player.Docked) && Math.Abs(Pl().Y - On(st, () => ui.Layout.Bar.Y)) < 3);
                    st.Post(() => settings.PlayerJoin = false); Move(new(w - 5, 5), 2200); st.Post(() => { ui.TestPointer = Mid((ui.Layout.Start)); ui.Appear(); }); Thread.Sleep(1800); c.Check("sans rejoindre : il reste a sa place", On(st, () => !ui.Player.Docked) && Pl().Y < h / 2);
                    // Plein ecran
                    st.Post(() => ui.TestFull = true); Thread.Sleep(1800); c.Check("plein ecran, au depart : tout est masque", On(st, () => !st.Shown && !st.Live)); st.Post(() => settings.PlayerFull = true); Thread.Sleep(2600); c.Check("option activee : le lecteur seul reste", On(st, () => !st.Shown && st.Live && ui.Player.Shape is not null)); c.Check("mode jeu : effets et capture coupes", On(st, () => ui.Quiet && st.NoSource && !st.UseCapture)); Shot("neuf-plein-ecran"); st.Post(() => { ui.TestFull = null; settings.PlayerFull = false; }); Thread.Sleep(1500); c.Check("retour : le verre reprend", On(st, () => !ui.Quiet && !st.NoSource));
                    var p3 = Pl(); PointF title2 = new(p3.X + p3.H + 8, p3.Y + 20); Move(title2, 700); p3 = Pl(); title2 = new(p3.X + p3.H + 8, p3.Y + 20); Down(title2); Native.PostMessageW(st.Win.Handle, 0x202, 0, (int)title2.Y << 16 | (int)title2.X); Thread.Sleep(120); Down(title2); Up(title2); Move(new(w - 5, 5), 1500); c.Check("double-clic : retour dans son coin", !settings.PlayerPlaced && Pl().Y > h / 2);
                    return;
                }
                if (player) { Thread.Sleep(900);
                // --- 1.1.1 : lecteur dans le coin, rebond, basses, styles de barre ---
                st.Post(() => SetBack(false)); PointF Pl() => On(st, () => new PointF(ui.Layout.Right!.Value.X + 40, ui.Layout.Bar.Y + ui.Layout.Bar.H / 2)); GlassShape At() => On(st, () => ui.Player.Shape ?? default);
                Move(Pl()); Click(Pl(), true); c.Check("clic droit sur le lecteur : ses reglages", On(st, () => ui.OpenPanel?.Id) == "player"); Shot("ui-lecteur"); Click(RowOf("Toujours affiché")); c.Check("toujours affiche", settings.PlayerStay); Click(RowOf("Effet de rebond")); Click(RowOf("Effet de rebond")); c.Check("rebond : retire puis remis", settings.PlayerBounce); st.Post(ui.CloseNow);
                Move(new(5, 5), 2600); var rest = At(); c.Check($"barre descendue, lecteur en petit dans le coin ({rest.X:F0}+{rest.W:F0} sur {w})", On(st, () => !st.Shown && st.Live) && MathF.Abs(w - rest.Right - 10 * On(st, () => st.Scale)) < 2 && rest.W < 260); Shot("ui-coin");
                var inside = new PointF(rest.X + 60, rest.Y + rest.H / 2); Move(inside, 700); c.Check("souris dessus : il s'agrandit, la barre reste cachee", At().W > 350 && On(st, () => !st.Shown)); Shot("ui-coin-souris"); Click(Btn(2)); Thread.Sleep(900); c.Check("pause depuis le coin", On(st, () => media.Now is { Playing: false }));
                st.Post(() => ui.FoldAfter = 1); Move(new(5, 5), 2500); c.Check("en pause : il se cache, tout s'arrete", On(st, () => !st.Live)); st.Post(media.Toggle); Thread.Sleep(3500); c.Check("la musique reprend : il revient", On(st, () => st.Live && !st.Shown && ui.Player.Free));
                (int Hits, float Low, float Push) Climb() { int h0 = ui.Player.Hits; st.Post(() => { ui.TestPointer = Mid(ui.Layout.Status); ui.Appear(); }); int hits = 0; float low = 9999, push = 0; bool was = false; var sw = Stopwatch.StartNew(); while (sw.ElapsedMilliseconds < 2600) { var o = On(st, () => (P: ui.Player.Shape ?? default, B: ui.Layout.Bar, D: ui.Player.Docked)); if (o.D) { float gap = o.P.X - o.B.Right; low = MathF.Min(low, gap); push = MathF.Max(push, MathF.Abs(o.B.X + o.B.W / 2 - w / 2f)); bool near = ui.Player.Hits > h0; was |= near; } Thread.Sleep(4); } hits = ui.Player.Hits - h0; return (hits, low, push); }
                var b1 = Climb(); var end1 = On(st, () => ui.Player.Shape!.Value.X - ui.Layout.Bar.Right); c.Check($"rebond : {b1.Hits} choc(s), barre poussee de {b1.Push:F1} px, cale a {end1:F1} px", b1.Hits >= 1 && b1.Push > 3 && MathF.Abs(end1 - 15 * On(st, () => st.Scale)) < 1.5f);
                Move(new(5, 5), 2600); settings.PlayerBounce = false; var b2 = Climb(); c.Check($"sans rebond : {b2.Hits} choc, barre immobile ({b2.Push:F1})", b2.Hits == 0 && b2.Push < 0.6f); settings.PlayerBounce = true;
                Click(On(st, () => { var r = ui.Layout.Media![4]; return new PointF(r.X + r.Width / 2, r.Y + r.Height / 2); })); Thread.Sleep(500); c.Check($"progression : clic au milieu ({media.Now?.Now:F0} s sur {media.Now?.Duration:F0})", media.Now is { Duration: > 80 } q && (!q.CanSeek || q.Now is > 38 and < 55));
                settings.PlayerTint = true; Thread.Sleep(300); Shot("ui-teinte"); st.Post(() => SetBack(true)); Thread.Sleep(900); Shot("ui-teinte-claire"); st.Post(() => SetBack(false)); settings.PlayerTint = false;
                float Peak(string mode) {
                    settings.BassMode = mode; ui.TestBass = 0; Thread.Sleep(1500); ui.TestBass = 1; float m = 0; for (int i = 0; i < 26; i++) { var o = On(st, () => (B: ui.BassLook, Y: ui.Shake.Y)); m = MathF.Max(m, mode switch { "vague" => o.B.Wave, "pulsation" => o.B.Pulse, "saut" => o.B.Hop, _ => MathF.Abs(o.Y) }); Thread.Sleep(10); if (i == 9) Shot((On(st, () => st.Shown) ? "ui-basse-" : "ui-basse-seul-") + mode); } ui.TestBass = 0; return m; }
                var modes = new[] { "vague", "pulsation", "saut", "tremblement" }; var peaks = modes.Select(Peak).ToArray(); c.Check($"basses : vague {peaks[0]:F1}, pulsation {peaks[1]:F1}, saut {peaks[2]:F1}, tremblement {peaks[3]:F1}", peaks[0] is > 4 and < 14 && peaks[1] > 0.7f && peaks[2] > 5 && peaks[3] is > 2 and < 8);
                settings.BassMode = "vague"; Thread.Sleep(1500);
                foreach (var f in new[] { 60f, 420, 760 }) { st.Post(() => { ui.TestFront = f; ui.TestHold = true; ui.TestBass = 1; }); Thread.Sleep(1100); Shot($"ui-vague-{f:F0}"); st.Post(() => { ui.TestHold = false; ui.TestBass = 0; }); Thread.Sleep(1700); }
                settings.Bass = false; float none = Peak("vague"); settings.Bass = true; Thread.Sleep(1500); c.Check("basses : retirees, puis calme", none == 0 && On(st, () => ui.BassLook) == default);
                float Wavy(int ms = 700) { float m = 0; var t = Stopwatch.StartNew(); while (t.ElapsedMilliseconds < ms) { m = MathF.Max(m, On(st, () => ui.BassLook.Wave)); Thread.Sleep(10); } return m; }
                ui.TestVoice = 1; float vOff = Wavy(); settings.Voice = true; Thread.Sleep(600); float vOn = Wavy(); Shot("ui-voix"); settings.Voice = false; Thread.Sleep(1200); c.Check($"voix et melodie : retiree {vOff:F1}, mise {vOn:F1}", vOff == 0 && vOn is > 2 and < 6 && Wavy(200) == 0); ui.TestVoice = 0;
                st.Post(media.Toggle); Thread.Sleep(1200); settings.Bass = false; float pc = Peak("vague"); settings.PcSound = false; float pcOff = Peak("vague"); settings.Bass = settings.PcSound = true; c.Check($"sons du PC sans musique : {pc:F1}, retires {pcOff:F1}", pc > 4 && pcOff == 0); st.Post(media.Toggle); Thread.Sleep(1500);
                st.Post(() => ui.Open(new("bass", Mid(ui.Layout.Start).X, 340, ui.BassRows))); Thread.Sleep(900); Shot("ui-sons"); st.Post(ui.CloseNow);
                Move(new(5, 5), 2600); c.Check("basses : vague sur le lecteur seul", Peak("vague") > 3 && On(st, () => !st.Shown)); Thread.Sleep(1500);
                settings.PlayerLeft = true; Thread.Sleep(900); var lft = At(); c.Check($"coin gauche ({lft.X:F0})", lft.X < 20); Shot("ui-coin-gauche"); st.Post(() => { ui.TestPointer = Mid(ui.Layout.Status); ui.Appear(); }); Thread.Sleep(2200); c.Check("coin gauche : lecteur a gauche, widget a droite", On(st, () => ui.Layout.Right!.Value.Right < ui.Layout.Bar.X && ui.Layout.Left!.Value.X > ui.Layout.Bar.Right)); settings.PlayerLeft = settings.PlayerStay = false;
                float auto_ = On(st, () => ui.Layout.Bar.H); settings.Width = 5000; settings.Stretch = "titres"; Thread.Sleep(900); Shot("ui-etire-titres"); c.Check("etiree A : titres", On(st, () => ui.Layout.Icons.Any(r => r.Width > ui.Layout.Cell + 30) || ui.Entries.All(e => e.Windows.Count == 0)));
                settings.Stretch = "taille"; Thread.Sleep(700); Shot("ui-etire-taille"); c.Check($"etiree B : hauteur {auto_:F0} -> {On(st, () => ui.Layout.Bar.H):F0}", On(st, () => ui.Layout.Bar.H > auto_ * 1.05f && ui.Layout.Bar.X > 0 && (ui.Layout.Right?.Right ?? 0) <= w)); Click(Mid(On(st, () => ui.Layout.Status))); Shot("ui-taille-panneau"); c.Check("etiree B : le panneau tient", On(st, () => ui.RowCenter(0, 0.5f).Y > 0)); st.Post(ui.CloseNow);
                settings.Stretch = "classique"; Thread.Sleep(700); Shot("ui-etire-classique"); settings.Width = 0; settings.Stretch = "titres"; Thread.Sleep(300);
                return; }
                var cell = Cell(); c.Check("les deux fenetres d'essai font une seule icone", me >= 0 && On(st, () => ui.Entries[me].Windows.Count) == 2);
                st.Post(() => ui.TestPointer = Mid(ui.Layout.Icons[^1])); Thread.Sleep(90); Shot("ui-survol"); Thread.Sleep(900); Shot("ui-nom");
                Move(Mid(cell)); Click(Mid(cell)); c.Check("clic : liste de 2 fenetres", On(st, () => ui.OpenPanel?.Rows.Count) == 2); Shot("ui-fenetres");
                foreach (var d in dummies.Skip(1)) { d.CloseMainWindow(); d.WaitForExit(3000); }
                Thread.Sleep(400); Click(Mid(Cell())); Thread.Sleep(300);
                nint win = On(st, () => ui.Entries[me].Windows[0].Handle); bool front = Native.GetForegroundWindow() == win, small = Native.IsIconic(win);
                c.Check("une fenetre : activee ou reduite", front || small); if (!small) Click(Mid(Cell())); c.Check("clic : reduite", Native.IsIconic(win));
                Click(Mid(Cell())); c.Check("clic : retrouvee", !Native.IsIconic(win));
                Click(Mid(Cell()), true); c.Check("clic droit : menu de 3 lignes", On(st, () => ui.OpenPanel?.Rows.Count) == 3); Shot("ui-menu");
                Click(RowPoint(1)); Thread.Sleep(200); Cell(); c.Check("epinglee", On(st, () => ui.Entries[me].Pinned)); Thread.Sleep(1100); c.Check("favorite enregistree", Settings.Load(file).Pinned!.Count == settings.Pinned!.Count);
                Click(Mid(Cell()), true); Click(RowPoint(1)); Click(Mid(Cell()), true); Click(RowPoint(2)); c.Check("menu Fermer : appli fermee normalement", dummies[0].WaitForExit(3000));
                Click(Mid(On(st, () => ui.Layout.Tray!.Value))); Move(On(st, () => ui.TileCenter(7))); c.Check("fleche : 8 applis en arriere-plan", On(st, () => ui.OpenPanel is { Id: "tray" } p && p.Rows.Sum(r => r.Tiles?.Count ?? 0) == 8 && p.Rows[0].Text == "Appli de fond 7")); Shot("ui-fleche"); st.Post(ui.CloseNow);
                var status = On(st, () => ui.Layout.Status); st.Post(() => ui.TestPointer = Mid(status)); Thread.Sleep(300);
                nint lp = (int)Mid(status).Y << 16 | (int)Mid(status).X; Native.PostMessageW(st.Win.Handle, 0x201, 0, lp); Native.PostMessageW(st.Win.Handle, 0x202, 0, lp); Thread.Sleep(90); Shot("ui-goutte"); Thread.Sleep(700);
                c.Check("centre de controle ouvert", On(st, () => ui.OpenPanel?.Id) == "control"); Shot("ui-controle");
                Move(new(5, 5), 1500); c.Check("panneau ouvert : la barre reste", On(st, () => st.Wanted)); Move(Mid(status)); Click(Mid(status)); c.Check("second clic : referme", On(st, () => ui.OpenPanel is null));
                Click(Mid(On(st, () => ui.Layout.Start)), true); Click(RowOf("Personnalisation")); c.Check("personnalisation ouverte", On(st, () => ui.OpenPanel?.Id) == "custom"); Shot("ui-reglages");
                Click(RowOf("Déformation du verre", 0.9f, 1)); Thread.Sleep(1100); c.Check($"reglage applique et enregistre ({settings.Strength:F2})", settings.Strength > 1.2f && Settings.Load(file).Strength == settings.Strength);
                st.Post(() => SetBack(true)); Thread.Sleep(500); Shot("ui-clair"); c.Check("fond clair : textes sombres", On(st, () => st.DarkText));
                c.Check("lecteur : titre et pochette", On(st, () => media.Now is { Playing: true, Cover: not null } t && t.Title.StartsWith("Premier") && ui.Layout.Right is not null));
                Move(Btn(2)); Click(Btn(2)); Thread.Sleep(900); c.Check("lecteur : pause", On(st, () => media.Now is { Playing: false }));
                Click(Btn(2)); Thread.Sleep(900); c.Check("lecteur : reprise", On(st, () => media.Now is { Playing: true })); Click(Btn(3)); Thread.Sleep(1200); c.Check("lecteur : suivant", On(st, () => media.Now?.Title.StartsWith("Deux") == true));
                Click(Btn(1)); Thread.Sleep(1200); c.Check("lecteur : precedent", On(st, () => media.Now?.Title.StartsWith("Premier") == true));
                PointF W() => On(st, () => Mid(new RectangleF(ui.Layout.Left!.Value.X, ui.Layout.Bar.Y, ui.Layout.Left.Value.W, ui.Layout.Bar.H)));
                Move(W()); Shot("ui-sans-bulle"); Click(W()); c.Check("meteo sans ville : on la demande", On(st, () => ui.OpenPanel?.Id) == "city"); foreach (char ch in "Lyon") Native.PostMessageW(st.Win.Handle, 0x102, ch, 0); Thread.Sleep(3000); Shot("ui-ville");
                c.Check("villes trouvees", widgets.Found.Count > 0); Native.PostMessageW(st.Win.Handle, 0x102, 13, 0); Thread.Sleep(3000); c.Check("meteo recue", widgets.Weather is not null && settings.City?.Name == "Lyon"); Click(W()); Thread.Sleep(300); Shot("ui-meteo");
                Click(W()); Click(W(), true); c.Check("choix du widget", On(st, () => ui.OpenPanel?.Id) == "widget"); Click(RowPoint(3)); Thread.Sleep(2200); Shot("ui-systeme"); c.Check("widget processeur et memoire", settings.Widget == "systeme" && widgets.Memory > 0);
                Click(W(), true); Click(RowPoint(4)); foreach (char ch in "Pain, lait") Native.PostMessageW(st.Win.Handle, 0x102, ch, 0); Native.PostMessageW(st.Win.Handle, 0x102, 13, 0); Thread.Sleep(500); c.Check("note enregistree", settings.Note == "Pain, lait");
                // Tirer le bord droit de 100 px vers l'exterieur, puis double-clic pour revenir.
                var bar = On(st, () => ui.Layout.Bar); var g = new PointF(bar.Right - 4, bar.Y + bar.H / 2); nint LP(PointF p) => (int)p.Y << 16 | (int)p.X & 0xFFFF; Move(g); Shot("ui-bord");
                Native.PostMessageW(st.Win.Handle, 0x201, 0, LP(g)); Thread.Sleep(80); Move(new(g.X + 100, g.Y), 300); Native.PostMessageW(st.Win.Handle, 0x202, 0, LP(g)); Thread.Sleep(200); float wide = On(st, () => ui.Layout.Bar.W); c.Check($"bord tire : {bar.W:F0} -> {wide:F0}", MathF.Abs(wide - bar.W - 200) < 3 && ui.Layout.Right!.Value.Right <= w); Shot("ui-large");
                Thread.Sleep(1200); c.Check("largeur enregistree", MathF.Abs(Settings.Load(file).Width - settings.Width) < 0.1f && settings.Width > 0);
                g = On(st, () => new PointF(ui.Layout.Bar.Right - 4, ui.Layout.Bar.Y + ui.Layout.Bar.H / 2)); Move(g); for (int i = 0; i < 2; i++) { Native.PostMessageW(st.Win.Handle, 0x201, 0, LP(g)); Native.PostMessageW(st.Win.Handle, 0x202, 0, LP(g)); Thread.Sleep(60); } Thread.Sleep(300); c.Check("double-clic : largeur automatique", settings.Width == 0);
                foreach (var (n, v) in new[] { ("blanc", 0xFFFFFFFF), ("noir", 0xFF000000) }) { st.Post(() => { Array.Fill(back, unchecked((int)v)); st.Dev.ImmediateContext.UpdateSubresource(back, tex, 0, (uint)w * 4); }); Thread.Sleep(900); Shot("ui-" + n); }
                Move(new(5, 5), 1300); st.Post(ui.Appear); st.Post(() => ui.TestPointer = Mid(ui.Layout.Status)); int early = 0; float farLeft = 0, farRight = 0;
                for (int i = 0; i < 40; i++) { var o = On(st, () => (st.Reveal, Sides: ui.Sides)); if (o.Reveal < 0.5 && (o.Sides.L > 0 || o.Sides.R > 0)) early++; farLeft = o.Sides.L; farRight = o.Sides.R; if (i == 0 || farLeft is > 0.1f and < 0.6f) Shot("ui-sortie"); Thread.Sleep(20); }
                c.Check($"les gouttes sortent apres la barre ({early}, {farLeft:F1}, {farRight:F1})", early == 0 && farLeft == 1 && farRight == 1);
                st.Post(st.Rebuild); Thread.Sleep(900); c.Check("changement d'ecran : barre revenue", On(st, () => st.Win.Visible && st.Reveal == 1));
                Click(Mid(On(st, () => ui.Layout.Start)), true); Click(Mid(On(st, () => ui.Layout.Start)), true); st.Post(ui.CloseNow); Move(new(5, 5), 1300); c.Check("souris partie : barre masquee", On(st, () => !st.Shown));
                st.Post(() => { apps.Pinned.AddRange(Enumerable.Range(0, 40).Select(i => new PinnedApp("faux" + i, "Appli " + i, "faux" + i))); apps.Invalidate(); ui.TestPointer = new(w / 2, h - 60); ui.Appear(); }); Thread.Sleep(900);
                var over = On(st, () => (ui.Layout.Overflow, Seen: ui.Layout.Icons.Count, All: ui.Entries.Count)); c.Check($"trop d'applis : {over.Seen} visibles + {over.Overflow} = {over.All}", over.Overflow > 0 && over.Seen + over.Overflow == over.All);
                Click(Mid(On(st, () => ui.Layout.More!.Value))); Move(RowPoint(1)); Shot("ui-trop"); c.Check("toutes accessibles", On(st, () => ui.OpenPanel?.Rows.Count) == over.Overflow);
                Click(RowPoint(1), true); c.Check("clic droit dans la liste : menu de l'appli", On(st, () => ui.OpenPanel?.Id.StartsWith("m") == true && ui.OpenPanel.Id != "more"));
            } catch (Exception e) { error = e; Console.WriteLine(e.Message); } finally { st.Post(st.Quit); Thread.Sleep(4000); Console.WriteLine("fermeture bloquee pendant : " + Stage.Mark); Environment.Exit(3); }
        }) { IsBackground = true }.Start();
        try { st.Run(); } finally { song.Kill(); foreach (var d in dummies) if (!d.HasExited) d.Kill(); }
        c.Check($"aucune erreur {error}", error is null);  st.Post(() => { }); try { return c.Done(player ? "LECTEUR" : "INTERFACE"); } finally { AppDomain.CurrentDomain.ProcessExit += (_, _) => dir.Delete(true); }
    }
    static void Save(int[] px, int[] back, int w, int h, string path) {
        using var bmp = new Bitmap(w, h, PixelFormat.Format32bppRgb); var o = new int[w * h];
        for (int i = 0; i < o.Length; i++) { int f = px[i], a = f >> 24 & 255, v = 0; for (int s = 0; s < 24; s += 8) v |= Math.Min(255, (f >> s & 255) + (back[i] >> s & 255) * (255 - a) / 255) << s; o[i] = v; }
        var bits = bmp.LockBits(new(0, 0, w, h), ImageLockMode.WriteOnly, bmp.PixelFormat); Marshal.Copy(o, 0, bits.Scan0, o.Length); bmp.UnlockBits(bits);
        // Recadre sur la partie utile.
        int x0 = w, x1 = 0, y0 = h; for (int i = 0; i < o.Length; i++) if ((px[i] >> 24 & 255) > 0) { x0 = Math.Min(x0, i % w); x1 = Math.Max(x1, i % w); y0 = Math.Min(y0, i / w); }
        if (x1 <= x0) return; var crop = Rectangle.Intersect(Rectangle.FromLTRB(x0 - 30, y0 - 30, x1 + 30, h), new(0, 0, w, h)); using var cut = bmp.Clone(crop, bmp.PixelFormat); cut.Save(path, ImageFormat.Png);
    }
    public static int System_() {
        var c = new Checker(); var s = SystemMonitor.Read(); Console.WriteLine($"son {s.HasAudio}, luminosite {s.HasBrightness}, reseau {s.Network is not null} (wifi {s.Wifi}, {s.Bars} barres), batterie {s.Battery} %");
        try {
            if (s.HasAudio) { float v = s.Volume > 0.5f ? s.Volume - 0.01f : s.Volume + 0.01f; Audio.Set(v, null); c.Check("volume modifie", Math.Abs(SystemMonitor.Read().Volume - v) < 0.006f); }
            if (s.HasBrightness) { int b = s.Brightness > 50 ? s.Brightness - 1 : s.Brightness + 1; Brightness.Set(b); Thread.Sleep(700); c.Check($"luminosite modifiee ({b} -> {SystemMonitor.Read().Brightness})", SystemMonitor.Read().Brightness == b); }
        } finally { if (s.HasAudio) Audio.Set(s.Volume, null); if (s.HasBrightness) { Brightness.Set(s.Brightness); Thread.Sleep(700); } }
        c.Check("batterie reconnue", s.HasBattery == (SystemInformation.PowerStatus.BatteryLifePercent <= 1));
        if (!Autostart.Exists) { Autostart.Set(true); bool made = Autostart.Exists; Autostart.Set(false); c.Check("demarrage automatique : cree puis retire", made && !Autostart.Exists); }
        var e = SystemMonitor.Read(); c.Check("valeurs d'origine rendues", Math.Abs(e.Volume - s.Volume) < 0.006f && e.Muted == s.Muted && e.Brightness == s.Brightness); return c.Done("SYSTEME");
    }
}
