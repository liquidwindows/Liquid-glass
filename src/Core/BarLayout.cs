using System.Drawing;

namespace LiquidWindows.Core;

public enum HitKind { None, Start, App, More, Status, Grip, Widget, Media }
public readonly record struct HitTarget(HitKind Kind, int Index = 0);
/// `Left` et `Right` sont les deux gouttes a cote de la barre : le widget et le lecteur. `Media` : titre, precedent, lecture, suivant.
public sealed record LayoutResult(GlassShape Bar, RectangleF Start, IReadOnlyList<RectangleF> Icons, RectangleF? More, RectangleF Status, int Overflow, float IconSize,
    GlassShape? Left = null, GlassShape? Right = null, IReadOnlyList<RectangleF>? Media = null, float Grip = 0);

/// Place les elements de la barre. Les rectangles sont des cases sur toute la hauteur.
public static class BarLayout {
    public const float Height = 76.8f, Gap = 12.8f, MaxIcon = 40, MinIcon = 28, Pad = 16, StatusWidth = 196, Cell = 1.4f, SideGap = 15, GripWidth = 14, MediaButton = 38;
    public const float MinWidth = 2 * Pad + StatusWidth + 4 * MinIcon * Cell;

    /// `width` : largeur choisie par l'utilisateur, 0 pour suivre le nombre d'applis. `left`, `right` : largeur des gouttes, 0 si absentes.
    public static LayoutResult Compute(int apps, SizeF area, float screenWidth, float scale, float width = 0, float left = 0, float right = 0, float maxWidth = 0) {
        float side = MathF.Max(left, right); if (side > 0) side += SideGap;
        float max = maxWidth > 0 ? MathF.Max(MinWidth, maxWidth) : MathF.Max(MinWidth, screenWidth * 0.92f / scale - 2 * side), limit = width > 0 ? Math.Clamp(width, MinWidth, max) : max, free = limit - 2 * Pad - StatusWidth;
        float icon = Math.Clamp(free / ((apps + 1) * Cell), MinIcon, MaxIcon), cell = icon * Cell;
        int shown = apps;
        // Une case pour le bouton Demarrer, et une pour le bouton « ... » s'il faut deborder.
        if ((apps + 1) * cell > free + 0.01f) shown = Math.Max(0, (int)(free / cell) - 2);
        int over = apps - shown, cells = 1 + shown + (over > 0 ? 1 : 0);
        float w = width > 0 ? limit : 2 * Pad + StatusWidth + cells * cell;
        float h = Height * scale, x0 = (area.Width - w * scale) / 2, y = area.Height - h - Gap * scale;
        RectangleF At(float l, float wd) => new(x0 + l * scale, y, wd * scale, h);
        // Barre elargie : les applis restent groupees, au milieu de la place libre.
        float x = Pad + MathF.Max(0, (w - 2 * Pad - StatusWidth - cells * cell) / 2); var start = At(x, cell); x += cell;
        var icons = new RectangleF[shown];
        for (int i = 0; i < shown; i++, x += cell) icons[i] = At(x, cell);
        RectangleF? more = null; if (over > 0) more = At(x, cell);
        GlassShape? Side(float l, float wd) => wd <= 0 ? null : new(x0 + l * scale, y, wd * scale, h, h / 2);
        var r = Side(w + SideGap, right); RectangleF[]? media = null;
        if (r is { } m) {
            float b = MediaButton * scale, from = m.Right - 3 * b - 14 * scale;
            media = [new(m.X, y, from - m.X, h), new(from, y, b, h), new(from + b, y, b, h), new(from + 2 * b, y, b, h)];
        }
        return new(new(x0, y, w * scale, h, h / 2), start, icons, more, At(w - Pad - StatusWidth, StatusWidth), over, icon * scale, Side(-SideGap - left, left), r, media, GripWidth * scale);
    }
    /// Largeur voulue quand on tire un bord jusqu'a `x` : l'autre bord suit, la barre reste centree.
    public static float Resize(LayoutResult l, float x, float scale, float max) => Math.Clamp(2 * MathF.Abs(x - (l.Bar.X + l.Bar.W / 2)) / scale, MinWidth, MathF.Max(MinWidth, max));

    public static HitTarget HitTest(LayoutResult l, PointF p) {
        if (l.Bar.Contains(p.X, p.Y)) { if (p.X < l.Bar.X + l.Grip) return new(HitKind.Grip, 0); if (p.X >= l.Bar.Right - l.Grip) return new(HitKind.Grip, 1); }
        if (l.Start.Contains(p)) return new(HitKind.Start);
        for (int i = 0; i < l.Icons.Count; i++) if (l.Icons[i].Contains(p)) return new(HitKind.App, i);
        if (l.More is { } m && m.Contains(p)) return new(HitKind.More);
        if (l.Left is { } w && w.Contains(p.X, p.Y)) return new(HitKind.Widget);
        for (int i = 0; i < (l.Media?.Count ?? 0); i++) if (l.Media![i].Contains(p)) return new(HitKind.Media, i);
        return l.Status.Contains(p) ? new(HitKind.Status) : default;
    }
}
