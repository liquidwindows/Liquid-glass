using System.Drawing;

namespace LiquidWindows.Core;

public enum HitKind { None, Start, App, More, Status }
public readonly record struct HitTarget(HitKind Kind, int Index = 0);
public sealed record LayoutResult(GlassShape Bar, RectangleF Start, IReadOnlyList<RectangleF> Icons, RectangleF? More, RectangleF Status, int Overflow, float IconSize);

/// Place les elements de la barre. Les rectangles sont des cases contigues, sur toute la hauteur.
public static class BarLayout {
    public const float Height = 76.8f, Gap = 12.8f, MaxIcon = 40, MinIcon = 28, Pad = 16, StatusWidth = 196, Cell = 1.4f;

    public static LayoutResult Compute(int apps, SizeF area, float screenWidth, float scale) {
        float max = screenWidth * 0.92f / scale, free = max - 2 * Pad - StatusWidth;
        float icon = Math.Clamp(free / ((apps + 1) * Cell), MinIcon, MaxIcon), cell = icon * Cell;
        int shown = apps;
        // Une case pour le bouton Demarrer, et une pour le bouton « ... » s'il faut deborder.
        if ((apps + 1) * cell > free + 0.01f) shown = Math.Max(0, (int)(free / cell) - 2);
        int over = apps - shown;
        float w = 2 * Pad + StatusWidth + (1 + shown + (over > 0 ? 1 : 0)) * cell;
        float h = Height * scale, x0 = (area.Width - w * scale) / 2, y = area.Height - h - Gap * scale;
        RectangleF At(float left, float width) => new(x0 + left * scale, y, width * scale, h);
        float x = Pad; var start = At(x, cell); x += cell;
        var icons = new RectangleF[shown];
        for (int i = 0; i < shown; i++, x += cell) icons[i] = At(x, cell);
        RectangleF? more = null; if (over > 0) { more = At(x, cell); x += cell; }
        return new(new(x0, y, w * scale, h, h / 2), start, icons, more, At(x, StatusWidth), over, icon * scale);
    }
    public static HitTarget HitTest(LayoutResult l, PointF p) {
        if (l.Start.Contains(p)) return new(HitKind.Start);
        for (int i = 0; i < l.Icons.Count; i++) if (l.Icons[i].Contains(p)) return new(HitKind.App, i);
        if (l.More is { } m && m.Contains(p)) return new(HitKind.More);
        return l.Status.Contains(p) ? new(HitKind.Status) : default;
    }
}
