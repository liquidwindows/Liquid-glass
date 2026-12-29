namespace LiquidWindows.Core;

/// Rectangle arrondi, en pixels reels, relatif a la fenetre de verre.
public readonly record struct GlassShape(float X, float Y, float W, float H, float Radius) {
    /// Distance de fusion avec les autres formes ; negatif : celle de la scene.
    public float Melt { get; init; } = -1;
    /// Part de la largeur perdue en haut : 0 rectangle, 1 pointe.
    public float Taper { get; init; }
    /// Decor : la souris passe au travers.
    public bool Through { get; init; }
    public float Right => X + W;
    public float Bottom => Y + H;
    public bool Contains(float x, float y) => x >= X && x < Right && y >= Y && y < Bottom;
}
