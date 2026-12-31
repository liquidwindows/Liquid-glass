using System.Text.Json;

namespace LiquidWindows.Core;

/// Couleurs du verre. `Text` : -1 suit le fond, 0 textes blancs, 1 textes noirs.
public readonly record struct GlassColors(Rgb Tint, float TintAmount, Rgb Glow, float GlowAmount, int Text);

public static class Themes {
    public static readonly (string Id, string Name)[] All = [("verre", "Verre d'origine"), ("clair", "Clair"), ("sombre", "Sombre"), ("colore", "Coloré"), ("neon", "Néon")];
    /// `hue` et `amount` vont de 0 a 1.
    public static GlassColors Colors(string id, float hue, float amount) {
        var c = Hue(hue); Rgb white = new(1, 1, 1), night = new(0.03f, 0.035f, 0.06f);
        return id switch { "clair" => new(white, 0.75f * amount, white, 0, 1), "sombre" => new(night, 0.9f * amount, white, 0, 0), "colore" => new(c, 0.7f * amount, c, 0, -1), "neon" => new(night, 0.55f, c, 0.3f + 0.7f * amount, 0), _ => new(white, 0, white, 0, -1) };
    }
    public static Rgb Hue(float h) { float F(float o) => Math.Clamp(MathF.Abs((h + o) % 1 * 6 - 3) - 1, 0, 1) * 0.85f + 0.1f; return new(F(0), F(2 / 3f), F(1 / 3f)); }
}

/// Theme a partager : seulement l'apparence, rien de personnel.
public sealed class ThemeFile {
    public const string Extension = ".liquidtheme"; const int MaxBytes = 20000; static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    public string App { get; set; } = ""; public string Theme { get; set; } = "verre"; public float Hue { get; set; } public float Amount { get; set; } = 0.6f;
    public float Size { get; set; } = 1; public float Strength { get; set; } = 1; public float Blur { get; set; } = 1; public float Contrast { get; set; } = 1; public string Effect { get; set; } = "vague"; public bool CoverTint { get; set; }
    public static string Export(Settings s) => JsonSerializer.Serialize(new ThemeFile { App = "Liquid Windows", Theme = s.Theme, Hue = s.ThemeHue, Amount = s.ThemeAmount, Size = s.Size, Strength = s.Strength, Blur = s.Blur, Contrast = s.Contrast, Effect = s.BassMode, CoverTint = s.PlayerTint }, Json);
    /// Faux si ce n'est pas un theme ; les reglages ne changent alors pas.
    public static bool Import(string text, Settings s) {
        if (text.Length > MaxBytes) return false; ThemeFile? t; try { t = JsonSerializer.Deserialize<ThemeFile>(text); } catch (JsonException) { return false; } if (t?.App != "Liquid Windows") return false;
        s.Theme = t.Theme; s.ThemeHue = t.Hue; s.ThemeAmount = t.Amount; s.Size = t.Size; s.Strength = t.Strength; s.Blur = t.Blur; s.Contrast = t.Contrast; s.BassMode = t.Effect; s.PlayerTint = t.CoverTint; s.Clamp(); return true;
    }
}
