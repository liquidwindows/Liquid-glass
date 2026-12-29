using System.Drawing;

namespace LiquidWindows.Core;

/// Chiffres traces d'un seul trait, avec le meme nombre de points : l'un peut fondre dans l'autre. Case de 1 sur 1,7.
public static class LiquidDigits {
    public const int Points = 48; public const float Tall = 1.7f; public const double Melt = 0.7;
    static IEnumerable<PointF> Arc(float cx, float cy, float rx, float ry, float from, float to) { for (int i = 0; i <= 40; i++) { float a = (from + (to - from) * i / 40) * MathF.PI / 180; yield return new(cx + rx * MathF.Cos(a), cy + ry * MathF.Sin(a)); } }
    static readonly PointF[][] shapes = [
        Even(Arc(0.5f, 0.85f, 0.5f, 0.85f, -90, 270)), Even([new(0.15f, 0.36f), new(0.58f, 0), new(0.58f, 1.7f)]), Even([.. Arc(0.5f, 0.48f, 0.47f, 0.48f, 190, 395), new(0.03f, 1.7f), new(1, 1.7f)]), Even([.. Arc(0.47f, 0.43f, 0.42f, 0.43f, 210, 450), .. Arc(0.47f, 1.27f, 0.48f, 0.43f, 270, 510)]),
        Even([new(0.74f, 1.7f), new(0.74f, 0), new(0, 1.2f), new(1, 1.2f)]), Even([new(0.92f, 0), new(0.2f, 0), new(0.12f, 0.76f), .. Arc(0.48f, 1.14f, 0.49f, 0.56f, 222, 510)]), Even([new(0.76f, 0), new(0.3f, 0.6f), .. Arc(0.5f, 1.2f, 0.48f, 0.5f, 200, 560)]), Even([new(0, 0), new(1, 0), new(0.36f, 1.7f)]),
        Even([.. Arc(0.5f, 0.42f, 0.4f, 0.42f, 90, 450), .. Arc(0.5f, 1.27f, 0.49f, 0.43f, 270, 630)]), Even(new[] { new PointF(0.24f, 1.7f), new(0.7f, 1.1f) }.Concat(Arc(0.5f, 0.5f, 0.48f, 0.5f, 20, 380)))];
    /// Points a egale distance le long du trait.
    static PointF[] Even(IEnumerable<PointF> path) {
        var p = path.ToArray(); var at = new float[p.Length]; for (int i = 1; i < p.Length; i++) at[i] = at[i - 1] + MathF.Sqrt((p[i].X - p[i - 1].X) * (p[i].X - p[i - 1].X) + (p[i].Y - p[i - 1].Y) * (p[i].Y - p[i - 1].Y));
        var r = new PointF[Points]; for (int i = 0, k = 1; i < Points; i++) { float d = at[^1] * i / (Points - 1); while (k < p.Length - 1 && at[k] < d) k++; float s = at[k] - at[k - 1], t = s <= 0 ? 0 : Math.Clamp((d - at[k - 1]) / s, 0, 1); r[i] = new(p[k - 1].X + (p[k].X - p[k - 1].X) * t, p[k - 1].Y + (p[k].Y - p[k - 1].Y) * t); } return r;
    }
    /// `t` : 0, l'ancien chiffre ; 1, le nouveau.
    public static PointF[] Between(int from, int to, float t) { t = Math.Clamp(t, 0, 1); t = t * t * (3 - 2 * t); var (a, b) = (shapes[from], shapes[to]); var r = new PointF[Points]; for (int i = 0; i < Points; i++) r[i] = new(a[i].X + (b[i].X - a[i].X) * t, a[i].Y + (b[i].Y - a[i].Y) * t); return r; }
}

/// Buee sur une vitre : on l'efface du doigt, des gouttes coulent, et elle revient lentement.
public sealed class Fog(int w, int h) {
    public int W => w; public int H => h; readonly float[] fog = Enumerable.Repeat(1f, w * h).ToArray(); readonly List<(float X, float Y, float V, float Left)> drips = new(); readonly Random random = new(7); public float this[int x, int y] => fog[y * w + x]; public int Drips => drips.Count;
    public void Wipe(float x0, float y0, float x1, float y1, float r) {
        float len = MathF.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0)); int n = Math.Max(1, (int)(len / MathF.Max(1, r * 0.3f))); for (int i = 0; i <= n; i++) Dab(x0 + (x1 - x0) * i / n, y0 + (y1 - y0) * i / n, r);
        if (drips.Count < 8 && len > 0 && random.NextDouble() < 0.05) drips.Add((x1, y1 + r * 0.6f, 8 + (float)random.NextDouble() * 14, 14 + (float)random.NextDouble() * 40));
    }
    void Dab(float cx, float cy, float r) { for (int y = Math.Max(0, (int)(cy - r)); y <= Math.Min(h - 1, (int)(cy + r)); y++) for (int x = Math.Max(0, (int)(cx - r)); x <= Math.Min(w - 1, (int)(cx + r)); x++) { float d = MathF.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / r; if (d < 1) fog[y * w + x] = MathF.Min(fog[y * w + x], Math.Clamp((d - 0.55f) / 0.45f, 0, 1)); } }
    public void Step(float dt, float back = 0.035f) {
        for (int i = drips.Count - 1; i >= 0; i--) { var d = drips[i]; float m = MathF.Min(d.V * dt, d.Left); Dab(d.X, d.Y + m, 1.7f); d.Y += m; d.Left -= m; if (d.Left <= 0 || d.Y > h) drips.RemoveAt(i); else drips[i] = d; }
        float k = back * dt; for (int i = 0; i < fog.Length; i++) if (fog[i] < 1) fog[i] = MathF.Min(1, fog[i] + k);
    }
    public void Reset() { Array.Fill(fog, 1f); drips.Clear(); }
}

/// Humeur de la mascotte, selon ce qui se passe.
public enum Mood { Awake, Asleep, Dance, Happy, Worried }
public static class PetMind {
    public static Mood Of(bool petted, bool lowBattery, float bass, double idle, int hour) => petted ? Mood.Happy : lowBattery ? Mood.Worried : bass > 0.12f ? Mood.Dance : idle > (hour is >= 23 or < 6 ? 6 : 25) ? Mood.Asleep : Mood.Awake;
}
