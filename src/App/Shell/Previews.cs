using System.Runtime.InteropServices;

namespace LiquidWindows.Shell;

/// Miniatures en direct : Windows les dessine lui-meme dans de petites fenetres posees sur le panneau. L'appli n'en voit pas le contenu.
sealed class Previews : IDisposable {
    [StructLayout(LayoutKind.Sequential)] struct Props { public uint Flags; public Native.RECT Dest, Source; public byte Opacity; public int Visible, ClientOnly; }
    [DllImport("dwmapi")] static extern int DwmRegisterThumbnail(nint dest, nint src, out nint thumb);
    [DllImport("dwmapi")] static extern int DwmUnregisterThumbnail(nint thumb);
    [DllImport("dwmapi")] static extern int DwmQueryThumbnailSourceSize(nint thumb, out Size size);
    [DllImport("dwmapi")] static extern int DwmUpdateThumbnailProperties(nint thumb, in Props p);
    [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(nint h, int a, in int v, int n);
    sealed class One { public nint Source, Window, Thumb; public Rectangle At; }
    static readonly Native.WndProc proc = (h, m, w, l) => m == 0x84 ? -1 : m == 0x21 ? 3 : Native.DefWindowProcW(h, m, w, l); static bool registered;
    readonly List<One> all = new(); public bool Recordable;
    public int Count => all.Count; public IEnumerable<Rectangle> Places => all.Select(o => o.At);
    /// Montre exactement ces fenetres, chacune centree dans sa place a l'ecran.
    public void Sync(IReadOnlyList<(nint Source, Rectangle Slot)> want) {
        for (int i = all.Count - 1; i >= 0; i--) if (!want.Any(w => w.Source == all[i].Source)) { Remove(all[i]); all.RemoveAt(i); }
        foreach (var (src, slot) in want) {
            if (all.Find(o => o.Source == src) is not { } one) { if (Create(src) is not { } made) continue; all.Add(one = made); }
            if (DwmQueryThumbnailSourceSize(one.Thumb, out var z) != 0 || z.Width < 1 || z.Height < 1) continue;
            float k = MathF.Min(slot.Width / (float)z.Width, slot.Height / (float)z.Height); int w = Math.Max(8, (int)(z.Width * k)), h = Math.Max(8, (int)(z.Height * k)); var at = new Rectangle(slot.X + (slot.Width - w) / 2, slot.Y + (slot.Height - h) / 2, w, h);
            if (at == one.At) continue; one.At = at;
            DwmUpdateThumbnailProperties(one.Thumb, new Props { Flags = 1 | 4 | 8, Dest = new() { R = w, B = h }, Opacity = 255, Visible = 1 });
            Native.SetWindowPos(one.Window, -1, at.X, at.Y, w, h, 0x50);
        }
    }
    One? Create(nint src) {
        if (!registered) { var c = new Native.WNDCLASS { proc = proc, name = "LiquidWindowsPreview" }; Native.RegisterClassW(ref c); registered = true; }
        nint w = Native.CreateWindowExW(0x8 | 0x20 | 0x80 | 0x8000000, "LiquidWindowsPreview", "", 0x80000000, 0, 0, 8, 8, 0, 0, 0, 0); if (w == 0) return null;
        DwmSetWindowAttribute(w, 33, 3, 4); if (!Recordable && Environment.GetEnvironmentVariable("GLASS_NO_EXCLUDE") is null) Native.SetWindowDisplayAffinity(w, 0x11);
        if (DwmRegisterThumbnail(w, src, out var t) != 0) { Native.DestroyWindow(w); return null; } return new() { Source = src, Window = w, Thumb = t };
    }
    static void Remove(One o) { DwmUnregisterThumbnail(o.Thumb); Native.DestroyWindow(o.Window); }
    public void Dispose() { foreach (var o in all) Remove(o); all.Clear(); }
}
