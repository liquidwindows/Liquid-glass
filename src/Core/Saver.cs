namespace LiquidWindows.Core;

/// Ecran de veille musical : quand l'ouvrir, et quand il doit se refermer.
public static class SaverRule {
    public static bool Opens(bool on, int minutes, double idleSeconds, bool song) => on && song && idleSeconds >= Math.Max(1, minutes) * 60;
    /// Sans musique : jamais pendant une video, ni quand une appli demande a Windows de garder l'ecran allume.
    public static bool Alone(bool wanted, bool film, bool screenAsked) => wanted && !film && !screenAsked;
}
/// Compare la derniere action de l'utilisateur a celle du debut. Un petit tremblement de la souris ou une touche de volume ne reveillent pas.
public sealed class SaverWatch(uint tick, int x, int y) {
    public const int Slack = 8; uint last = tick; int px = x, py = y;
    public bool Wakes(uint tick, int nx, int ny, bool mediaKey) {
        if (Math.Abs(nx - x) + Math.Abs(ny - y) > Slack) return true; if (tick == last) return false; last = tick;
        bool moved = nx != px || ny != py; (px, py) = (nx, ny); return !moved && !mediaKey; // une action sans mouvement : touche, clic ou molette
    }
}

/// La souris peut bouger et cliquer sur la bulle : seule une touche reveille. Sert quand Windows n'a pas donne le clavier a l'ecran de veille.
public sealed class KeyWatch(uint tick) {
    public const double Wait = 0.2, Calm = 1; uint last = tick; double due = double.MaxValue, mouseAt = double.MinValue;
    /// Un mouvement, un clic ou la molette vient d'arriver.
    public void Mouse(double now) { mouseAt = now; due = double.MaxValue; }
    public bool Wakes(uint tick, double now, bool mediaKey) {
        if (tick != last) { last = tick; if (mediaKey || now - mouseAt < Calm) due = double.MaxValue; else if (due == double.MaxValue) due = now + Wait; } // le clic peut arriver juste apres
        return now >= due;
    }
}

/// Alerte de batterie : une fois en passant sous le seuil, puis tous les 5 points perdus.
public sealed class BatteryGuard {
    const int Never = 1000; int told = Never; public bool Low { get; private set; }
    public bool Step(bool has, int level, bool charging, int limit) {
        if (!has || charging || level > limit + 2) told = Never; Low = has && !charging && level <= limit; if (!Low || told != Never && level > told - 5) return false; told = level; return true;
    }
}

/// Contour d'une pochette, parcouru dans le sens des aiguilles depuis le milieu du haut.
public static class RingPath {
    /// Point et direction vers l'exterieur, par rapport au centre ; `t` de 0 a 1.
    public static (float X, float Y, float Nx, float Ny) At(float w, float h, float radius, float t) {
        radius = Math.Clamp(radius, 0, MathF.Min(w, h) / 2); float a = w / 2 - radius, b = h / 2 - radius, arc = MathF.PI / 2 * radius, all = 4 * (a + b) + 4 * arc, s = (t - MathF.Floor(t)) * all;
        // Moitie droite, puis la gauche en miroir.
        bool left = s > all / 2; if (left) s = all - s; float x, y, nx, ny;
        if (s <= a) (x, y, nx, ny) = (s, -h / 2, 0, -1);
        else if ((s -= a) < arc) { float g = s / radius; (nx, ny) = (MathF.Sin(g), -MathF.Cos(g)); (x, y) = (a + radius * nx, -b + radius * ny); }
        else if ((s -= arc) <= 2 * b) (x, y, nx, ny) = (w / 2, -b + s, 1, 0);
        else if ((s -= 2 * b) < arc) { float g = s / radius; (nx, ny) = (MathF.Cos(g), MathF.Sin(g)); (x, y) = (a + radius * nx, b + radius * ny); }
        else (x, y, nx, ny) = (MathF.Max(0, a - (s - arc)), h / 2, 0, 1);
        return left ? (-x, y, -nx, ny) : (x, y, nx, ny);
    }
}

/// Particules du plein ecran : elles montent doucement, et chaque basse les pousse vers l'exterieur.
public sealed class Dust {
    public const int Max = 140; struct P { public float X, Y, Vx, Vy, Rise, Size, Phase, Glow; }
    readonly P[] all = new P[Max]; readonly Random dice; float before; double clock;
    public Dust(int seed = 7) { dice = new(seed); for (int i = 0; i < Max; i++) all[i] = new() { X = dice.NextSingle(), Y = dice.NextSingle(), Rise = 0.008f + 0.022f * dice.NextSingle(), Size = 0.35f + 0.65f * dice.NextSingle() * dice.NextSingle(), Phase = dice.NextSingle() * 6.28f, Glow = 0.35f + 0.65f * dice.NextSingle() }; }
    public static int Count(float amount) => Math.Clamp((int)(70 * amount), 0, Max);
    /// Place (de 0 a 1), taille et eclat (de 0 a 1).
    public (float X, float Y, float Size, float Glow) this[int i] { get { var p = all[i]; float fade = Math.Clamp(MathF.Min(p.Y, 1 - p.Y) * 9, 0, 1); return (p.X, p.Y, p.Size, p.Glow * fade * (0.75f + 0.25f * MathF.Sin((float)(clock * 1.3 % (2 * Math.PI)) + p.Phase))); } }
    public void Step(float dt, float beat) {
        clock = (clock + dt) % 10000; float hit = MathF.Max(0, beat - before); before = beat;
        for (int i = 0; i < Max; i++) {
            ref var p = ref all[i]; if (hit > 0.02f) { float dx = p.X - 0.5f, dy = p.Y - 0.5f, n = MathF.Sqrt(dx * dx + dy * dy) + 0.05f; p.Vx += dx / n * hit * 0.16f * p.Size; p.Vy += dy / n * hit * 0.16f * p.Size; }
            float calm = MathF.Exp(-dt * 2.2f); p.Vx *= calm; p.Vy *= calm; p.X += (p.Vx + 0.006f * MathF.Sin((float)(clock * 0.4 % (2 * Math.PI)) + p.Phase)) * dt; p.Y += (p.Vy - p.Rise * (1 + 1.5f * beat)) * dt;
            if (p.Y < 0) { p.Y += 1; p.X = dice.NextSingle(); } else if (p.Y > 1) p.Y -= 1; if (p.X < -0.02f) p.X += 1.04f; else if (p.X > 1.02f) p.X -= 1.04f;
        }
    }
}
