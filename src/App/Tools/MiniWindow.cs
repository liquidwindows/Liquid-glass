using System.Runtime.InteropServices;

namespace LiquidWindows.Tools;

/// Une fenetre en direct, en petit, toujours devant. Windows la dessine lui-meme : l'appli n'en lit pas l'image.
sealed class MiniWindow : IDisposable {
    [StructLayout(LayoutKind.Sequential)] struct Props { public uint Flags; public Native.RECT Dest, Source; public byte Opacity; public int Visible, ClientOnly; }
    [DllImport("dwmapi")] static extern int DwmRegisterThumbnail(nint dest, nint src, out nint thumb);
    [DllImport("dwmapi")] static extern int DwmUnregisterThumbnail(nint thumb);
    [DllImport("dwmapi")] static extern int DwmQueryThumbnailSourceSize(nint thumb, out Size size);
    [DllImport("dwmapi")] static extern int DwmUpdateThumbnailProperties(nint thumb, in Props p);
    [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(nint h, int a, in int v, int n);
    static MiniWindow? current; static bool registered;
    static readonly Native.WndProc proc = (h, m, w, l) => current is { } c && c.Handle == h && c.OnMessage(m, w, l) is { } r ? r : Native.DefWindowProcW(h, m, w, l);
    public nint Handle { get; private set; } public nint Source { get; } nint thumb; Size last; const int Grip = 12, Least = 160;
    public event Action? Closed; public bool Alive => Handle != 0; /// Largeur au moment de fermer.
    public int LastWidth { get; private set; }
    public Rectangle Bounds { get { Native.GetWindowRect(Handle, out var r); return Rectangle.FromLTRB(r.L, r.T, r.R, r.B); } }
    MiniWindow(nint src, Func<Func<nint>, nint> n) { Source = src; nested = n; } readonly Func<Func<nint>, nint> nested;
    /// `width` : largeur voulue ; la hauteur suit la fenetre montree.
    public static MiniWindow? Open(nint src, Rectangle screen, int width, Func<Func<nint>, nint> nested) {
        current?.Dispose(); if (!registered) { var c = new Native.WNDCLASS { proc = proc, name = "LiquidWindowsMini", style = 8, cursor = Native.LoadCursorW(0, 32512) }; if (Native.RegisterClassW(ref c) == 0) return null; registered = true; }
        var m = new MiniWindow(src, nested); current = m; m.Handle = Native.CreateWindowExW(0x8 | 0x80 | 0x8000000, "LiquidWindowsMini", "Liquid Windows", 0x80000000, 0, 0, 8, 8, 0, 0, 0, 0); if (m.Handle == 0) { current = null; return null; }
        if (DwmRegisterThumbnail(m.Handle, src, out m.thumb) != 0) { m.Dispose(); return null; }
        DwmSetWindowAttribute(m.Handle, 33, 2, 4); DwmQueryThumbnailSourceSize(m.thumb, out var z); m.last = z.Width > 0 && z.Height > 0 ? z : new(16, 9); int h = Math.Clamp(width * m.last.Height / m.last.Width, 90, screen.Height * 2 / 3); width = Math.Max(Least, h * m.last.Width / m.last.Height);
        Native.SetWindowPos(m.Handle, -1, screen.Right - width - 24, screen.Top + 24, width, h, 0x50); m.Fit(); return m;
    }
    void Fit() { var b = Bounds; DwmUpdateThumbnailProperties(thumb, new Props { Flags = 1 | 4 | 8 | 16, Dest = new() { R = b.Width, B = b.Height }, Opacity = 255, Visible = 1, ClientOnly = 0 }); }
    /// Une fois par seconde : suit la forme de la fenetre et se ferme avec elle.
    public void Step() {
        if (!Alive) return; if (!Native.IsWindow(Source)) { Dispose(); return; }
        if (Native.IsIconic(Source) || DwmQueryThumbnailSourceSize(thumb, out var z) != 0 || z.Width < 1 || z.Height < 1 || z == last) return; last = z; var b = Bounds; Native.SetWindowPos(Handle, -1, b.X, b.Y, b.Width, Math.Max(60, b.Width * z.Height / z.Width), 0x10); Fit();
    }
    unsafe nint? OnMessage(uint m, nint w, nint l) {
        switch (m) {
            case 0x84: { var b = Bounds; int x = (short)(l & 0xFFFF), y = (short)(l >> 16 & 0xFFFF); bool r = x >= b.Right - Grip, d = y >= b.Bottom - Grip, g = x < b.Left + Grip, t = y < b.Top + Grip; return r && d ? 17 : g && d ? 16 : r && t ? 14 : g && t ? 13 : r ? 11 : g ? 10 : 2; } // bords : taille ; ailleurs : deplacer
            case 0x21: return 3;
            // Deplacer ou agrandir : Windows tourne alors dans sa propre boucle, la barre doit continuer a vivre.
            case 0xA1: { nint h = Handle; return nested(() => Native.DefWindowProcW(h, m, w, l)); }
            case 0x214: { var r = (Native.RECT*)l; int wd = Math.Max(Least, r->R - r->L), h = Math.Max(60, wd * last.Height / Math.Max(1, last.Width)); bool left = w is 1 or 4 or 7, up = w is 4 or 5; if (left) r->L = r->R - wd; else r->R = r->L + wd; if (up) r->T = r->B - h; else r->B = r->T + h; return 1; }
            case 0x5: if (thumb != 0) Fit(); return 0;
            case 0xA3: { nint s = Source; Dispose(); Shell.Apps.Activate(s); return 0; } // double-clic : retour a la vraie fenetre
            case 0xA5 or 0x205: Dispose(); return 0; // clic droit : fermer
        }
        return null;
    }
    public void Dispose() { if (Handle == 0) return; LastWidth = Bounds.Width; nint h = Handle; Handle = 0; if (thumb != 0) DwmUnregisterThumbnail(thumb); thumb = 0; if (current == this) current = null; Native.DestroyWindow(h); Closed?.Invoke(); }
}
