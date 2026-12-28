namespace LiquidWindows.Core;

/// Une vague par coup de basse : elle part du lecteur et s'eloigne en faiblissant. Distances en unites de la barre.
public sealed class BassWaves {
    public const int Max = 4; public const float Speed = 1050, Width = 64, Height = 6.5f;
    public readonly record struct Wave(float Front, float Lift);
    readonly List<(float Age, float Power)> all = new(); float last, since = 1;
    public int Beats { get; private set; } public bool Any => all.Count > 0;
    public void Clear() { all.Clear(); last = 0; since = 1; }
    /// Une vague de plus, sans attendre une basse.
    public void Emit(float power) { if (all.Count == Max) all.RemoveAt(0); all.Add((0, power)); }
    /// `length` : distance apres laquelle la vague a quitte la barre.
    public void Step(float dt, float level, float length, bool emit) {
        since += dt; for (int i = all.Count - 1; i >= 0; i--) { var w = all[i]; w.Age += dt; if (w.Age * Speed > length + 2.5f * Width) all.RemoveAt(i); else all[i] = w; }
        // Un coup : la force monte franchement. Une basse tenue ne relance pas de vague.
        if (level >= 0.45f && level - last > 0.12f && since > 0.17f) { Beats++; since = 0; if (emit) { if (all.Count == Max) all.RemoveAt(0); all.Add((0, level)); } }
        last = level;
    }
    /// La vague grandit en partant, puis faiblit.
    public Wave this[int i] { get { if (i >= all.Count) return default; var (age, power) = all[i]; return new(age * Speed, Height * power * MathF.Min(1, age / 0.06f) * MathF.Exp(-0.7f * age)); } }
    public float At(float distance) { float s = 0; for (int i = 0; i < all.Count; i++) { var w = this[i]; float d = (distance - w.Front) / Width; s += w.Lift * MathF.Exp(-d * d); } return s; }
}
