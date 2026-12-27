namespace LiquidWindows.Core;

/// Rectangle arrondi, en pixels reels, relatif a la fenetre de verre.
public readonly record struct GlassShape(float X, float Y, float W, float H, float Radius) {
    public float Right => X + W;
    public float Bottom => Y + H;
    public bool Contains(float x, float y) => x >= X && x < Right && y >= Y && y < Bottom;
}
