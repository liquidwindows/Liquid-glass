namespace LiquidWindows.Core;

public readonly record struct Rgb(float R, float G, float B) {
    static float Lin(float c) => c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
    public float Luminance => 0.2126f * Lin(R) + 0.7152f * Lin(G) + 0.0722f * Lin(B);
    public Rgb To(Rgb o, float t) => new(R + (o.R - R) * t, G + (o.G - G) * t, B + (o.B - B) * t);
}
/// Couleur d'une pochette, puis version assez sombre ou assez claire pour que le texte reste lisible dessus.
public static class CoverTint {
    /// `bgra` : pixels opaques. Les couleurs vives comptent plus que les gris.
    public static Rgb Pick(ReadOnlySpan<byte> bgra) {
        double r = 0, g = 0, b = 0, sum = 0;
        for (int i = 0; i + 3 < bgra.Length; i += 16) {
            int hi = Math.Max(bgra[i], Math.Max(bgra[i + 1], bgra[i + 2])), lo = Math.Min(bgra[i], Math.Min(bgra[i + 1], bgra[i + 2]));
            double s = (hi - lo) / 255.0, w = 0.01 + s * s; b += w * bgra[i]; g += w * bgra[i + 1]; r += w * bgra[i + 2]; sum += w * 255;
        }
        return sum == 0 ? new(0.5f, 0.5f, 0.5f) : new((float)(r / sum), (float)(g / sum), (float)(b / sum));
    }
    public static Rgb Tone(Rgb c, bool darkText) {
        for (int i = 0; i < 40 && (darkText ? c.Luminance < 0.5f : c.Luminance > 0.1f); i++) c = darkText ? c.To(new(1, 1, 1), 0.1f) : new(c.R * 0.92f, c.G * 0.92f, c.B * 0.92f);
        return c;
    }
}
