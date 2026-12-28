namespace LiquidWindows.Core;

/// Force des basses, de 0 a 1, quel que soit le volume : chaque coup est compare aux plus forts des dernieres secondes.
public sealed class BassDetector {
    const float Cut = 110; float a, b, c, peak, slow, loud, recent, sudden, high; double energy, total; int count;
    public float Level { get; private set; }
    /// Sons du PC : une basse, ou un son qui surgit apres un calme (notification, clic, explosion). Une voix continue ne compte pas.
    public float Sound => MathF.Max(Level, sudden);
    /// Voix et melodie : force de ce qui n'est pas de la basse.
    public float Voice { get; private set; }
    /// Plus aucun son ne sort : le prochain surgira du silence.
    public void Quiet() { recent = sudden = Voice = 0; }
    public void Reset() { a = b = c = peak = slow = loud = high = recent = sudden = Level = Voice = 0; energy = total = 0; count = 0; }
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
        float burst = all > 0.006f && all > 4 * recent ? 0.7f + 0.3f * MathF.Min(1, all / loud) : 0; sudden = burst > sudden ? burst : MathF.Max(0, sudden - 0.055f); recent += (all - recent) * 0.03f;
        float rest = MathF.Sqrt(MathF.Max(0, all * all - v * v)); high = MathF.Max(rest, high * 0.9985f); float tone = high < 0.004f ? 0 : MathF.Min(1, rest / high); Voice += (tone - Voice) * (tone > Voice ? 0.2f : 0.06f);
    }
}
