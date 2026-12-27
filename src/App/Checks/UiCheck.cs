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
            p.Thumbnail = Windows.Storage.Streams.RandomAccessStreamReference.CreateFromFile(Windows.Storage.StorageFile.GetFileFromPathAsync(png).AsTask().Result); i.ApplyDisplayProperties(p); list.Items.Add(i);
        }
        using var player = new Windows.Media.Playback.MediaPlayer { Source = list, Volume = 0 }; player.Play(); using var end = new System.Windows.Forms.Timer { Interval = 60000, Enabled = true }; end.Tick += (_, _) => Application.Exit(); Application.Run(); return 0;
    }
    static int Backdrop(int x, int y, bool light) {
        double a = Math.Sin(x * 0.006) * Math.Cos(y * 0.011) * 0.5 + 0.5, b = Math.Sin((x + y) * 0.02) * 0.5 + 0.5; int bump = light ? 150 : 0;
        if ((x + y * 2) % 120 < 5) return unchecked((int)0xFFFFFFFF);
        int r = Math.Min(255, bump + (int)(30 + 150 * a)), g = Math.Min(255, bump + (int)(30 + 70 * b)), bl = Math.Min(255, bump + (int)(100 + 100 * (1 - a)));
        return 255 << 24 | r << 16 | g << 8 | bl;
    }
    static T On<T>(Stage st, Func<T> f) { T r = default!; Exception? x = null; using var done = new ManualResetEventSlim(); st.Post(() => { try { r = f(); } catch (Exception e) { x = e; } done.Set(); }); if (!done.Wait(5000)) throw new TimeoutException("boucle bloquee pendant : " + Stage.Mark); if (x is not null) throw x; return r; }
    public static int Run() {
        Directory.CreateDirectory("out"); var c = new Checker(); var dir = Directory.CreateTempSubdirectory("lw"); var file = Path.Combine(dir.FullName, "reglages.json");
        using var song = Process.Start(Environment.ProcessPath!, ["--dummy-media"]); var dummies = new[] { "Essai un", "Essai deux" }.Select(t => Process.Start(Environment.ProcessPath!, ["--dummy", t])).ToList(); Thread.Sleep(1200);
        var settings = new Settings { Pinned = Apps.ImportPins() };
        using var st = new Stage(); using var native = new NativeTaskbar(); using var sys = new SystemMonitor(); using var media = new MediaWatcher("LiquidWindows"); using var widgets = new WidgetData(); using var updates = new Updater(() => false); using var apps = new Apps(settings.Pinned);
        int w = st.Win.Bounds.Width, h = st.Win.Bounds.Height; int[] back = [];
        using var tex = st.Dev.CreateTexture2D(Gpu.Desc(w, h, BindFlags.ShaderResource)); st.TestSource = tex;
        void SetBack(bool light) { back = new int[w * h]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) back[y * w + x] = Backdrop(x, y, light); st.Dev.ImmediateContext.UpdateSubresource(back, tex, 0, (uint)w * 4); }
        SetBack(false);
        using var ui = new BarUi(st, apps, settings, file, native, sys, media, widgets, updates, false); ui.TestPointer = new(-1, -1); string? shot = null; var saved = new ManualResetEventSlim();
        st.AfterFrame = () => { if (shot is null) return; Save(Gpu.Read(st.Dev, st.Win.Buffer), back, w, h, $"out/{shot}.png"); shot = null; saved.Set(); };
        void Shot(string n) { saved.Reset(); st.Post(() => shot = n); saved.Wait(3000); }
        PointF Mid(RectangleF r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);
        void Move(PointF p, int ms = 500) { st.Post(() => ui.TestPointer = p); Thread.Sleep(ms); }
        void Click(PointF p, bool right = false) { nint l = (int)p.Y << 16 | (int)p.X & 0xFFFF; Native.PostMessageW(st.Win.Handle, right ? 0x205u : 0x201u, 0, l); if (!right) Native.PostMessageW(st.Win.Handle, 0x202, 0, l); Thread.Sleep(550); }
        int me = -1; RectangleF Cell() => On(st, () => { me = ui.Entries.ToList().FindIndex(e => e.Windows.Any(x => x.Title.StartsWith("Essai"))); return me < 0 ? default : ui.Layout.Icons[me]; });
        PointF RowPoint(int i, float fx = 0.5f) => On(st, () => ui.RowCenter(i, fx));
        Exception? error = null;
        new Thread(() => {
            try {
                st.Post(ui.Appear); var start = On(st, () => ui.Layout.Start); Move(Mid(start), 900);
                c.Check("barre affichee", On(st, () => st.Reveal == 1)); c.Check("icones chargees", On(st, () => ui.IconsReady)); Shot("ui-barre");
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
                var status = On(st, () => ui.Layout.Status); st.Post(() => ui.TestPointer = Mid(status)); Thread.Sleep(300);
                nint lp = (int)Mid(status).Y << 16 | (int)Mid(status).X; Native.PostMessageW(st.Win.Handle, 0x201, 0, lp); Native.PostMessageW(st.Win.Handle, 0x202, 0, lp); Thread.Sleep(90); Shot("ui-goutte"); Thread.Sleep(700);
                c.Check("centre de controle ouvert", On(st, () => ui.OpenPanel?.Id) == "control"); Shot("ui-controle");
                Move(new(5, 5), 1500); c.Check("panneau ouvert : la barre reste", On(st, () => st.Wanted)); Move(Mid(status)); Click(Mid(status)); c.Check("second clic : referme", On(st, () => ui.OpenPanel is null));
                Click(Mid(On(st, () => ui.Layout.Start)), true); Click(RowPoint(1)); c.Check("reglages ouverts", On(st, () => ui.OpenPanel?.Id) == "settings"); Shot("ui-reglages");
                Click(RowPoint(4, 0.9f)); Thread.Sleep(1100); c.Check($"reglage applique et enregistre ({settings.Strength:F2})", settings.Strength > 1.2f && Settings.Load(file).Strength == settings.Strength);
                st.Post(() => SetBack(true)); Thread.Sleep(500); Shot("ui-clair"); c.Check("fond clair : textes sombres", On(st, () => st.DarkText));
                c.Check("lecteur : titre et pochette", On(st, () => media.Now is { Playing: true, Cover: not null } t && t.Title.StartsWith("Premier") && ui.Layout.Right is not null));
                PointF Btn(int i) => On(st, () => Mid(ui.Layout.Media![i])); Move(Btn(2)); Click(Btn(2)); Thread.Sleep(900); c.Check("lecteur : pause", On(st, () => media.Now is { Playing: false }));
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
        c.Check($"aucune erreur {error}", error is null);  st.Post(() => { }); try { return c.Done("INTERFACE"); } finally { AppDomain.CurrentDomain.ProcessExit += (_, _) => dir.Delete(true); }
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
