using System.Drawing;

namespace LiquidWindows.Core;

/// Corps mou de la mascotte. Il a du poids : lache, il tombe, rebondit et s'ecrase un peu. La tete, les oreilles et le ventre suivent en retard, chacun sur son ressort.
public sealed class PetBody {
    public enum Mode { Rest, Held, Air, Ball }
    /// Partie molle : elle garde son elan quand le corps bouge, puis revient en oscillant.
    struct Soft {
        public float X, Y, VX, VY;
        public void Step(float dx, float dy, float k, float c, float most, float h) {
            X = Math.Clamp(X - dx, -3 * most, 3 * most); Y = Math.Clamp(Y - dy, -3 * most, 3 * most);
            VX += (-k * X - c * VX) * h; VY += (-k * Y - c * VY) * h; X += VX * h; Y += VY * h;
        }
        public readonly bool Still(float s) => MathF.Abs(X) + MathF.Abs(Y) < 0.3f * s && MathF.Abs(VX) + MathF.Abs(VY) < 6 * s;
        /// Etire autant qu'on veut, il ne depasse jamais `most`.
        public readonly PointF Out(float most) => new(most * MathF.Tanh(X / most), most * MathF.Tanh(Y / most));
    }
    public const float Gravity = 3200, MaxFall = 3400, MaxThrow = 2200;
    /// Reglages : `Bounce`, de 0 a 1 ; `Jelly`, mollesse ; `Weight`, poids.
    public float Bounce = 0.65f, Jelly = 1, Weight = 1; float Soften => MathF.Max(0.02f, Jelly);
    /// Obstacles durs, en pixels : elle cogne dedans et repart. Le dessus, lui, est donne par `floor`.
    public RectangleF[] Solids = []; public const float Half = 15, High = 44; (int What, float Speed) wall = (-1, 0);
    /// Dernier obstacle cogne de cote ou par-dessous, une seule fois ; -1 : aucun.
    public (int What, float Speed) TakeWall() { var w = wall; wall = (-1, 0); return w; }
    void Collide(ref float x, ref float y, PointF was) {
        float hw = Half * scale, high = High * scale, back = 0.35f + 0.55f * Bounce;
        for (int i = 0; i < Solids.Length; i++) {
            var r = Solids[i]; float l = r.Left - hw, g = r.Right + hw; if (r.Width <= 0 || x <= l || x >= g || y <= r.Top + 2 * scale || y - high >= r.Bottom) continue;
            if (was.Y - high >= r.Bottom - 1 && vy < 0) { wall = (i, -vy / scale); Bump(0, 1, -vy); y = r.Bottom + high; vy *= -back; continue; } // par-dessous
            bool fromLeft = was.X <= l + 1, fromRight = was.X >= g - 1; if (!fromLeft && !fromRight) { if (x < r.Left) fromLeft = true; else if (x > r.Right) fromRight = true; else continue; } // un coin la repousse ; lachee dedans, elle en sort par le haut
            x = fromLeft ? l : g; if (fromLeft ? vx <= 0 : vx >= 0) continue; float v = MathF.Abs(vx); wall = (i, v / scale); Bump(fromLeft ? -1 : 1, 0, v); vx *= -back;
        }
    }
    const float HeadMost = 9, BellyMost = 16, EarMost = 7;
    Soft head, belly, ears; float vx, vy, squash, squashV, grip, impact, scale = 1; int bounces; bool landed, placed;
    public Mode State { get; private set; } public PointF At { get; private set; } public float Speed => MathF.Sqrt(vx * vx + vy * vy);
    /// Decalages en pixels ; `Squash` : etire au-dessus de 0, ecrase en dessous ; `Grip` : 1 quand on la tient.
    public PointF Head => head.Out(HeadMost * scale * Soften); public PointF Belly => belly.Out(BellyMost * scale * Soften); public PointF Ears => ears.Out(EarMost * scale * Soften); public float Squash => Math.Clamp(squash * Jelly, -0.5f, 0.42f); public float Grip => grip;
    public bool Moving => State != Mode.Rest || grip > 0.01f || head.X != 0 || head.Y != 0 || belly.X != 0 || belly.Y != 0 || ears.X != 0 || ears.Y != 0 || squash != 0;
    public void Place(PointF p) { At = p; State = Mode.Rest; vx = vy = squash = squashV = grip = impact = 0; wall = (-1, 0); head = belly = ears = default; bounces = 0; landed = false; placed = true; }
    public void Grab() { State = Mode.Held; vx = vy = 0; landed = false; Poke(0.6f); }
    /// Lachee : elle garde son elan.
    public void Release() { if (State != Mode.Held) return; State = Mode.Air; bounces = 0; float s = Speed, max = MaxThrow * scale; if (s > max) { vx *= max / s; vy *= max / s; } }
    public void Jump(float speed) { if (State != Mode.Rest) return; State = Mode.Air; vx = 0; vy = -speed * scale; bounces = 99; squashV += speed / 90; }
    /// Au pong, elle va exactement ou va la balle.
    public void Ride() { Crouch = 0; State = Mode.Ball; vx = vy = 0; landed = false; }
    /// Fin du jeu : elle retombe d'ou elle est.
    public void Drop() { if (State != Mode.Ball) return; State = Mode.Air; vx = vy = Crouch = 0; bounces = 99; }
    /// Tassee, prete a bondir ; sert quand elle joue.
    public float Crouch;
    /// Choc venu de cote ou du dessus : elle s'ecrase dans ce sens.
    public void Bump(int x, int y, float speed) { float v = MathF.Min(speed / scale / 130, 11); squashV += x != 0 ? v : -v; head.VX -= x * speed * 0.12f; head.VY -= y * speed * 0.12f; ears.VX -= x * speed * 0.08f; }
    /// Un temps de la musique : la tete part vers le bas, un peu d'un cote puis de l'autre.
    public void Nod(float power) { side = -side; head.VY += 300 * power * scale; head.VX += 130 * side * power * scale; ears.VY -= 120 * power * scale; } int side = 1;
    public void Poke(float power) { squashV -= 4 * power; head.VY += 90 * power * scale; }
    /// Vrai une seule fois, quand elle s'est posee pour de bon.
    public bool TakeLanding() { bool l = landed; landed = false; return l; }
    /// Vitesse du dernier choc avec le sol, en unites par seconde ; une seule fois.
    public float TakeImpact() { float i = impact; impact = 0; return i; }
    void Hit(float speed) { float v = speed / scale; impact = MathF.Max(impact, v); squashV -= MathF.Min(v / 120, 15); head.VY += speed * 0.10f; ears.VY += speed * 0.08f; }
    /// `goal` : ses pieds, tenue ou posee (seul X compte alors) ; `floor` : le sol sous elle ; `left`, `right` : les bords de l'ecran.
    public void Step(float dt, PointF goal, float floor, float left, float right, float s) {
        scale = s; if (!placed) Place(new(goal.X, floor)); dt = Math.Clamp(dt, 0, 0.05f);
        for (float rest = dt; rest > 1e-5f; rest -= 1 / 240f) {
            float h = MathF.Min(rest, 1 / 240f); var was = At; float x = At.X, y = At.Y;
            if (State == Mode.Held) { vx += ((goal.X - x) * 620 - vx * 28) * h; vy += ((goal.Y - y) * 620 - vy * 28) * h; x += vx * h; y += vy * h; }
            else if (State == Mode.Ball) { x += (goal.X - x) * (h / rest); y += (goal.Y - y) * (h / rest); }
            else if (State == Mode.Air) {
                if (y > floor + 6 * s) { State = Mode.Rest; vx = vy = 0; landed = true; } // lachee plus bas que le sol : elle remonte dessus
                else {
                    vy = MathF.Min(vy + Gravity * Weight * s * h, MaxFall * s); x += vx * h; y += vy * h;
                    if (x < left || x > right) { x = Math.Clamp(x, left, right); head.VX += vx * 0.3f; vx *= -0.45f; } Collide(ref x, ref y, was);
                    if (y >= floor && vy >= 0) { y = floor; Hit(vy); if (Bounce > 0.02f && vy > (520 - 300 * Bounce) * s && bounces < 2 + (int)(12 * Bounce)) { vy *= -0.88f * Bounce; vx *= 0.8f; bounces++; } else { head.VX += vx * 0.6f; vx = vy = 0; State = Mode.Rest; landed = true; } }
                }
            } else {
                float dx = goal.X - x, dy = floor - y; x = MathF.Abs(dx) < 3 * s ? goal.X : x + dx * (1 - MathF.Exp(-11 * h));
                if (dy > 8 * s) { State = Mode.Air; vx = vy = 0; bounces = 0; } else y = dy < -14 * s ? y + dy * (1 - MathF.Exp(-20 * h)) : floor;
            }
            At = new(x, y); float mx = x - was.X, my = y - was.Y; if (MathF.Abs(mx) + MathF.Abs(my) > 60 * s) mx = my = 0; // changement d'ecran : pas un mouvement
            grip += ((State == Mode.Held ? 1 : 0) - grip) * (1 - MathF.Exp(-14 * h)); float hw = 1 - 0.85f * grip, bw = 0.15f + 0.85f * grip;
            head.Step(mx * hw, my * hw, 420, 11, HeadMost * s, h); belly.Step(mx * bw, my * bw, 170, 6, BellyMost * s, h); ears.Step(mx, my, 300, 7, EarMost * s, h);
            float want = State == Mode.Held ? 0.10f : State == Mode.Air ? MathF.Min(0.26f, MathF.Abs(vy) / (7000 * s)) : State == Mode.Ball ? -Crouch : 0; squashV += ((want - squash) * 380 - squashV * 9) * h; squash += squashV * h;
        }
        if (State == Mode.Rest && grip < 0.02f && MathF.Abs(squash) < 0.006f && MathF.Abs(squashV) < 0.1f && head.Still(s) && belly.Still(s) && ears.Still(s)) { squash = squashV = grip = 0; head = belly = ears = default; }
    }
}
