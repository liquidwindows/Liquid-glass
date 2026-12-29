using System.Drawing;

namespace LiquidWindows.Core;

public enum HitKind { None, Start, App, More, Status, Grip, Widget, Media, Tray, Search }
public readonly record struct HitTarget(HitKind Kind, int Index = 0);
/// `Left` : goutte du widget ; `Right` : goutte du lecteur (leurs cotes s'echangent avec `swap`). `Media` : titre, precedent, lecture, suivant, progression.
/// `Cell` : case d'une icone ; au-dela, la case contient le titre de la fenetre.
public sealed record LayoutResult(GlassShape Bar, RectangleF Start, IReadOnlyList<RectangleF> Icons, RectangleF? More, RectangleF Status, int Overflow, float IconSize,
    GlassShape? Left = null, GlassShape? Right = null, IReadOnlyList<RectangleF>? Media = null, float Grip = 0, float Cell = 0, RectangleF? Tray = null, RectangleF? Search = null);

/// Place les elements de la barre. Les rectangles sont des cases sur toute la hauteur.
public static class BarLayout {
    public const float Height = 76.8f, Gap = 12.8f, MaxIcon = 40, MinIcon = 28, Pad = 16, StatusWidth = 198, Cell = 1.4f, SideGap = 15, GripWidth = 14, MediaButton = 38, MaxLabel = 190, MinLabel = 64, TrayWidth = 34, SearchWidth = 44;
    public const float MinWidth = 2 * Pad + StatusWidth + 4 * MinIcon * Cell;

