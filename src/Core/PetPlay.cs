namespace LiquidWindows.Core;

/// Une mascotte joue a la balle, chacune a sa facon : le chat guette, bondit et tape de la patte ; le lapin jongle avec la tete ; l'ours marche sur un gros ballon, et en tombe.
/// En unites : X vaut 0 chez elle, les hauteurs partent du sol. Elle ne sort jamais de `lo`..`hi`.
public sealed class PetPlay {
    public enum Act { Wait, Stalk, Leap, Chase, Bat, Back, Juggle, Walk, Mount, Roll, Fall, Sit, Home, Tease, Catch, Fetch }
    readonly string pet; readonly float lo, hi, length, pace; readonly Random dice; float t, all, fromX, fromY, toX, span, bvx, bvy, thump, nextTurn, drive; int count; bool struck, free = true; int way = 1;
    public Act Now { get; private set; } public float X { get; private set; } public float Y { get; private set; } public float BallX { get; private set; } public float BallY { get; private set; } public float Radius { get; private set; }
    /// `Turn` : angle de la balle ; `Size` : 1, puis 0 quand elle s'en va ; `Paw` : patte tendue vers la balle ; `Crouch` : tassee ; `Face` : vers ou elle regarde, de -1 a 1.
    public float Turn { get; private set; } public float Size { get; private set; } public float Paw { get; private set; } public float Crouch { get; private set; } public float Face { get; private set; } = 1; public bool Done { get; private set; }
    const float Pull = 900, Float = 620; float Nose => 52 + Radius;
    public PetPlay(string pet, float lo, float hi, float length, float pace = 1, int seed = 1) {
        this.pet = pet; this.lo = MathF.Min(lo, 0); this.hi = MathF.Max(hi, 0); this.length = length; this.pace = Math.Clamp(pace, 0.3f, 3); dice = new(seed); Radius = pet switch { "ours" => 19, "lapin" => 9, _ => 9.5f };
        way = this.hi >= -this.lo ? 1 : -1; BallX = Keep(way * (pet == "ours" ? 90 : 62)); BallY = 190; Face = way; if (pet == "lapin") Send(Keep(way * 40), 0); else Go(Act.Wait);
    }
    // --- Avec la balle de l'utilisateur ------------------------------------------------------
    float lost, hopAt = -1, hopHigh, hopLong, rest; bool falling; (float X, float Y) tap; int side = 1;
    /// Il la tient (ou elle vole, hors de portee) : la mascotte la suit et essaie de l'attraper.
    public void Hold(float x, float y, float radius) { if (Done) return; Radius = radius; (BallX, BallY) = (x, y); free = false; bool near = Near(); if (Now != Act.Home || near) Size = 1; if (Now != Act.Tease && (Now != Act.Home || near)) { bool up = Y > 0; Go(Act.Tease); lost = 0; hopAt = -1; rest = 0.15f; falling = up; } all = 0; }
    bool Near() => MathF.Abs(BallX - X) < 160 && BallY is < 240 and > -40 && BallX > lo - 60 && BallX < hi + 60;
    /// Lachee a portee, elle devient la balle du jeu.
    public bool Reaches(float x, float y, float radius) => x >= MathF.Min(lo + radius, 0) - 30 && x <= MathF.Max(hi - radius, 0) + 30 && y >= radius - 3 && y < 330 && MathF.Abs(x - X) < 230;
    public void Take(float x, float y, float vx, float vy, float radius) { Radius = radius; (BallX, BallY) = (x, y); Size = 1; all = 0; Kick(Math.Clamp(vx, -900, 900), Math.Clamp(vy, -900, 700)); falling = Y > 0; Go(Act.Catch); }
    /// Plus de balle : elle rentre.
    public void Lose() { if (Now == Act.Home) return; falling = Y > 0; free = false; Go(Act.Home); }
    /// Coup donne a la balle tenue, une seule fois.
    public (float X, float Y) TakeTap() { var v = tap; tap = default; return v; }
    bool Land(float h) { if (!falling) return true; Y = MathF.Max(0, Y - 420 * h); if (Y > 0) return false; falling = false; return true; }
    /// Chacun l'attrape a sa facon : le chat saute et donne des coups de patte, le lapin fait des bonds sans arret, l'ours se dresse et tend les pattes.
    void Tease(float h, ref float crouch, ref float paw) {
        lost = Near() ? 0 : lost + h; if (lost > 1.2f) { Lose(); return; } if (!Land(h)) return; float dx = BallX - X; bool low = BallY < (pet == "lapin" ? 44 : 54);
        if (hopAt >= 0) {
            float was = hopAt; hopAt += h; float k = MathF.Min(1, hopAt / hopLong); Y = 4 * hopHigh * k * (1 - k); if (was < hopLong / 2 && hopAt >= hopLong / 2) Tap(0, 1); if (pet != "lapin") paw = MathF.Sin(MathF.PI * k); X = Keep(X + Math.Clamp(dx, -1, 1) * 40 * h); if (k >= 1) { Y = 0; hopAt = -1; rest = pet switch { "lapin" => 0.06f, "ours" => 0.9f, _ => 0.45f }; } return;
        }
        rest -= h; float gap = low ? Radius + 11 : 9; bool here = MathF.Abs(dx) <= gap + 4; if (!here) Walk(Keep(BallX - MathF.Sign(dx) * gap), pet switch { "ours" => 115, "lapin" => 200, _ => 220 }, pet == "ours" ? 9 : 14, pet switch { "lapin" => 12, "ours" => 3, _ => 6 }, h); else Sink(h);
        if (!here) return; if (pet == "ours" && !low) { crouch = -0.20f; paw = 0.55f + 0.35f * MathF.Sin(t * 7); }
        if (low && pet != "lapin") { float beat = t * (pet == "ours" ? 5 : 9), now = MathF.Sin(beat); paw = MathF.Max(0, now); if (now > 0.95f && !struck) { struck = true; Tap(MathF.Sign(dx), 0.3f); } else if (now < 0) struck = false; return; }
        if (pet == "chat" && rest < 0.22f) crouch = 0.22f; if (rest > 0 || Y > 0) return;
        float top = pet switch { "lapin" => 60, "ours" => 56, _ => 44 }, most = pet switch { "lapin" => 80, "ours" => 20, _ => 100 }; hopHigh = Math.Clamp(BallY - top, pet == "lapin" ? 10 : 6, most); hopLong = 0.26f + 0.034f * MathF.Sqrt(hopHigh); hopAt = 0;
    }
    /// Un coup ne compte que si elle la touche vraiment.
    void Tap(float x, float y) { float top = Y + (pet == "lapin" ? 60 : 44); if (MathF.Abs(BallX - X) > 34 || BallY - Radius > top + 14 || BallY + Radius < Y - 6) return; side = -side; tap = (x != 0 ? x * 11 : side * 5, y * 13); }

