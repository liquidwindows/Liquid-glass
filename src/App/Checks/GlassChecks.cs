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
        glass.Look = glass.Look with { Blur = 0, Tint = 0 };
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
    static int[] Render(ID3D11Device dev, GlassRenderer glass, int w, Func<int, int, int> f, float merge, params GlassShape[] shapes) {
        var data = new int[w * H];
        for (int y = 0; y < H; y++) for (int x = 0; x < w; x++) data[y * w + x] = f(x, y);
        using var src = dev.CreateTexture2D(Gpu.Desc(w, H, BindFlags.ShaderResource));
        dev.ImmediateContext.UpdateSubresource(data, src, 0, (uint)w * 4);
        using var dst = dev.CreateTexture2D(Gpu.Desc(w, H, BindFlags.RenderTarget)); using var rtv = dev.CreateRenderTargetView(dst);
        glass.Render(src, rtv, new(w, H), shapes, merge); return Gpu.Read(dev, dst);
    }
    /// Place une mire derriere la barre et compare la bande capturee, en memoire seulement.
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
