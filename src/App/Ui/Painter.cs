using System.Numerics;
using System.Runtime.InteropServices;
using LiquidWindows.Glass;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.Direct3D11;
using Vortice.DirectWrite;
using Vortice.DXGI;
using Color4 = Vortice.Mathematics.Color4;
using Rect = Vortice.Mathematics.Rect;

namespace LiquidWindows.Ui;

enum Align { Left, Center, Right }

/// Icones et textes, dessines a leur taille reelle par Direct2D.
sealed class Painter : IDisposable {
    readonly ID2D1Factory1 factory; readonly ID2D1Device device; readonly ID2D1DeviceContext ctx; readonly IDWriteFactory write;
    readonly ID2D1SolidColorBrush brush; readonly Dictionary<(bool, float, bool, Align), IDWriteTextFormat> formats = new(); ID2D1Bitmap1? target;
    public Painter(ID3D11Device d3d) {
        factory = D2D1.D2D1CreateFactory<ID2D1Factory1>(); using var dxgi = d3d.QueryInterface<IDXGIDevice>();
        device = factory.CreateDevice(dxgi); ctx = device.CreateDeviceContext(DeviceContextOptions.None);
        write = DWrite.DWriteCreateFactory<IDWriteFactory>(); brush = ctx.CreateSolidColorBrush(new Color4(1, 1, 1, 1));
        ctx.TextAntialiasMode = Vortice.Direct2D1.TextAntialiasMode.Grayscale;
    }
    public void SetTarget(ID3D11Texture2D buffer) {
        ctx.Target = null; target?.Dispose(); using var s = buffer.QueryInterface<IDXGISurface>();
        target = ctx.CreateBitmapFromDxgiSurface(s, new BitmapProperties1(new PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied), 96, 96, BitmapOptions.Target | BitmapOptions.CannotDraw));
        ctx.Target = target;
    }
    public void Release() { ctx.Target = null; target?.Dispose(); target = null; }
    public void Begin() => ctx.BeginDraw();
    public void End() => ctx.EndDraw().CheckError();
    static Rect R(RectangleF r) => new(r.X, r.Y, r.Width, r.Height);
    public void Fill(RectangleF r, float radius, Color4 c) { brush.Color = c; ctx.FillRoundedRectangle(new RoundedRectangle { Rect = new Vortice.RawRectF(r.Left, r.Top, r.Right, r.Bottom), RadiusX = radius, RadiusY = radius }, brush); }
    IDWriteTextFormat Font(bool glyph, float size, bool bold, Align a) {
        size = MathF.Round(size * 2) / 2;
        if (formats.TryGetValue((glyph, size, bold, a), out var f)) return f;
        f = write.CreateTextFormat(glyph ? "Segoe Fluent Icons" : "Segoe UI Variable Text", bold ? FontWeight.SemiBold : FontWeight.Normal, Vortice.DirectWrite.FontStyle.Normal, size);
        f.TextAlignment = a switch { Align.Left => TextAlignment.Leading, Align.Right => TextAlignment.Trailing, _ => TextAlignment.Center };
        f.ParagraphAlignment = ParagraphAlignment.Center; f.WordWrapping = WordWrapping.NoWrap; return formats[(glyph, size, bold, a)] = f;
    }
    public void Text(string s, RectangleF r, float size, Color4 c, Align a = Align.Left, bool bold = false, bool glyph = false) {
        brush.Color = c; ctx.DrawText(s, Font(glyph, size, bold, a), R(r), brush, DrawTextOptions.Clip);
    }
    public float Measure(string s, float size) { using var l = write.CreateTextLayout(s, Font(false, size, false, Align.Left), 4000, 100); return l.Metrics.WidthIncludingTrailingWhitespace; }
    public ID2D1Bitmap Bitmap(byte[] bgra, int px) {
        var h = GCHandle.Alloc(bgra, GCHandleType.Pinned);
        try { return ctx.CreateBitmap(new Vortice.Mathematics.SizeI(px, px), h.AddrOfPinnedObject(), (uint)px * 4, new BitmapProperties(new PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied), 96, 96)); } finally { h.Free(); }
    }
    public void Image(ID2D1Bitmap b, RectangleF r, float opacity = 1) => ctx.DrawBitmap(b, R(r), opacity, InterpolationMode.HighQualityCubic, null, null);
    public void Clip(RectangleF r) => ctx.PushAxisAlignedClip(new Vortice.RawRectF(r.Left, r.Top, r.Right, r.Bottom), AntialiasMode.Aliased);
    public void Unclip() => ctx.PopAxisAlignedClip();
    public void Dispose() { Release(); foreach (var f in formats.Values) f.Dispose(); brush.Dispose(); ctx.Dispose(); device.Dispose(); factory.Dispose(); write.Dispose(); }
}