    /// Force du dernier choc avec le sol, une seule fois.
    public float TakeThump() { float v = thump; thump = 0; return v; }
    float Rand(float a, float b) => a + (b - a) * dice.NextSingle(); float Keep(float x, float edge = 14) => Math.Clamp(x, MathF.Min(lo + edge, 0), MathF.Max(hi - edge, 0));
    void Go(Act a) { Now = a; t = 0; fromX = X; fromY = Y; struck = false; }
    /// Vers le large quand un bord est proche, sinon devant elle.
    int Away() { float mid = (lo + hi) / 2, room = (hi - lo) * 0.22f; return X > mid + room ? -1 : X < mid - room ? 1 : Face < 0 ? -1 : 1; }
    void Kick(float vx, float vy) { bvx = vx; bvy = vy; free = true; }
    static float Ease(float k) => k * k * (3 - 2 * k);
    bool Walk(float to, float speed, float step, float lift, float h) { float d = to - X, by = speed * h; X = MathF.Abs(d) <= by ? to : X + MathF.Sign(d) * by; if (MathF.Abs(d) > by) { Y = MathF.Abs(MathF.Sin(t * step)) * lift; return false; } Sink(h); return Y <= 0; }
    void Sink(float h) => Y = MathF.Max(0, Y - 170 * h);

