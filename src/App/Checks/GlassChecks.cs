using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using LiquidWindows.Core;
using LiquidWindows.Glass;
using Vortice.Direct3D11;

namespace LiquidWindows.Checks;

static class GlassChecks {
    const int W = 900, H = 96;
    public static int SelfTest() {
        using var dev = Gpu.Create(); using var glass = new GlassRenderer(dev); var c = new Checker();
        glass.Look = glass.Look with { Blur = 0, Tint = 0, Contrast = 0, Shadow = 0 };
        // Mire de coordonnees : bleu = x, vert = y, au pixel pres.
        Func<int, int, int> coords = (x, y) => (byte)x | y << 8 | 255 << 24;
        (int b, int g, int a) At(int[] px, int w, int x, int y) { int v = px[y * w + x]; return (v & 255, v >> 8 & 255, v >> 24 & 255); }
        var px = Render(dev, glass, W, coords, 0, new GlassShape(0, 0, W, H, 48));
        var m = At(px, W, 450, 48); c.Check($"centre immobile ({m.b - 194},{m.g - 48})", Math.Abs(m.b - 194) <= 2 && Math.Abs(m.g - 48) <= 2);
        var l = At(px, W, 6, 48); c.Check($"bord gauche decale ({l.b - 6} px)", Math.Abs(l.b - 6) >= 8);
        foreach (var (x, y) in new[] { (0, 0), (W - 1, 0), (0, H - 1), (W - 1, H - 1) }) c.Check($"coin {x},{y} transparent", At(px, W, x, y).a == 0);
        var near = Render(dev, glass, 400, coords, 24, new(0, 0, 195, H, 20), new(205, 0, 195, H, 20));
        c.Check($"formes a 10 px reunies (opacite {At(near, 400, 200, 48).a})", At(near, 400, 200, 48).a == 255);
        var far = Render(dev, glass, 400, coords, 24, new(0, 0, 160, H, 20), new(240, 0, 160, H, 20));
        c.Check($"formes a 80 px separees (opacite {At(far, 400, 200, 48).a})", At(far, 400, 200, 48).a == 0);
        return c.Done("SELF-TEST");
    }
    /// Compare le verre a un rendu de reference (64 echantillons par pixel) sur du texte.
    public static int Quality() {
        const int w = 900, h = 96; var c = new Checker(); Directory.CreateDirectory("out");
        using var dev = Gpu.Create(); using var fast = new GlassRenderer(dev); using var best = new GlassRenderer(dev, true);
        using var page = new Bitmap(w, h, PixelFormat.Format32bppRgb);
        using (var g = Graphics.FromImage(page)) { g.Clear(Color.White); using var f = new Font("Segoe UI", 9); for (int y = -4; y < h; y += 15) g.DrawString(string.Concat(Enumerable.Repeat("Le verre doit rester net et lisse sur du texte. ", 5)), f, y % 2 == 0 ? Brushes.Black : Brushes.DarkBlue, -y, y); }
        var data = new int[w * h]; var bits = page.LockBits(new(0, 0, w, h), ImageLockMode.ReadOnly, page.PixelFormat); Marshal.Copy(bits.Scan0, data, 0, data.Length); page.UnlockBits(bits);
        using var src = dev.CreateTexture2D(Gpu.Desc(w, h, BindFlags.ShaderResource)); dev.ImmediateContext.UpdateSubresource(data, src, 0, w * 4);
        using var dst = dev.CreateTexture2D(Gpu.Desc(w, h, BindFlags.RenderTarget)); using var rtv = dev.CreateRenderTargetView(dst);
        GlassShape[] bar = [new(0, 0, w, h, 48)];
        int[] Draw(GlassRenderer r, string name) {
            r.Render(src, rtv, new(w, h), bar, 0); var px = Gpu.Read(dev, dst);
            using var o = new Bitmap(w, h, PixelFormat.Format32bppPArgb); var b = o.LockBits(new(0, 0, w, h), ImageLockMode.WriteOnly, o.PixelFormat); Marshal.Copy(px, 0, b.Scan0, px.Length); o.UnlockBits(b);
            using var zoom = new Bitmap(1120, 384); using (var g = Graphics.FromImage(zoom)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor; g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                g.DrawImage(o, new Rectangle(0, 0, 560, 384), new Rectangle(367, 0, 140, 96), GraphicsUnit.Pixel); g.DrawImage(o, new Rectangle(560, 0, 560, 384), new Rectangle(0, 0, 140, 96), GraphicsUnit.Pixel); }
            zoom.Save($"out/net-{name}.png"); return px;
        }
        var a = Draw(fast, "barre"); var r = Draw(best, "reference");
        // Les bords de la barre : c'est la que l'oeil voit les pixels.
        static float Sdf(float x, float y, GlassShape s) { float qx = MathF.Abs(x - s.X - s.W / 2) - s.W / 2 + s.Radius, qy = MathF.Abs(y - s.Y - s.H / 2) - s.H / 2 + s.Radius; return MathF.Min(MathF.Max(qx, qy), 0) + MathF.Sqrt(MathF.Max(qx, 0) * MathF.Max(qx, 0) + MathF.Max(qy, 0) * MathF.Max(qy, 0)) - s.Radius; }
        double Gap(GlassShape s, float from, float to) { double e = 0; int n = 0; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float d = Sdf(x + 0.5f, y + 0.5f, s); if (d < from || d > to) continue; for (int k = 0; k < 24; k += 8) { double v = (a[y * w + x] >> k & 255) - (r[y * w + x] >> k & 255); e += v * v; n++; } } return Math.Sqrt(e / n); }
        double edge = Gap(bar[0], -30, -1);
        c.Check($"bords de la barre (ecart {edge:F1}, 4 au plus)", edge <= 4);
        return c.Done("NETTETE");
    }
    /// Contraste entre les textes et le verre, au pire pixel, sur des fonds difficiles (4,5 : seuil d'accessibilite).
    public static int Contrast() {
        using var dev = Gpu.Create(); using var glass = new GlassRenderer(dev); var c = new Checker();
        static double L(int v) { double F(int s) { double x = (v >> s & 255) / 255.0; return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); } return 0.2126 * F(16) + 0.7152 * F(8) + 0.0722 * F(0); }
        double Worst(Func<int, int, int> f, float theme) { glass.Theme = theme; var px = Render(dev, glass, W, f, 0, new GlassShape(0, 0, W, H, 48)); double ink = theme > 0 ? 0.0023 : 1, w = 99;
            for (int y = 8; y < H - 8; y++) for (int x = 60; x < W - 60; x++) { double g = L(px[y * W + x]); w = Math.Min(w, (Math.Max(ink, g) + 0.05) / (Math.Min(ink, g) + 0.05)); } return w; }
        foreach (var (name, f) in new (string, Func<int, int, int>)[] { ("blanc", (_, _) => -1), ("noir", (_, _) => 255 << 24), ("gris", (_, _) => unchecked((int)0xFF808080)), ("jaune", (_, _) => unchecked((int)0xFFFFFF00)), ("bleu", (_, _) => unchecked((int)0xFF0000FF)), ("moitie-moitie", (x, _) => x < 450 ? -1 : 255 << 24), ("texte", (x, y) => (x / 3 + y / 5) % 3 == 0 ? 255 << 24 : -1) })
            for (int t = 0; t < 2; t++) { double w = Worst(f, t); c.Check($"fond {name}, textes {(t == 0 ? "blancs" : "noirs")} : {w:F1}", w >= 4.5); }
        glass.Look = glass.Look with { Contrast = 0 }; Console.WriteLine($"avant, pire cas : {Worst((x, _) => x < 450 ? -1 : 255 << 24, 0):F1} et {Worst((x, _) => x < 450 ? -1 : 255 << 24, 1):F1}"); return c.Done("CONTRASTE");
    }
    static int[] Render(ID3D11Device dev, GlassRenderer glass, int w, Func<int, int, int> f, float merge, params GlassShape[] shapes) {
        var data = new int[w * H];
        for (int y = 0; y < H; y++) for (int x = 0; x < w; x++) data[y * w + x] = f(x, y);
        using var src = dev.CreateTexture2D(Gpu.Desc(w, H, BindFlags.ShaderResource));
        dev.ImmediateContext.UpdateSubresource(data, src, 0, (uint)w * 4);
        using var dst = dev.CreateTexture2D(Gpu.Desc(w, H, BindFlags.RenderTarget)); using var rtv = dev.CreateRenderTargetView(dst);
        glass.Render(src, rtv, new(w, H), shapes, merge); return Gpu.Read(dev, dst);
    }
    /// Place une mire derriere la barre et compare la bande capturee, en memoire seulement.
    /// La barre doit se voir dans une capture sans se filmer elle-meme, y compris apres un changement de fond.
    public static int Record() {
        using var st = new Stage(); var c = new Checker(); var bar = st.BarShape(900); var b = st.Win.Bounds; var a = Rectangle.Intersect(new(b.X + (int)bar.X - 32, b.Y + (int)bar.Y - 32, 964, (int)bar.H + 64), st.Screen);
        Bitmap Paper(int seed) { var r = new Random(seed); var m = new Bitmap(a.Width, a.Height, PixelFormat.Format32bppRgb); using var g = Graphics.FromImage(m); for (int y = 0; y < a.Height; y += 16) for (int x = 0; x < a.Width; x += 16) { using var br = new SolidBrush(Color.FromArgb(r.Next(256), r.Next(256), r.Next(256))); g.FillRectangle(br, x, y, 16, 16); } return m; }
        using var one = Paper(1); using var two = Paper(2); var ready = new ManualResetEventSlim(); Form? form = null, other = null;
        var ui = new Thread(() => { other = new Pattern(two, a); form = new Pattern(one, a); form.Shown += (_, _) => ready.Set(); Application.Run(form); }); ui.SetApartmentState(ApartmentState.STA); ui.Start(); ready.Wait();
        static int[] Px(Bitmap m) { var o = new int[m.Width * m.Height]; var d = m.LockBits(new(0, 0, m.Width, m.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb); Marshal.Copy(d.Scan0, o, 0, o.Length); m.UnlockBits(d); return o; }
        static double Off(int[] x, int[] y) { int n = 0; for (int i = 0; i < x.Length; i++) for (int s = 0; s < 24; s += 8) if (Math.Abs((x[i] >> s & 255) - (y[i] >> s & 255)) > 6) { n++; break; } return 100.0 * n / x.Length; }
        int[] Seen() { using var m = new Bitmap(a.Width, a.Height, PixelFormat.Format32bppRgb); using (var g = Graphics.FromImage(m)) g.CopyFromScreen(a.Location, Point.Empty, a.Size); return Px(m); }
        int[] Behind() { int[]? r = null; using var done = new ManualResetEventSlim(); st.Post(() => { if (st.Cap.TryGetLatest(out var tex)) { var all = Gpu.Read(st.Dev, tex!); r = new int[a.Width * a.Height]; for (int y = 0; y < a.Height; y++) Array.Copy(all, (y + a.Y - b.Y) * b.Width + a.X - b.X, r, y * a.Width, a.Width); } done.Set(); }); done.Wait(3000); return r ?? new int[a.Width * a.Height]; }
        new Thread(() => { try {
            int[] p1 = Px(one), p2 = Px(two); st.Post(st.Show); Thread.Sleep(1200); c.Check($"option eteinte : absente des captures ({Off(Seen(), p1):F1} %)", Off(Seen(), p1) < 1);
            st.Post(() => st.Record = true); Thread.Sleep(900); c.Check($"option activee : visible ({Off(Seen(), p1):F1} %)", Off(Seen(), p1) > 25); c.Check($"elle ne se filme pas ({Off(Behind(), p1):F1} %)", Off(Behind(), p1) < 1);
            st.Post(st.Hide); Thread.Sleep(900); st.Post(st.Show); Thread.Sleep(900); c.Check("cachee puis remontee : visible, fond propre", Off(Seen(), p1) > 25 && Off(Behind(), p1) < 1);
            form!.Invoke(() => { other!.Show(); other.BringToFront(); }); Thread.Sleep(100); st.Post(st.Win.Raise); Thread.Sleep(100); st.Post(() => st.Refresh()); bool blank = false; for (int i = 0; i < 25; i++) { Thread.Sleep(20); blank |= st.Fallback; }
            Thread.Sleep(300); c.Check($"fond change : nouvelle image propre ({Off(Behind(), p2):F1} %)", Off(Behind(), p2) < 1); c.Check("sans passer par le fond uni", !blank); c.Check($"toujours visible ({Off(Seen(), p2):F1} %)", Off(Seen(), p2) > 25);
            st.Post(() => st.Record = false); Thread.Sleep(900); c.Check("option eteinte : en direct et absente", Off(Seen(), p2) < 1 && Off(Behind(), p2) < 1 && !st.Cap.Held);
        } catch (Exception e) { c.Check(e.Message, false); } finally { st.Post(st.Quit); } }) { IsBackground = true }.Start();
        st.Run(); form!.Invoke(form.Close); ui.Join(); return c.Done("ENREGISTREMENT");
    }
    public static int Align() {
        using var st = new Stage(); var bar = st.BarShape(900); var b = st.Win.Bounds;
        var a = Rectangle.Intersect(new(b.X + (int)bar.X - 32, b.Y + (int)bar.Y - 32, 964, (int)bar.H + 64), st.Screen);
        int ox = a.X - b.X, oy = a.Y - b.Y; int code = 1;
        var rnd = new Random(1); var want = new int[a.Width * a.Height];
        for (int y = 0; y < a.Height; y++) for (int x = 0; x < a.Width; x++)
            want[y * a.Width + x] = x % 4 != 0 ? want[y * a.Width + x - 1] : y % 4 != 0 ? want[(y - 1) * a.Width + x] : unchecked((int)0xFF000000) | rnd.Next(0x1000000);
        using var bmp = new Bitmap(a.Width, a.Height, PixelFormat.Format32bppRgb);
        var bits = bmp.LockBits(new(0, 0, a.Width, a.Height), ImageLockMode.WriteOnly, bmp.PixelFormat);
        Marshal.Copy(want, 0, bits.Scan0, want.Length); bmp.UnlockBits(bits);
        var ready = new ManualResetEventSlim(); Form? form = null;
        var ui = new Thread(() => { form = new Pattern(bmp, a); form.Shown += (_, _) => ready.Set(); Application.Run(form); });
        ui.SetApartmentState(ApartmentState.STA); ui.Start(); ready.Wait();
        new Thread(() => {
            st.Post(st.Show); Thread.Sleep(1500);
            st.Post(() => {
                if (!st.Cap.TryGetLatest(out var tex)) { Console.WriteLine("ALIGN ECHEC : aucune image"); st.Quit(); return; }
                var got = Gpu.Read(st.Dev, tex!); int sw = b.Width;
                double Bad(int dx, int dy) { int n = 0, k = 0;
                    for (int y = 4; y < a.Height - 4; y++) for (int x = 4; x < a.Width - 4; x++) { k++;
                        int yy = Math.Min(y + oy + dy, b.Height - 1), g = got[yy * sw + x + ox + dx], w = want[y * a.Width + x];
                        for (int s = 0; s < 24; s += 8) if (Math.Abs((g >> s & 255) - (w >> s & 255)) > 3) { n++; break; } }
                    return 100.0 * n / k; }
                var best = (from dy in Enumerable.Range(-3, 7) from dx in Enumerable.Range(-3, 7) let v = Bad(dx, dy) orderby v select (dx, dy, v)).First();
                bool ok = best is { dx: 0, dy: 0, v: 0 } && st.Reveal == 1 && !st.Fallback;
                Console.WriteLine($"ALIGN {(ok ? "OK" : "ECHEC")} : decalage {best.dx},{best.dy}, pixels differents {best.v:F2} %, affichee {st.Reveal:F0}, repli {st.Fallback}, luminosite {st.Glass.Luminance:F2}");
                code = ok ? 0 : 1; st.Quit();
            });
        }).Start();
        st.Run(); form!.Invoke(form.Close); ui.Join(); return code;
    }
    sealed class Pattern : Form {
        readonly Bitmap b; readonly Rectangle a;
        public Pattern(Bitmap bmp, Rectangle r) { b = bmp; a = r; AutoScaleMode = AutoScaleMode.None; FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual; ShowInTaskbar = false; TopMost = true; Bounds = r; DoubleBuffered = true; }
        protected override bool ShowWithoutActivation => true;
        protected override void OnShown(EventArgs e) { Native.SetWindowPos(Handle, -1, a.X, a.Y, a.Width, a.Height, 0x10); base.OnShown(e); }
        protected override void OnPaint(PaintEventArgs e) => e.Graphics.DrawImageUnscaled(b, 0, 0);
    }
    public static int FailCapture() {
        using var st = new Stage(); var c = new Checker();
        new Thread(() => {
            st.Post(st.Show); Thread.Sleep(1000);
            st.Post(() => { c.Check("verre en direct", !st.Fallback && st.Cap.Running); st.Cap.Fail("panne simulee"); st.ResetStats(); });
            Thread.Sleep(600);
            st.Post(() => { c.Check("fond uni pendant la panne", st.Fallback); c.Check("toujours affichee", int.Parse(st.Stats().Split(' ')[0]) > 20); });
            Thread.Sleep(1200);
            st.Post(() => { c.Check("capture reprise", !st.Fallback && st.Cap.Running); st.Hide(); });
            Thread.Sleep(900);
            st.Post(() => { c.Check("capture arretee une fois masquee", !st.Cap.Running); st.Show(); });
            Thread.Sleep(1000);
            st.Post(() => { c.Check("reaffichage avec image fraiche", !st.Fallback && st.Cap.Running && st.Reveal == 1); st.Quit(); });
        }).Start();
        st.Run(); return c.Done("PANNE");
    }
}
sealed class Checker {
    int bad;
    public void Check(string name, bool ok) { Console.WriteLine($"{(ok ? "ok   " : "ECHEC")} {name}"); if (!ok) bad++; }
    public int Done(string title) { Console.WriteLine(bad == 0 ? $"{title} OK" : $"{title} ECHEC ({bad})"); return bad == 0 ? 0 : 1; }
}
