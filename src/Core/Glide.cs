namespace LiquidWindows.Core;

/// Deplacement horizontal du lecteur : un ressort, et un mur juste apres l'arrivee contre lequel il se cogne.
public sealed class Glide {
    public float X { get; private set; } public float V { get; private set; }
    /// 0 : forme normale ; 1 : tres aplati par le choc.
    public float Squash { get; private set; }
    public bool Settled { get; private set; } = true; bool touched, kick; float hit; public int Hits { get; private set; }
    public void Place(float x) { X = x; V = Squash = hit = 0; Settled = true; }
    /// La destination change : on repart.
    public void Send() { Settled = false; touched = false; kick = true; }
    /// Vitesse du dernier choc, remise a zero apres lecture.
    public float TakeHit() { float h = hit; hit = 0; return h; }
    public void Step(float dt, float target, float wall, bool bounce, float unit = 1) {
        Squash *= MathF.Exp(-9 * dt); if (Squash < 0.01f) Squash = 0;
        if (Settled) { X = target; V = 0; return; }
        const float h = 1 / 240f; int side = Math.Sign(wall - target);
        // Elan de depart : le choc se voit meme sur un court trajet.
        if (kick) { kick = false; if (bounce && MathF.Abs(target - X) > 60 * unit) V += Math.Sign(target - X) * 1300 * unit; }
        for (float t = 0; t < dt; t += h) {
            float k = bounce ? 150 : 260, damp = 2 * MathF.Sqrt(k) * (!bounce ? 1 : touched ? 0.3f : 0.12f);
            V += (-k * (X - target) - damp * V) * h; X += V * h;
            if (!bounce || side == 0 || (X - wall) * side < 0) continue;
            X = wall; if (V * side <= 0) continue;
            if (MathF.Abs(V) > 60 * unit) { hit = V; Hits++; Squash = MathF.Max(Squash, MathF.Min(1, MathF.Abs(V) / (2600 * unit))); }
            V *= -0.6f; touched = true;
        }
        if (MathF.Abs(X - target) < 0.5f * unit && MathF.Abs(V) < 14 * unit) { X = target; V = 0; Settled = true; }
    }
}

/// Un titre trop long fait un tour complet, puis s'arrete au debut.
public static class Marquee {
    public const float Wait = 1.2f, Speed = 42, Gap = 36;
    public static float Offset(double t, float text, float box, float unit, out bool running) {
        running = false; if (text <= box || t < 0) return 0; float s = (float)(t - Wait) * Speed * unit;
        running = s < text + Gap * unit; return running ? MathF.Max(0, s) : 0;
    }
}

public static class Timeline {
    public static double At(double position, double elapsed, bool playing, double duration) => Math.Clamp(position + (playing ? Math.Max(0, elapsed) : 0), 0, Math.Max(0, duration));
    public static string Text(double s) => $"{(int)s / 60}:{(int)s % 60:00}";
}
