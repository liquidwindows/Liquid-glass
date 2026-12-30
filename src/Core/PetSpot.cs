using System.Drawing;

namespace LiquidWindows.Core;

/// Place de la mascotte, reperee par ses pieds : le long de la barre, ou n'importe ou sur l'ecran. Des fractions, pour suivre un changement d'ecran ou de largeur.
public static class PetSpot {
    public const float Half = 24, Tall = 66, Low = 4, Reach = 46;
    /// Lachee assez pres du dessus de la barre, elle s'y pose.
    public static bool OnBar(PointF feet, RectangleF bar, float s) => feet.X >= bar.Left - Half * s && feet.X <= bar.Right + Half * s && feet.Y > bar.Top - Reach * s;
    /// `keep` : place laissee a la goutte, au debut de la barre.
    static (float From, float Room) Span(RectangleF bar, float s, float keep) { float from = bar.Left + MathF.Max(Half * s, keep); return (from, MathF.Max(0, bar.Right - Half * s - from)); }
    public static float BarX(float f, RectangleF bar, float s, float keep) { var (from, room) = Span(bar, s, keep); return from + Fit(f) * room; }
    public static float Along(float x, RectangleF bar, float s, float keep) { var (from, room) = Span(bar, s, keep); return room <= 1 ? 0 : Fit((x - from) / room); }
    static RectangleF Area(SizeF screen, float s) => new(Half * s, Tall * s, MathF.Max(0, screen.Width - 2 * Half * s), MathF.Max(0, screen.Height - (Tall + Low) * s));
    public static PointF At(float fx, float fy, SizeF screen, float s) { var a = Area(screen, s); return new(a.X + Fit(fx) * a.Width, a.Y + Fit(fy) * a.Height); }
    public static (float X, float Y) From(PointF feet, SizeF screen, float s) { var a = Area(screen, s); return (a.Width <= 1 ? 0 : Fit((feet.X - a.X) / a.Width), a.Height <= 1 ? 0 : Fit((feet.Y - a.Y) / a.Height)); }
    /// Une valeur illisible vaut le milieu.
    public static float Fit(float f) => float.IsFinite(f) ? Math.Clamp(f, 0, 1) : 0.5f;
}
