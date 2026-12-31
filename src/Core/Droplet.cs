using System.Drawing;

namespace LiquidWindows.Core;

/// Goutte antistress : posee sur la barre, on l'attrape, on l'etire et on la lance. Elle rebondit, puis revient se fondre.
public sealed class Droplet {
    public enum Mode { Home, Held, Flying, Back, Played }
    public Mode State { get; private set; } public PointF At { get; private set; } float vx, vy, calm, age; public float Speed => MathF.Sqrt(vx * vx + vy * vy); public int Bounces { get; private set; }
    const float Gravity = 1500, Keep = 0.72f, Patience = 1.2f, MaxAge = 12, MaxSpeed = 4200;
    public void Grab(PointF p) { if (State == Mode.Home) At = p; State = Mode.Held; vx = vy = 0; }
    public void Release() { if (State != Mode.Held) return; State = Mode.Flying; calm = age = 0; Bounces = 0; }
    public PointF Speeds => new(vx, vy);
    /// La mascotte joue avec : elle va ou on la pose. `Leave` : la partie est finie, elle rentre.
    public void Carry(PointF p) { State = Mode.Played; At = p; vx = vy = 0; } public void Leave() { if (State == Mode.Played) State = Mode.Back; }
    /// Un coup de patte pendant qu'on la tient : elle recule, puis revient sous la souris.
    public void Nudge(float dx, float dy) { if (State == Mode.Held) At = new(At.X + dx, At.Y + dy); }
    public void Reset(PointF home) { State = Mode.Home; At = home; vx = vy = 0; }
    /// `area` : la ou son centre peut aller. `scale` : pixels par unite.
    public void Step(float dt, PointF pointer, PointF home, RectangleF area, float scale) {
        if (State == Mode.Home) { At = home; return; } if (State == Mode.Played) return; dt = Math.Clamp(dt, 0, 0.05f); if (dt <= 0) return;
        if (State == Mode.Held) {
            float k = 1 - MathF.Exp(-22 * dt), nx = At.X + (pointer.X - At.X) * k, ny = At.Y + (pointer.Y - At.Y) * k, m = 1 - MathF.Exp(-14 * dt);
            vx += ((nx - At.X) / dt - vx) * m; vy += ((ny - At.Y) / dt - vy) * m; float s = Speed, max = MaxSpeed * scale; if (s > max) { vx *= max / s; vy *= max / s; } At = new(nx, ny); return;
        }
        if (State == Mode.Back) {
            float k = 1 - MathF.Exp(-9 * dt); At = new(At.X + (home.X - At.X) * k, At.Y + (home.Y - At.Y) * k); vx = vy = 0;
            if (MathF.Abs(At.X - home.X) + MathF.Abs(At.Y - home.Y) < 1.5f * scale) Reset(home); return;
        }
        // Petits pas : un lancer rapide ne traverse pas le bord.
        for (float left = dt; left > 0; left -= 1 / 240f) {
            float h = MathF.Min(left, 1 / 240f); vy += Gravity * scale * h; float x = At.X + vx * h, y = At.Y + vy * h;
            if (x < area.Left || x > area.Right) { x = Math.Clamp(x, area.Left, area.Right); vx = -vx * Keep; Bounces++; }
            if (y < area.Top) { y = area.Top; vy = -vy * Keep; Bounces++; }
            if (y > area.Bottom) { y = area.Bottom; if (vy > 90 * scale) Bounces++; vy = vy > 90 * scale ? -vy * Keep : 0; vx *= 1 - MathF.Min(1, 3 * h); }
            At = new(x, y);
        }
        age += dt; calm = Speed < 60 * scale ? calm + dt : 0; if (calm > Patience || age > MaxAge) State = Mode.Back;
    }
}
