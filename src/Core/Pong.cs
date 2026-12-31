using System.Drawing;

namespace LiquidWindows.Core;

/// Pong dont la mascotte est la balle. La barre d'etat, a gauche, suit la souris ; la musique, a droite, joue toute seule. En pixels ; `s` : pixels par unite.
public sealed class Pong(int level, int to, float speed, float size) {
    public const float Edge = 26, Wide = 58, Radius = 26, Start = 640, Fastest = 1900, Pause = 0.9f, Farewell = 3.2f;
    public enum Touch { None, Paddle, Wall, Point }
    public PointF Ball { get; private set; } public PointF V { get; private set; } public float LeftY { get; private set; } public float RightY { get; private set; }
    public int You { get; private set; } public int Music { get; private set; } public bool Over => You >= to || Music >= to; public bool Won => You >= to; public int Rally { get; private set; } public int Best { get; private set; }
    /// Les adieux sont finis : on peut ranger le jeu.
    public bool Finished => Over && wait <= 0; public float Tall(float s) => 170 * size * s; /// La balle part d'ou etait la mascotte et glisse au centre avant le premier service.
    public PointF? From; float wait = Pause, aim, pace = 1; int turn = 1, serves; bool set; (Touch What, int X, int Y, float Speed) last;
    /// Dernier choc, une seule fois ; X et Y : le cote d'ou il vient.
    public (Touch What, int X, int Y, float Speed) TakeTouch() { var l = last; last = default; return l; }
    void Serve(float w, float h) { Ball = new(w / 2, h / 2); V = default; wait = Over ? Farewell : Pause; pace = 1; Rally = 0; }
    static float Toward(float v, float to, float by) => MathF.Abs(to - v) <= by ? to : v + MathF.Sign(to - v) * by;
    public void Step(float dt, float mouse, float w, float h, float s) {
        if (!set) { set = true; LeftY = RightY = h / 2; Serve(w, h); } dt = Math.Clamp(dt, 0, 0.05f); float half = Tall(s) / 2, r = Radius * s, lx = (Edge + Wide) * s, rx = w - lx;
        for (float left = dt; left > 1e-5f; left -= 1 / 240f) {
            float d = MathF.Min(left, 1 / 240f); LeftY += (Math.Clamp(mouse, half, h - half) - LeftY) * (1 - MathF.Exp(-28 * d));
            // La musique vise ou la balle va, plus ou moins bien ; elle se replace quand la balle repart.
            float reach = level switch { 0 => 430, 1 => 640, _ => 940 } * MathF.Max(0.8f, speed) * s, want = V.X > 0 ? Ball.Y + aim * half : h / 2; RightY = Math.Clamp(Toward(RightY, want, reach * (V.X > 0 ? 1 : 0.5f) * d), half, h - half);
            if (wait > 0) { wait -= d; if (From is { } f) { float k = Math.Clamp(1 - wait / Pause, 0, 1); k = k * k * (3 - 2 * k); Ball = new(f.X + (w / 2 - f.X) * k, f.Y + (h / 2 - f.Y) * k); if (wait <= 0) From = null; } if (wait <= 0 && !Over) { float a = (serves++ % 3 - 1) * 0.42f; V = new(turn * Start * speed * s, a * Start * speed * s); Aim(); } continue; } if (Over) return;
            float x = Ball.X + V.X * d, y = Ball.Y + V.Y * d, vx = V.X, vy = V.Y; if (y < r && vy < 0) { y = r; vy = -vy; last = (Touch.Wall, 0, 1, MathF.Abs(vy)); } if (y > h - r && vy > 0) { y = h - r; vy = -vy; last = (Touch.Wall, 0, -1, MathF.Abs(vy)); }
            bool l = vx < 0 && x - r <= lx && Ball.X - r > lx - 40 * s && MathF.Abs(y - LeftY) < half + r * 0.7f, g = vx > 0 && x + r >= rx && Ball.X + r < rx + 40 * s && MathF.Abs(y - RightY) < half + r * 0.7f;
            if (l || g) {
                float off = Math.Clamp((y - (l ? LeftY : RightY)) / (half + r * 0.7f), -1, 1); pace *= 1.06f; Rally++; Best = Math.Max(Best, Rally); float v = MathF.Min(Start * speed * pace, Fastest) * s, angle = off * 0.95f;
                last = (Touch.Paddle, l ? 1 : -1, 0, v); vx = (l ? 1 : -1) * v * MathF.Cos(angle); vy = v * MathF.Sin(angle); x = l ? lx + r : rx - r; Aim();
            }
            Ball = new(x, y); V = new(vx, vy); if (x < -r || x > w + r) { if (x < 0) Music++; else You++; last = (Touch.Point, x < 0 ? -1 : 1, 0, 0); turn = x < 0 ? -1 : 1; Serve(w, h); }
        }
    }
    int aims; /// Elle rate parfois : la visee change a chaque echange, plus large quand le jeu est facile.
    void Aim() { aims++; float n = MathF.Sin(aims * 12.9898f + You * 3.1f + Music * 7.7f) * 43758.547f; n = (n - MathF.Floor(n)) * 2 - 1; aim = n * (level switch { 0 => 1.35f, 1 => 1.12f, _ => 0.85f }); }
}