    public void Step(float dt) {
        if (Done) return; for (float left = Math.Clamp(dt, 0, 0.05f) * pace; left > 1e-5f; left -= 1 / 240f) {
            float h = MathF.Min(left, 1 / 240f); t += h; all += h; float crouch = 0, paw = 0; if (all > length && Now is not (Act.Home or Act.Leap or Act.Mount or Act.Fall or Act.Juggle or Act.Roll or Act.Tease or Act.Catch)) Leave();
            switch (Now) {
                case Act.Wait: if (t > 0.8f) Go(pet == "ours" ? Act.Walk : Act.Stalk); break;
                // --- Chat ---
                case Act.Stalk: crouch = 0.30f * MathF.Min(1, t * 5); X = Keep(fromX + (t > 0.45f ? 1.7f * MathF.Sin((t - 0.45f) * 30) : 0)); if (t > 1.05f) { Go(Act.Leap); toX = Keep(Math.Clamp(BallX - Face * 8, X - 120, X + 120)); span = 0.34f + MathF.Abs(toX - X) / 700; } break;
                case Act.Leap: { float k = MathF.Min(1, t / span); X = fromX + (toX - fromX) * k; Y = 4 * 36 * k * (1 - k); if (k >= 1) { Y = 0; thump = 380; if (MathF.Abs(BallX - X) < 34) { int d = Away(); Kick(d * Rand(190, 330), Rand(150, 270)); } Go(Act.Chase); } break; }
                case Act.Chase: if (MathF.Abs(BallX - X) > 21) Walk(Keep(BallX - MathF.Sign(BallX - X) * 18), 215, 15, 6, h); else Sink(h); if (t > 0.25f && MathF.Abs(BallX - X) < 26 && BallY < Radius + 16 && MathF.Abs(bvx) < 130) { count = dice.Next(2, 5); Go(Act.Bat); } else if (t > 5) Go(Act.Stalk); break;
                case Act.Bat: { float k = t / 0.36f; paw = MathF.Sin(MathF.PI * MathF.Min(1, k)); if (!struck && k > 0.45f) { struck = true; if (MathF.Abs(BallX - X) < 40) Kick(Away() * Rand(45, 85), Rand(90, 150)); } if (k >= 1) { if (--count > 0 && MathF.Abs(BallX - X) < 46) Go(Act.Bat); else Go(Act.Back); } else if (MathF.Abs(BallX - X) > 22) Walk(Keep(BallX - MathF.Sign(BallX - X) * 18), 90, 15, 2, h); else Sink(h); break; }
                case Act.Back: if (Walk(Keep(BallX + (BallX > (lo + hi) / 2 ? -80 : 80)), 130, 13, 4, h) || t > 1.6f) { Y = 0; Go(Act.Stalk); } break;
                // --- Lapin ---
                case Act.Juggle: {
                    float k = MathF.Min(1, t / span), run = MathF.Min(1, k / 0.88f), far = MathF.Abs(toX - fromX), hops = MathF.Max(1, MathF.Round(far / 42)), hop = far < 5 ? 0 : MathF.Abs(MathF.Sin(MathF.PI * hops * run)) * MathF.Min(20, 6 + far * 0.16f); // des bonds, plus hauts quand c'est loin
                    X = fromX + (toX - fromX) * (far < 60 ? Ease(run) : run); float pop = 7 * MathF.Max(MathF.Max(0, 1 - t / 0.10f) * MathF.Min(1, fromY / 7), MathF.Max(0, (k - 0.92f) / 0.08f)); Y = MathF.Max(hop, pop); crouch = k is > 0.80f and < 0.93f ? 0.16f : 0;
                    if (k >= 1) { BallX = toX; BallY = Nose; Y = 7; count++; if (all > length) { Kick(Away() * 210, 190); Leave(); break; } bool big = count % 5 == 0; Send(Keep(X + (big ? Away() * Rand(110, 190) : Rand(-34, 34))), big ? 440 : Rand(230, 310)); } break; }
                // --- Ours ---
                case Act.Walk: if (Walk(Keep(BallX - MathF.Sign(BallX - X) * (Radius + 13)), 100, 9, 3, h) && MathF.Abs(bvx) < 40 && BallY < Radius + 2 || t > 7) { Y = 0; bvx = bvy = 0; Go(Act.Mount); } break;
                case Act.Mount: { float k = MathF.Min(1, t / 0.46f); crouch = k < 0.12f ? 0.25f : 0; X = fromX + (BallX - fromX) * Ease(k); Y = 2 * Radius * k + 4 * 26 * k * (1 - k); bvx = 0; if (k >= 1) { Go(Act.Roll); way = Away(); drive = 0; nextTurn = Rand(1.2f, 2.2f); free = false; } break; }
                case Act.Roll: {
                    if (t > nextTurn || BallX > hi - 46 && way > 0 || BallX < lo + 46 && way < 0) { way = BallX > hi - 46 ? -1 : BallX < lo + 46 ? 1 : -way; nextTurn = t + Rand(1.1f, 2.1f); }
                    drive += (way * 92 - drive) * (1 - MathF.Exp(-2.6f * h)); BallX = Keep(BallX + drive * h, Radius); BallY = Radius; Turn += drive * h / Radius; float shaky = MathF.Min(9, 1.2f + t * 1.05f); X = Keep(BallX + shaky * MathF.Sin(t * 5.2f), 0); Y = 2 * Radius - MathF.Pow((X - BallX) / Radius, 2) * Radius * 0.5f + MathF.Abs(MathF.Sin(t * 10)) * 1.6f;
                    if (t > 7 || all > length) { int side = Away() * (MathF.Abs(X - (lo + hi) / 2) < 30 ? MathF.Sign(-drive) | 1 : 1); Go(Act.Fall); toX = Keep(X + side * 52); Kick(-side * 200, 60); } break; }
                case Act.Fall: { float k = MathF.Min(1, t / 0.44f); X = fromX + (toX - fromX) * k; Y = fromY * (1 - k * k) + 4 * 13 * k * (1 - k); if (k >= 1) { Y = 0; thump = 1050; Go(Act.Sit); } break; }
                case Act.Sit: crouch = 0.26f * MathF.Max(0, 1 - t / 1.0f); if (t > 1.1f) Go(Act.Walk); break;
                // --- Avec la balle de l'utilisateur ---
                case Act.Tease: Tease(h, ref crouch, ref paw); break;
                case Act.Catch: if (Land(h)) Go(pet switch { "lapin" => Act.Fetch, "ours" => Act.Walk, _ => Act.Chase }); break;
                case Act.Fetch: if (Walk(Keep(BallX), 200, 12, 14, h) && BallY < Radius + 14 || MathF.Abs(BallX - X) < 14 && BallY < Radius + 14 && Y < 4 || t > 7) { count = 1; Send(Keep(X + Rand(-24, 24)), 440); } break;
                case Act.Home: { if (!Land(h)) break; bool there = Walk(0, pet == "ours" ? 100 : 170, pet == "ours" ? 9 : 12, pet == "lapin" ? 14 : 4, h); Size = MathF.Max(0, Size - h * 2.2f); if (there && Size <= 0) { Y = 0; Done = true; return; } break; }
            }
            if (Now != Act.Home) Size = MathF.Min(1, Size + h * 5); Crouch += (crouch - Crouch) * (1 - MathF.Exp(-16 * h)); Paw = paw; float look = Now == Act.Home ? -X : BallX - X; if (MathF.Abs(look) > 5 && Now != Act.Roll) Face += (MathF.Sign(look) - Face) * (1 - MathF.Exp(-14 * h)); else if (Now == Act.Roll) Face += (way - Face) * (1 - MathF.Exp(-6 * h));
            if (Now == Act.Juggle) { BallX += bvx * h; BallY += bvy * h - Float * h * h / 2; bvy -= Float * h; Turn += bvx * h / Radius; } else if (free) Loose(h);
        }
    }
    void Leave() { Y = Now is Act.Juggle ? 0 : Y; if (Now != Act.Juggle) Kick(Away() * 120, 120); Go(Act.Home); }
    /// Le lapin l'envoie : elle retombera sur son nez en `to`, et il y court.
    void Send(float to, float up) { Go(Act.Juggle); toX = to; bvy = up; span = (up + MathF.Sqrt(up * up + 2 * Float * MathF.Max(BallY - Nose, -up * up / (2 * Float)))) / Float; bvx = (to - BallX) / span; }
    void Loose(float h) {
        bvy -= Pull * h; BallX += bvx * h; BallY += bvy * h; Turn += bvx * h / Radius;
        if (BallY <= Radius) { BallY = Radius; bvy = bvy < -60 ? -bvy * 0.58f : 0; bvx *= MathF.Exp(-1.5f * h); }
        float l = MathF.Min(lo + Radius, 0), r = MathF.Max(hi - Radius, 0); if (BallX < l) { BallX = MathF.Min(l, BallX + 500 * h); if (bvx < 0) bvx *= -0.7f; } else if (BallX > r) { BallX = MathF.Max(r, BallX - 500 * h); if (bvx > 0) bvx *= -0.7f; } // lachee un peu dehors, elle rentre en douceur
    }
}
/// Quand la mascotte se met a jouer : apres un moment sans toucher au PC, puis de temps en temps, et plus du tout apres une longue absence.
public static class PlayRule {
    public const double Enough = 1800; public static readonly int[] Delays = [30, 60, 120, 300, 600], Lengths = [15, 25, 40, 60];
    /// `last` : absence, en secondes, a la fin du jeu d'avant ; negatif : elle n'a pas encore joue.
    public static bool Starts(bool on, int after, double idle, double last) => on && idle < Enough + after && idle >= (last < 0 ? after : last + Math.Max(60, after));
    public static int Next(int[] all, int now) { foreach (int v in all) if (v > now) return v; return all[0]; }
}
