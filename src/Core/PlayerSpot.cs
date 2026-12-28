using System.Drawing;

namespace LiquidWindows.Core;

/// Place choisie du lecteur : fractions de la place libre, pour rester bonne si l'ecran ou le lecteur change de taille.
public static class PlayerSpot {
    public const float Margin = 10, Magnet = 28;
    public static PointF At(float fx, float fy, SizeF area, SizeF size, float s) => new(Margin * s + fx * MathF.Max(0, area.Width - size.Width - 2 * Margin * s), Margin * s + fy * MathF.Max(0, area.Height - size.Height - 2 * Margin * s));
    public static (float X, float Y) From(PointF p, SizeF area, SizeF size, float s, bool magnet) {
        float F(float v, float room) { if (room <= 1) return 0; float d = v - Margin * s; if (magnet && d < Magnet * s) return 0; if (magnet && room - d < Magnet * s) return 1; return Math.Clamp(d / room, 0, 1); }
        return (F(p.X, area.Width - size.Width - 2 * Margin * s), F(p.Y, area.Height - size.Height - 2 * Margin * s));
    }
}
