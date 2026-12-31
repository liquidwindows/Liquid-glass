using System.Drawing;

namespace LiquidWindows.Core;

/// Place de la mascotte, reperee par ses pieds : le long de la barre, ou le long du bas de l'ecran. Des fractions, pour suivre un changement d'ecran ou de largeur.
public static class PetSpot {
    public const float Half = 24, Tall = 66;
    /// Au-dessus de la barre : c'est la qu'elle retombe.
    public static bool OnBar(float x, RectangleF bar, float s) => x >= bar.Left - Half / 2 * s && x <= bar.Right + Half / 2 * s;
    static float At(float f, float from, float room) => from + Fit(f) * MathF.Max(0, room); static float Of(float x, float from, float room) => room <= 1 ? 0 : Fit((x - from) / room);
    /// `keep` : place laissee a la goutte, au debut de la barre.
    static float Start(RectangleF bar, float s, float keep) => bar.Left + MathF.Max(Half * s, keep);
    public static float BarX(float f, RectangleF bar, float s, float keep) => At(f, Start(bar, s, keep), bar.Right - Half * s - Start(bar, s, keep));
    public static float Along(float x, RectangleF bar, float s, float keep) => Of(x, Start(bar, s, keep), bar.Right - Half * s - Start(bar, s, keep));
    public static float GroundX(float f, float width, float s) => At(f, Half * s, width - 2 * Half * s);
    public static float Ground(float x, float width, float s) => Of(x, Half * s, width - 2 * Half * s);
    /// Une valeur illisible vaut le milieu.
    public static float Fit(float f) => float.IsFinite(f) ? Math.Clamp(f, 0, 1) : 0.5f;
}