    /// `labels` : largeur voulue pour le titre de chaque appli, 0 sans titre.
    /// `width` : largeur choisie par l'utilisateur, 0 pour suivre le nombre d'applis. `left`, `right` : largeur des gouttes, 0 si absentes.
    public static LayoutResult Compute(int apps, SizeF area, float screenWidth, float scale, float width = 0, float left = 0, float right = 0, float maxWidth = 0, bool swap = false, IReadOnlyList<float>? labels = null, bool tray = false, bool search = false) {
        float status = StatusWidth + (tray ? TrayWidth : 0), loupe = search ? SearchWidth : 0, taken = status + loupe;
        float side = MathF.Max(left, right); if (side > 0) side += SideGap;
        float max = maxWidth > 0 ? MathF.Max(MinWidth, maxWidth) : MathF.Max(MinWidth, screenWidth * 0.92f / scale - 2 * side), limit = width > 0 ? Math.Clamp(width, MinWidth, max) : max, free = limit - 2 * Pad - taken;
        float icon = Math.Clamp(free / ((apps + 1) * Cell), MinIcon, MaxIcon), cell = icon * Cell;
        int shown = apps;
        // Une case pour le bouton Demarrer, et une pour le bouton « ... » s'il faut deborder.
        if ((apps + 1) * cell > free + 0.01f) shown = Math.Max(0, (int)(free / cell) - 2);
        if (search && shown < Math.Min(apps, 3)) return Compute(apps, area, screenWidth, scale, width, left, right, maxWidth, swap, labels, tray); // barre tres etroite : les applis passent avant la loupe
        int over = apps - shown, cells = 1 + shown + (over > 0 ? 1 : 0);
        float w = width > 0 ? limit : 2 * Pad + taken + cells * cell;
        float h = Height * scale, x0 = (area.Width - w * scale) / 2, y = area.Height - h - Gap * scale;
        RectangleF At(float l, float wd) => new(x0 + l * scale, y, wd * scale, h);
        // Barre elargie : les applis partent de la gauche, et la place libre va aux titres.
        var extra = over > 0 || labels is null ? null : Fit(labels, w - 2 * Pad - taken - cells * cell);
        float x = Pad; var start = At(x, cell); x += cell; RectangleF? find = search ? At(x, loupe) : null; x += loupe;
        var icons = new RectangleF[shown];
        for (int i = 0; i < shown; i++) { float c = cell + (extra is not null && i < extra.Length ? extra[i] : 0); icons[i] = At(x, c); x += c; }
        RectangleF? more = null; if (over > 0) more = At(x, cell);
        GlassShape? Side(float l, float wd) => wd <= 0 ? null : new(x0 + l * scale, y, wd * scale, h, h / 2);
        float before = -SideGap, after = w + SideGap; var r = swap ? Side(before - right, right) : Side(after, right); var lf = swap ? Side(after, left) : Side(before - left, left);
        return new(new(x0, y, w * scale, h, h / 2), start, icons, more, At(w - Pad - StatusWidth, StatusWidth), over, icon * scale, lf, r, r is { } m ? MediaRects(m, scale) : null, GripWidth * scale, cell * scale, tray ? At(w - Pad - status, TrayWidth) : null, find);
    }
    /// Zones du lecteur, ou qu'il soit. La progression passe devant les autres.
    public static RectangleF[] MediaRects(GlassShape m, float scale) {
        float b = MediaButton * scale, from = m.Right - 3 * b - 14 * scale, x = m.X + m.H, low = 17 * scale;
        return [new(m.X, m.Y, from - m.X, m.H), new(from, m.Y, b, m.H), new(from + b, m.Y, b, m.H), new(from + 2 * b, m.Y, b, m.H), new(x, m.Bottom - low, m.Right - 20 * scale - x, low)];
    }
    /// Partage la place entre les titres : les courts gardent leur largeur, les longs sont coupes au meme endroit.
    /// S'il n'y a pas la place pour tous, les premieres applis en ont un, plutot que personne.
    public static float[] Fit(IReadOnlyList<float> want, float free) {
        var r = want.Select(v => Math.Clamp(v, 0, MaxLabel)).ToArray(); if (r.Sum() <= free) return r;
        float need = 0; for (int i = 0; i < r.Length; i++) { need += MathF.Min(r[i], MinLabel); if (need > free) { Array.Clear(r, i, r.Length - i); break; } } if (r.Sum() <= free) return r;
        float cap = 0, left = MathF.Max(0, free); int n = r.Count(v => v > 0);
        foreach (var v in r.Where(v => v > 0).Order()) { if ((v - cap) * n > left) { cap += left / n; break; } left -= (v - cap) * n; cap = v; n--; }
        return r.Select(v => MathF.Min(v, cap)).ToArray();
    }
    public static float Natural(int apps, bool tray = false, bool search = false) => 2 * Pad + StatusWidth + (tray ? TrayWidth : 0) + (search ? SearchWidth : 0) + (apps + 1) * MaxIcon * Cell;
    /// Largeur voulue quand on tire un bord jusqu'a `x` : l'autre bord suit, la barre reste centree.
    public static float Resize(LayoutResult l, float x, float scale, float max) => Math.Clamp(2 * MathF.Abs(x - (l.Bar.X + l.Bar.W / 2)) / scale, MinWidth, MathF.Max(MinWidth, max));

    public static HitTarget HitTest(LayoutResult l, PointF p) {
        if (l.Bar.Contains(p.X, p.Y)) { if (p.X < l.Bar.X + l.Grip) return new(HitKind.Grip, 0); if (p.X >= l.Bar.Right - l.Grip) return new(HitKind.Grip, 1); }
        if (l.Start.Contains(p)) return new(HitKind.Start); if (l.Search is { } f && f.Contains(p)) return new(HitKind.Search);
        for (int i = 0; i < l.Icons.Count; i++) if (l.Icons[i].Contains(p)) return new(HitKind.App, i);
        if (l.More is { } m && m.Contains(p)) return new(HitKind.More);
        if (l.Tray is { } t && t.Contains(p)) return new(HitKind.Tray);
        if (l.Left is { } w && w.Contains(p.X, p.Y)) return new(HitKind.Widget);
        for (int i = (l.Media?.Count ?? 0) - 1; i >= 0; i--) if (l.Media![i].Contains(p)) return new(HitKind.Media, i);
        return l.Status.Contains(p) ? new(HitKind.Status) : default;
    }
}
