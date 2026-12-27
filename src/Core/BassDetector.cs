namespace LiquidWindows.Core;

/// Force des basses, de 0 a 1, quel que soit le volume : chaque coup est compare aux plus forts des dernieres secondes.
public sealed class BassDetector {
    const float Cut = 110; float a, b, c, peak, slow, loud; double energy, total; int count;
    public float Level { get; private set; }
    public void Reset() { a = b = c = peak = slow = loud = Level = 0; energy = total = 0; count = 0; }
    /// `samples` : canaux entrelaces.
    public void Feed(ReadOnlySpan<float> samples, int channels, int rate) {
        if (channels < 1 || rate < 1000) return; float k = 1 - MathF.Exp(-2 * MathF.PI * Cut / rate); int block = rate / 100;
        for (int i = 0; i + channels <= samples.Length; i += channels) {
            float s = 0; for (int j = 0; j < channels; j++) s += samples[i + j]; s /= channels; if (!float.IsFinite(s)) s = 0;
            a += k * (s - a); b += k * (a - b); c += k * (b - c); energy += c * c; total += s * s;
            if (++count >= block) { Block(MathF.Sqrt((float)(energy / count)), MathF.Sqrt((float)(total / count))); energy = total = 0; count = 0; }
        }
    }
    void Block(float v, float all) {
        peak = MathF.Max(v, peak * 0.9985f); slow += (v - slow) * 0.02f; loud = MathF.Max(all, loud * 0.9985f);
        // Des basses noyees dans les aigus ne comptent pas. Un coup depasse nettement la moyenne ; une basse tenue compte un peu.
        float hit = peak < 0.004f ? 0 : Math.Clamp((v - slow * 0.8f) / MathF.Max(peak * 0.75f, loud * 0.3f), 0, 1);
        Level = hit > Level ? hit : MathF.Max(0, Level - 0.055f);
    }
}
