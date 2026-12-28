using LiquidWindows.Core;
using LiquidWindows.Glass;

namespace LiquidWindows.Ui;

/// Place du lecteur a chaque image : sorti du bout de la barre, en route, ou cale dans un coin.
sealed class PlayerPose {
    public const float MiniWidth = 200, MiniHeight = 56, FullWidth = 316, Margin = 10;
    readonly Glide glide = new(); bool bounce, wasSpot; float y; float appear, size = 1, full = FullWidth; double hoverAt = -9;
    /// Detache de la barre. `Docked` : il va vers la barre, ou il y est.
    public bool Free { get; private set; } public bool Docked { get; private set; }
    /// Sortie du bout de la barre, 0 a 1, quand il n'est pas detache.
    public float Out { get; private set; }
    public GlassShape? Shape { get; private set; }
    /// 0 : pochette et titre ; 1 : avec les boutons.
    public float Size => Smooth(size); public float Opacity => Free ? 1 : Math.Clamp((Out - 0.55f) / 0.45f, 0, 1);
    /// Tenu par la souris. Une fois pose, il attend que la barre descende avant de la rejoindre a nouveau.
    public bool Held; bool parked;
    public void Drop() { Held = false; parked = true; glide.Place(glide.X); glide.Send(); bounce = false; }
    /// Prend le lecteur, meme s'il est encore accroche a la barre.
    public void Grab(GlassShape at, bool left, float width) { Held = true; if (!Free) { Free = true; appear = size = 1; full = at.W; } Docked = false; y = at.Y; glide.Place(left ? width - at.Right : at.X); }
    public bool Usable => Shape is not null && (Free ? appear > 0.9f : Out >= 0.95f);
    public bool Moving => Free && (!glide.Settled || appear < 1 || size is > 0 and < 1 || Held || glide.Squash > 0);
    public int Hits => glide.Hits; public float TakeHit() => glide.TakeHit();
    public void Reset() { Free = Docked = Held = parked = false; Out = appear = 0; Shape = null; size = 1; }
    static float Smooth(float t) => t * t * (3 - 2 * t); static float Mix(float a, float b, float t) => a + (b - a) * t;
    static float Go(float v, bool on, float dt, float up, float down) => Math.Clamp(v + (on ? dt / up : -dt / down), 0, 1);

    /// `dock` : place a cote de la barre ; `up` : barre demandee ; `ready` : barre en place ; `stay` : a le droit de rester dans le coin.
    public void Step(GlassShape? dockAt, GlassShape bar, SizeF area, float s, float dt, double now, bool up, bool ready, bool down, bool stay, bool track, Settings o, bool animate, PointF pointer) {
        if (dockAt is not { } dock) { Reset(); return; }
        if (!up) parked = false; bool alone = o.PlayerPlaced && (!o.PlayerJoin || parked || Held);
        if (!animate) dt = 1; bool left = o.PlayerLeft; float Inner(GlassShape g) => left ? area.Width - g.Right : g.X;
        if (!Free) {
            if (!up && stay && Out >= 0.95f) { Free = Docked = true; appear = size = 1; full = dock.W; glide.Place(Inner(dock)); }
            else if (stay && (down && !up || o.PlayerPlaced && !o.PlayerJoin)) { Free = true; Docked = false; appear = 0; full = FullWidth * s; size = o.PlayerMini ? 0 : 1; glide.Place(0); y = -1; }
            else { Out = Go(Out, up && ready && track, dt, 0.38f, 0.14f); Shape = Out > 0 ? Emerge(dock, bar, Out) : null; return; }
        }
        // Il ne doit plus rester : il rentre dans la barre s'il y est cale, sinon il redescend.
        if (!up && !stay && Docked) { Free = false; Out = 1; Shape = Emerge(dock, bar, 1); return; }
        bool toDock = up && (ready || Docked) && !alone, spot = !toDock && o.PlayerPlaced;
        if (y < 0) { Docked = toDock; wasSpot = spot; }
        else if (toDock != Docked || spot != wasSpot) { Docked = toDock; wasSpot = spot; glide.Send(); float wall0 = Inner(dock) - BarLayout.SideGap * s; bounce = o.PlayerBounce && !spot && (!Docked || glide.X > wall0); }
        bool visible = track && (stay || up && !alone || Held); appear = Go(appear, visible, dt, 0.3f, 0.2f); if (appear <= 0 && !visible) { Reset(); return; }
        if (!Docked && Shape is { } was && RectangleF.Inflate(new(was.X, was.Y, was.W, was.H), 6, 6).Contains(pointer)) hoverAt = now;
        size = Go(size, Docked || !o.PlayerMini || now - hoverAt < 0.5, dt, 0.22f, 0.22f);
        float aim = Docked ? dock.W : FullWidth * s; full = Docked && glide.Settled || !animate ? aim : full + (aim - full) * MathF.Min(1, dt * 12);
        float w = Mix(MiniWidth * s, full, Size), h = Mix(MiniHeight * s, dock.H, Size), corner = area.Width - Margin * s - w; var place = spot ? PlayerSpot.At(o.PlayerX, o.PlayerY, area, new(w, h), s) : default; if (spot) corner = left ? area.Width - place.X - w : place.X;
        float toY = spot ? place.Y : dock.Bottom - h;
        // Tenu, ou deja pose : il suit sa place sans ressort.
        if (Held || !animate || glide.Settled || y < 0) y = toY; else y += (toY - y) * MathF.Min(1, dt * 13); if (Held) glide.Place(corner);
        if (animate) glide.Step(dt, Docked ? Inner(dock) : corner, Docked ? Inner(dock) - BarLayout.SideGap * s : area.Width - w, bounce, s); else glide.Place(Docked ? Inner(dock) : corner);
        // Le choc l'aplatit contre l'obstacle.
        float q = o.PlayerBounce ? glide.Squash : 0, w2 = w * (1 - 0.12f * q), h2 = h * (1 + 0.07f * q), x = glide.X + (Docked ? 0 : w - w2), a = 1 - MathF.Pow(1 - appear, 3);
        float top = y + (h - h2) / 2 + (spot ? 0 : (1 - a) * (h + BarLayout.Gap * s + 8)); if (spot) { x += w2 * (1 - a) / 2; top += h2 * (1 - a) / 2; w2 *= a; h2 *= a; if (w2 < 2) { Shape = null; return; } }
        Shape = new(left ? area.Width - x - w2 : x, top, w2, h2, h2 / 2);
    }
    /// La goutte part de l'interieur du bout de la barre, glisse sur le cote et s'en detache.
    public static GlassShape Emerge(GlassShape to, GlassShape bar, float t) {
        float k = 1 - MathF.Pow(1 - t, 3), w = Mix(bar.H, to.W, k); bool right = to.X > bar.X;
        float x = right ? Mix(bar.Right - bar.H, to.X, k) : Mix(bar.X + bar.H, to.Right, k) - w; return to with { X = x, W = w, Y = bar.Y };
    }
}
