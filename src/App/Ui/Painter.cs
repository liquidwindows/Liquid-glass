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
    readonly ID2D1SolidColorBrush brush; readonly Dictionary<(string, float, bool, Align), IDWriteTextFormat> formats = new(); ID2D1Bitmap1? target;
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
    IDWriteTextFormat Font(string family, float size, bool bold, Align a) {
        size = MathF.Round(size * 2) / 2;
        if (formats.TryGetValue((family, size, bold, a), out var f)) return f;
        f = write.CreateTextFormat(family, bold ? FontWeight.SemiBold : FontWeight.Normal, Vortice.DirectWrite.FontStyle.Normal, size);
        f.TextAlignment = a switch { Align.Left => TextAlignment.Leading, Align.Right => TextAlignment.Trailing, _ => TextAlignment.Center };
        f.ParagraphAlignment = ParagraphAlignment.Center; f.WordWrapping = WordWrapping.NoWrap;
        if (family == TextFont) { using var dots = write.CreateEllipsisTrimmingSign(f); f.SetTrimming(new Trimming { Granularity = TrimmingGranularity.Character }, dots); }
        return formats[(family, size, bold, a)] = f;
    }
    public void Text(string s, RectangleF r, float size, Color4 c, Align a = Align.Left, bool bold = false, bool glyph = false) {
        brush.Color = c; ctx.DrawText(s, Font(glyph ? "Segoe Fluent Icons" : TextFont, size, bold, a), R(r), brush, DrawTextOptions.Clip);
    }
    public void Emoji(string s, RectangleF r, float size, float opacity) { brush.Color = new(1, 1, 1, opacity); ctx.DrawText(s, Font("Segoe UI Emoji", size, false, Align.Center), R(r), brush, DrawTextOptions.EnableColorFont); }
    const string TextFont = "Segoe UI Variable Text";
    /// Image aux coins arrondis.
    public void Cover(ID2D1Bitmap b, RectangleF r, float radius, float opacity, float narrow = 1, float turn = 0) {
        var at = new Vector2(r.X + r.Width / 2, r.Y + r.Height / 2); float w = r.Width * narrow;
        using var br = ctx.CreateBitmapBrush(b, new BitmapBrushProperties1 { ExtendModeX = ExtendMode.Clamp, ExtendModeY = ExtendMode.Clamp, InterpolationMode = InterpolationMode.HighQualityCubic }, new BrushProperties { Opacity = opacity, Transform = Matrix3x2.CreateScale(r.Width / b.Size.Width) * Matrix3x2.CreateTranslation(r.X, r.Y) * Matrix3x2.CreateRotation(turn, at) * Matrix3x2.CreateScale(narrow, 1, at) });
        ctx.FillRoundedRectangle(new RoundedRectangle { Rect = new Vortice.RawRectF(at.X - w / 2, r.Top, at.X + w / 2, r.Bottom), RadiusX = radius * narrow, RadiusY = radius }, br);
    }
    /// Image etiree sur toute la zone.
    public void Spread(ID2D1Bitmap b, RectangleF r, float radius, float opacity) {
        using var br = ctx.CreateBitmapBrush(b, new BitmapBrushProperties1 { ExtendModeX = ExtendMode.Clamp, ExtendModeY = ExtendMode.Clamp, InterpolationMode = InterpolationMode.Cubic }, new BrushProperties { Opacity = opacity, Transform = Matrix3x2.CreateScale(r.Width / b.Size.Width, r.Height / b.Size.Height) * Matrix3x2.CreateTranslation(r.X, r.Y) });
        ctx.FillRoundedRectangle(new RoundedRectangle { Rect = new Vortice.RawRectF(r.Left, r.Top, r.Right, r.Bottom), RadiusX = radius, RadiusY = radius }, br);
    }
    /// Mot dessine a `scale` fois sa taille autour de `at` (milieu), sans changer de police.
    public void Word(string s, PointF at, float width, float size, float scale, Color4 c) {
        ctx.Transform = Matrix3x2.CreateScale(scale, new Vector2(at.X, at.Y)); brush.Color = c; ctx.DrawText(s, Font(TextFont, size, true, Align.Center), R(new(at.X - width / 2 - size, at.Y - size, width + 2 * size, 2 * size)), brush, DrawTextOptions.None); ctx.Transform = Matrix3x2.Identity;
    }
    public float Measure(string s, float size, bool bold = false) { using var l = write.CreateTextLayout(s, Font(TextFont, size, bold, Align.Left), 4000, 100); return l.Metrics.WidthIncludingTrailingWhitespace; }
    public ID2D1Bitmap Bitmap(byte[] bgra, int px) {
        var h = GCHandle.Alloc(bgra, GCHandleType.Pinned);
        try { return ctx.CreateBitmap(new Vortice.Mathematics.SizeI(px, px), h.AddrOfPinnedObject(), (uint)px * 4, new BitmapProperties(new PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied), 96, 96)); } finally { h.Free(); }
    }
    public void Image(ID2D1Bitmap b, RectangleF r, float opacity = 1) => ctx.DrawBitmap(b, R(r), opacity, InterpolationMode.HighQualityCubic, null, null);
    public void Clip(RectangleF r) => ctx.PushAxisAlignedClip(new Vortice.RawRectF(r.Left, r.Top, r.Right, r.Bottom), AntialiasMode.Aliased);
    public void Unclip() => ctx.PopAxisAlignedClip();
    public void Dispose() { Release(); foreach (var f in formats.Values) f.Dispose(); brush.Dispose(); ctx.Dispose(); device.Dispose(); factory.Dispose(); write.Dispose(); }
}
