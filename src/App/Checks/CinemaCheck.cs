using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using LiquidWindows.Cine;
using LiquidWindows.Core;
using LiquidWindows.Glass;
using LiquidWindows.SystemState;

namespace LiquidWindows.Checks;

/// Lecteur en plein ecran, dans une fenetre jamais montree : photos dans out/cinema-*.png.
static class CinemaCheck {
    static byte[] Art(int n, bool light) {
        using var b = new Bitmap(n, n, PixelFormat.Format32bppArgb); using (var g = Graphics.FromImage(b)) {
            g.SmoothingMode = SmoothingMode.AntiAlias; using var bg = new LinearGradientBrush(new Rectangle(0, 0, n, n), light ? Color.White : Color.FromArgb(28, 18, 74), light ? Color.FromArgb(255, 236, 214) : Color.FromArgb(226, 62, 108), 60f); g.FillRectangle(bg, 0, 0, n, n);
            using var sun = new SolidBrush(light ? Color.FromArgb(255, 120, 60) : Color.FromArgb(255, 176, 74)); g.FillEllipse(sun, n * 0.28f, n * 0.2f, n * 0.44f, n * 0.44f); using var hill = new SolidBrush(light ? Color.FromArgb(40, 110, 160) : Color.FromArgb(24, 12, 50)); g.FillPolygon(hill, new PointF[] { new(0, n), new(0, n * 0.72f), new(n * 0.3f, n * 0.52f), new(n * 0.55f, n * 0.74f), new(n * 0.78f, n * 0.56f), new(n, n * 0.7f), new(n, n) });
        }
        var d = b.LockBits(new(0, 0, n, n), ImageLockMode.ReadOnly, b.PixelFormat); var o = new byte[n * n * 4]; Marshal.Copy(d.Scan0, o, 0, o.Length); b.UnlockBits(d); return o;
    }
    const string Words = "[00:04.00]La ville s'allume doucement\n[00:08.00]Et les fenêtres deviennent bleues\n[00:12.00]On marche encore un moment sous la pluie sans regarder l'heure\n[00:18.00]Rien ne presse ce soir\n[00:22.00]\n[00:26.00]Le verre garde la lumière\n[00:30.00]Et la musique fait le reste\n[00:36.00]Demain attendra bien\n[00:40.00]On reste là";
    static void Photo(int[] px, int w, int h, string name) { for (int i = 0; i < px.Length; i++) px[i] |= unchecked((int)0xFF000000); using var b = new Bitmap(w, h, PixelFormat.Format32bppRgb); var d = b.LockBits(new(0, 0, w, h), ImageLockMode.WriteOnly, b.PixelFormat); Marshal.Copy(px, 0, d.Scan0, px.Length); b.UnlockBits(d); b.Save($"out/cinema-{name}.png", ImageFormat.Png); }
    static double Light(int[] px, int w, RectangleF r) { double s = 0; int n = 0; for (int y = (int)r.Y; y < r.Bottom; y += 3) for (int x = (int)r.X; x < r.Right; x += 3) { int p = px[y * w + x]; s += (p >> 16 & 255) * 0.299 + (p >> 8 & 255) * 0.587 + (p & 255) * 0.114; n++; } return s / Math.Max(1, n); }
    /// Douze sauts dans un faux morceau : la position annoncee ne doit jamais revenir en arriere.
    public static int Seek() {
        var c = new Checker(); using var song = Process.Start(Environment.ProcessPath!, ["--dummy-media"]); using var m = new MediaWatcher("LiquidWindows") { Active = true }; var w0 = Stopwatch.StartNew(); while (m.Now is not { CanSeek: true, Duration: > 80 } && w0.ElapsedMilliseconds < 9000) Thread.Sleep(50); c.Check("faux lecteur pret", m.Now is { CanSeek: true });
        double worst = 0; int late = 0; for (int i = 0; i < 12 && m.Now is not null; i++) { double to = i % 2 == 0 ? 50 : 8; m.Seek(to); var sw = Stopwatch.StartNew(); bool bad = false; while (sw.ElapsedMilliseconds < 2400) { Thread.Sleep(37); double off = Math.Abs((m.Now?.Now ?? -99) - to - sw.Elapsed.TotalSeconds); worst = Math.Max(worst, off); bad |= off > 1.5; } if (bad) late++; Thread.Sleep(i * 53 % 400); }
        c.Check($"12 sauts, {late} retours en arriere, ecart maximal {worst:F1} s", late == 0); m.Next(); Thread.Sleep(1800); c.Check($"morceau suivant : repart du debut ({m.Now?.Now:F1} s)", m.Now is { Now: < 5 }); try { song.Kill(); } catch (InvalidOperationException) { } return c.Done("SAUTS");
    }
    public static int Run() {
        L.Set("fr"); Directory.CreateDirectory("out"); var c = new Checker(); var set = new Settings { Lyrics = true }; var k = set.Cinema; using var media = new MediaWatcher("aucun"); using var bass = new BassListener(); var ly = new Lyrics(); var scr0 = Screen.PrimaryScreen!.Bounds; int w = scr0.Width, h = scr0.Height;
        Track Song(string t, int id, bool light = false) => new(t, "Les Lampadaires", false, true, true, Art(Track.CoverPx, light), id, 14.3, 214, true, 0, "", false, 0, true, true, "Nuits claires", Art(640, light), 640);
        var song = Song("Quand la nuit descend", 1); ly.Put(song, Words); Track? now = song; int saves = 0, closed = 0; float vol = 0;
        var s = new CinemaScreen(set, new() { Track = () => now, Media = media, Lyrics = ly, Sound = bass, Changed = () => saves++, Volume = d => vol += d, Closed = () => closed++, TestBass = 0.4f }, scr0, true) { Instant = true };
        T On<T>(Func<T> f) { T r = default!; Exception? x = null; using var done = new ManualResetEventSlim(); s.Post(() => { try { r = f(); } catch (Exception e) { x = e; } done.Set(); }); if (!done.Wait(6000)) throw new TimeoutException("boucle bloquee"); if (x is not null) throw x; return r; }
        void Do(Action a) => On(() => { a(); return 0; }); int[] Shot(string? n) { int[]? px = null; using var got = new ManualResetEventSlim(); Do(() => s.AfterFrame = (d, t) => { px = Gpu.Read(d, t); s.AfterFrame = null; got.Set(); }); got.Wait(6000); if (n is not null) Photo((int[])px!.Clone(), w, h, n); return px!; }
        static PointF Mid(RectangleF r) => new(r.X + r.Width / 2, r.Y + r.Height / 2); nint Pos(PointF p) => (int)p.Y << 16 | (int)p.X & 0xFFFF; void Msg(uint m, nint a, nint b) => Native.PostMessageW(s.Handle, m, a, b); void Settle() { long f = s.Frames; while (s.Frames < f + 4 && s.Alive) Thread.Sleep(5); }
        void Move(PointF p) { Msg(0x200, 0, Pos(p)); Settle(); } void Click(PointF p) { Move(p); Msg(0x201, 0, Pos(p)); Msg(0x202, 0, Pos(p)); Settle(); } void Key(int v) { Msg(0x100, v, 0); Settle(); } void Wheel(int n) { Msg(0x20A, n * 120 << 16, 0); Settle(); }
        PointF Row(string t, float fx = 0.5f, int plus = 0) => On(() => s.RowPoint(t, fx, plus)); void Page(string id) { Do(() => s.Show(id)); Settle(); }
        try {
            var t0 = Stopwatch.StartNew(); while (s.Frames < 5 && s.Alive && t0.ElapsedMilliseconds < 8000) Thread.Sleep(20); c.Check("ecran ouvert", s.Alive && s.Frames >= 5); if (!s.Alive) return c.Done("PLEIN ECRAN"); Settle(); c.Check("paroles trouvees", On(() => s.LyricsShown) > 0.9f);
            foreach (var id in Cinema.Layouts) { Do(() => k.Apply(id)); Settle(); Shot("dispo-" + id); foreach (var b in k.All.Where(b => b.On)) { var r = On(() => s.Box(b)); if (r.X < -2 || r.Y < -2 || r.Right > w + 2 || r.Bottom > h + 2) c.Check($"{id} : element hors ecran {r}", false); } } Do(() => k.Apply("cote")); Settle();
            // Menu : chaque page, dans les deux langues
            foreach (var lang in new[] { "fr", "en" }) { L.Set(lang); foreach (var p in CinemaScreen.Pages) { Page(p); var cut = On(() => s.TooLong().ToList()); c.Check($"{lang}, page {p} : aucun texte coupe {string.Join(" | ", cut)}", cut.Count == 0); if (lang == "fr" || p == "menu") Shot($"menu-{lang}-{p}"); } } L.Set("fr");
            Page("place"); Click(Row("Inverser gauche et droite")); c.Check("inverser", k.Lyrics.X < 0.5f && saves > 0); Click(Row("Paroles à côté")); c.Check("disposition choisie", k.Lyrics.X > 0.5f && k.Layout == "cote");
            Page("pochette"); Click(Row("Ronde")); c.Check("pochette ronde", k.Shape == "ronde"); Click(Row("Tourne avec la musique")); c.Check("rotation", k.Spin); var a = Row("Taille", 0.2f, 1); Click(a); c.Check($"curseur de taille ({k.Cover.Size:F2})", k.Cover.Size is > 0.5f and < 0.75f); Do(() => s.Show("fond")); Settle(); Shot("ronde"); Click(Row("Dégradé de couleurs")); c.Check("fond degrade", k.Back == "degrade"); Shot("degrade"); Click(Row("Couleur unie")); Shot("couleur"); Click(Row("Noir")); Shot("noir"); Click(Row("Pochette floue"));
            Page("pochette"); c.Check("anneau et particules au depart", k.Ring && k.Dust); Key(27); Click(new(5, h - 5)); k.Dust = k.Ring = true; Do(() => s.Loud(0.85f)); foreach (var shape in Cinema.Shapes) { Do(() => k.Shape = shape); Thread.Sleep(500); Shot("anneau-" + shape); } Do(() => { k.Shape = "ronde"; k.Back = "noir"; k.RingPower = 1.5f; k.DustAmount = 2; }); Thread.Sleep(500); Shot("anneau-noir"); Do(() => s.Loud(0.4f)); Do(() => { k.Back = "pochette"; k.RingPower = 1; k.DustAmount = 1; }); Page("pochette"); Click(Row("Égaliseur autour")); c.Check("anneau retire", !k.Ring); Click(Row("Égaliseur autour")); Page("fond"); Click(Row("Particules")); c.Check("particules retirees", !k.Dust); Click(Row("Particules"));
            Page("effets"); Click(Row("Écran de veille musical")); c.Check("ecran de veille allume", k.Saver); Click(Row("S'ouvre sans toucher au PC", 1, 1)); c.Check($"delai ({k.SaverMinutes} min)", k.SaverMinutes == 30); Click(Row("Écran de veille musical")); c.Check("et eteint", !k.Saver);
            Page("elements"); foreach (var (n, b) in new[] { ("Égaliseur", k.Bars), ("Horloge", k.Clock) }) { Click(Row(n)); c.Check("afficher " + n, b.On); } Click(Row("Cadres en verre")); Click(Row("Album")); c.Check("album cache", !k.Album); Key(27); c.Check("Echap ferme le menu, pas l'ecran", !On(() => s.Menu.On) && s.Alive); Shot("cadres"); Do(() => k.Album = true);
            foreach (var f in Cinema.Fonts) { Do(() => { k.Font = f; k.TextColor = "pochette"; }); Settle(); Shot("police-" + f); } Do(() => { k.Font = "moderne"; k.TextColor = "blanc"; k.Frames = false; });
            // Deplacer
            Page("menu"); Click(Row("Déplacer les éléments")); c.Check("mode deplacement", On(() => s.Editing)); var from = Mid(On(() => s.Box(k.Clock))); Move(from); Msg(0x201, 0, Pos(from)); Settle(); Msg(0x200, 0, Pos(new(from.X + w * 0.3f, from.Y + h * 0.1f))); Settle(); Shot("deplacer"); Msg(0x202, 0, Pos(new(from.X + w * 0.3f, from.Y + h * 0.1f))); Settle(); c.Check($"horloge deplacee ({k.Clock.X:F2} {k.Clock.Y:F2})", MathF.Abs(k.Clock.X - 0.38f) < 0.02f && k.Layout == "perso");
            float size = k.Clock.Size; Wheel(2); c.Check("molette : taille", k.Clock.Size > size); Click(Mid(On(() => s.DoneBox))); c.Check("termine", !On(() => s.Editing)); Page("menu"); Click(Row("Tout remettre d'origine")); c.Check("demande confirmation", k.Layout == "perso"); Settle(); bool asks = On(() => s.Rows.Any(r => r.Text == "Sûr ? Clique encore")); Click(Row("Sûr ? Clique encore")); c.Check("tout remis", k.Layout == "cote" && k.Shape == "arrondie" && !k.Clock.On && asks); Key(27);
            // Lisibilite sur une pochette presque blanche
            now = Song("Matin blanc", 2, true); ly.Put(now, Words); Settle(); Thread.Sleep(100); var px = Shot("claire"); double bg = Light(px, w, new(w * 0.45f, h * 0.02f, w * 0.3f, h * 0.05f)); c.Check($"fond assez sombre pour le texte blanc ({bg:F0}/255)", bg < 135);
            now = Song("Morceau sans paroles", 3); Do(() => k.CenterAlone = true); ly.Put(now, ""); Thread.Sleep(150); Settle(); var mid = On(() => Mid(s.Box(k.Cover))); c.Check("sans paroles : pochette au milieu", MathF.Abs(mid.X - w / 2f) < 3); Shot("sans-paroles"); now = null; Thread.Sleep(2300); Shot("vide"); now = song; Settle();
            Move(new(5, 5)); Thread.Sleep(3300); Settle(); Shot("repos"); Wheel(1); c.Check("molette : volume", vol > 0.03f); Key(40); c.Check("fleche bas : volume", MathF.Abs(vol) < 0.01f);
            // Vitesse, sans limite d'ecran
            Do(() => { k.Frames = k.Bars.On = k.Clock.On = true; }); foreach (var frames in new[] { false, true }) { Do(() => k.Frames = frames); Settle(); s.Bench = true; long f0 = s.Frames; var sw = Stopwatch.StartNew(); Thread.Sleep(2500); double ms = sw.Elapsed.TotalMilliseconds / Math.Max(1, s.Frames - f0); s.Bench = false; c.Check($"temps par image, cadres {frames} : {ms:F1} ms (16,6 au plus)", ms < 16.6); }
            Key(27); for (int i = 0; i < 100 && s.Alive; i++) Thread.Sleep(20); c.Check("Echap ferme l'ecran", !s.Alive && closed == 1);
        } catch (Exception e) { c.Check(e.ToString(), false); s.Close(); }
        return c.Done("PLEIN ECRAN");
    }
}
