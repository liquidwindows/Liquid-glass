using LiquidWindows.Core;
using LiquidWindows.Glass;
using Vortice.Direct2D1;
using Color4 = LiquidWindows.Ui.Ink;

namespace LiquidWindows.Ui;

/// Compagnons et effets ajoutes pour la 2.0 : goutte antistress, mascotte en verre, buee et fenetres aspirees.
sealed partial class BarUi {
    // --- Goutte antistress ------------------------------------------------------------
    readonly Droplet drop = new(); bool holdingDrop, dropHigh; float dropOut; int bounced; GlassShape dropShape; bool DropAway => drop.State != Droplet.Mode.Home; const float DropRadius = 13;
    public Droplet DropNow => drop; public GlassShape DropShape => dropShape; PointF DropHome => new(layout.Bar.X + layout.Bar.H * 0.75f, layout.Bar.Y + 1 * S - Lift(layout.Bar.X + layout.Bar.H * 0.75f) + (lastE > 0.9f ? 0 : 140 * S));
    void StepDrop(Scene scene, float dt, PointF p, bool ready) {
        float r = DropRadius * S; dropOut = Slide(dropOut, ready && settings.Drop && !quiet && panel is null, st.AnimSeconds <= 0 ? 1 : dt); if (quiet || !settings.Drop && !holdingDrop) drop.Reset(DropHome);
        drop.Step(dt, p, DropHome, new(r, r, st.Win.Bounds.Width - 2 * r, st.Win.Bounds.Height - 2 * r), S);
        if (drop.State == Droplet.Mode.Flying) { if (drop.Bounces > bounced) { Award("rebond", drop.Bounces - bounced); bounced = drop.Bounces; } if (!dropHigh && drop.At.Y <= r + 1) { dropHigh = true; Award("haut"); } }
        float k = DropAway ? 1 : Fade(dropOut) * 0.82f; if (k <= 0.02f) { dropShape = default; return; } float stretch = DropAway ? MathF.Min(0.28f, drop.Speed / (9000 * S)) : 0; r *= k * (1 + stretch * 0.4f);
        dropShape = new(drop.At.X - r, drop.At.Y - r, 2 * r, 2 * r, r) { Melt = (play is not null && playDrop ? 5 : drop.State == Droplet.Mode.Held ? 46 : 18) * S }; scene.Shapes.Add(dropShape);
    }

    // --- Mascotte -------------------------------------------------------------------------
    /// Faite du meme verre que la barre : un corps, une tete et deux oreilles, que l'encre complete.
    float petOut, petNap, petBlink, petStir = 1; double petHappy = -9, petStrokeAt, petBeat; PointF petLast; RectangleF petHead; Mood mood; public Mood PetMood => mood; public RectangleF PetHead => petHead;
    static readonly (string Id, string Name)[] Pets = [("chat", "Chat"), ("lapin", "Lapin"), ("ours", "Ours"), ("aucun", "Aucun")]; static readonly (string Id, string Name)[] Wears = [("", "Rien"), ("noeud", "Nœud papillon"), ("lunettes", "Lunettes"), ("casque", "Casque"), ("couronne", "Couronne")]; static readonly (string Id, string Name)[] Matters = [("verre", "Verre"), ("metal", "Métal liquide"), ("bulle", "Bulle de savon")];
    /// Une autre forme passe a sa place : elle s'efface.
    bool Near(GlassShape s) { var f = body.At; return s.W > 0 && s.Bottom > f.Y - 60 * S && s.Y < f.Y + 4 * S && s.X < f.X + 34 * S && s.Right > f.X - 34 * S; }
    /// On la prend a la souris : `pressPet` au clic, `holdingPet` des qu'elle bouge, `petThrown` tant qu'elle n'est pas retombee.
    readonly PetBody body = new(); bool pressPet, holdingPet, petThrown; PointF petPressAt, petOff; RectangleF petFace; public bool HoldingPet => holdingPet; public PetBody PetBody => body; public GlassShape? PlayerShape => player.Shape; double petOuch = -9, splashAt = -9; PointF splashP; float splashV;
    /// Posee a cote de la barre, en bas de l'ecran ; `PetKeeps` : et elle y reste, barre descendue.
    bool PetAway => settings.PetFree && settings.PetPlaced && settings.Pet != "aucun"; bool PetKeeps => PetAway && settings.PetStay && !InCinema && !suspended && !native.Peeking && !Full; bool PetFlies => holdingPet || petThrown || PongOn;
    bool petThere; bool PetMoves => PetPlays || pressPet || petThrown || body.Moving && petHead.Width > 0 || Splashing || (petThere ? petOut < 1 : petOut > 0) || PetAway && petHead.Contains(Pointer); float DropRoom => settings.Drop ? layout.Bar.H * 0.75f + 38 * S : 0; bool Splashing => Stage.Now - splashAt < 0.55;
    /// Seule a l'ecran, barre descendue : seule sa tete suit la musique, le reste n'a rien a animer.
    bool PetAlone => PetAway && !PongOn && !st.Wanted && !st.Shown && player.Shape is null && !CanStay && islandOut <= 0 && orbOut <= 0 && !OrbLit && !DropAway && !Sucking;
    bool PetNods => settings.PetMusic is "tete" or "deux"; bool PetHops => settings.PetMusic is "saut" or "deux"; bool PetListens => Song && settings.PetMusic != "rien" && settings.Pet != "aucun" && petThere && st.AnimSeconds > 0 && !quiet; float PetBass => PetListens ? TestBass ?? bass.Level : 0; float petBassWas;
    PointF PetGoal(PointF p) {
        float w = st.Win.Bounds.Width, h = st.Win.Bounds.Height; if (holdingPet) return new(Math.Clamp(p.X - petOff.X, PetSpot.Half * S, w - PetSpot.Half * S), Math.Clamp(p.Y - petOff.Y, PetSpot.Tall * S, h - 2 * S));
        if (petThrown) return body.At; float x = PetAway ? PetSpot.GroundX(settings.PetX, w, S) : settings.PetPlaced ? PetSpot.BarX(settings.PetX, Rect(layout.Bar), S, DropRoom) : layout.Status.X + 26 * S; return new(x, FloorAt(x));
    }
    /// Le sol sous elle : la barre, une goutte a cote, le lecteur, ou le bas de l'ecran.
    float FloorAt(float x) {
        if (playedOut && !petThrown && !holdingPet) return st.Win.Bounds.Height - 2 * S;
        // Le dessus du lecteur la porte, ou qu'il soit : en vol si elle vient d'en haut, posee tant qu'elle est dessus.
        if (player.Shape is { } m && x > m.X - 12 * S && x < m.Right + 12 * S && (petThrown ? body.At.Y <= m.Y + 14 * S || x > m.X && x < m.Right && body.At.Y <= m.Bottom : (PetAway || BarHere) && MathF.Abs(body.At.Y - m.Y) < 60 * S)) return m.Y;
        bool up = BarHere, beside = petThrown && body.At.Y > layout.Bar.Y + 14 * S && (x < layout.Bar.X || x > layout.Bar.Right); var b = layout.Bar; if (!PetAway && !PetFlies || up && !beside && PetSpot.OnBar(x, Rect(b), S)) return b.Y - Lift(x);
        if (up && layout.Left is { } l && leftOut > 0.95f && x > l.X && x < l.Right) return l.Y - Lift(x); return st.Win.Bounds.Height - 2 * S;
    }
    bool BarHere => st.Wanted && lastE > 0.9f; bool hitBar, hitMusic;
    /// Les barres sont dures : la musique, la barre des taches, puis le widget de gauche.
    RectangleF[] PetWalls() => !petThrown ? [] : [player.Shape is { } m ? Rect(m) : default, BarHere ? Rect(layout.Bar) : default, BarHere && layout.Left is { } l && leftOut > 0.95f ? Rect(l) : default];
    /// Un choc pendant le lancer : quand elle a touche la barre des taches et la musique, le pong commence.
    void PetTouch(float floorSpeed) {
        var (what, speed) = body.TakeWall(); if (speed > 0) { Splash(speed); hitMusic |= what == 0; hitBar |= what == 1; } if (!petThrown) return;
        if (floorSpeed > 120) { float x = body.At.X; if (BarHere && PetSpot.OnBar(x, Rect(layout.Bar), S)) hitBar = true; else if (player.Shape is { } m && x > m.X - PetBody.Half * S && x < m.Right + PetBody.Half * S && MathF.Abs(body.At.Y - m.Y) < 80 * S) hitMusic = true; }
    }
    /// Retombee : c'est la qu'elle habite maintenant.
    void Settle() { petThrown = false; bool on = PetSpot.OnBar(body.At.X, Rect(layout.Bar), S) && body.At.Y > layout.Bar.Y - 60 * S; /* debout sur le lecteur, loin de la barre : elle y reste */ settings.PetPlaced = true; settings.PetFree = !on; settings.PetX = on ? PetSpot.Along(body.At.X, Rect(layout.Bar), S, DropRoom) : PetSpot.Ground(body.At.X, st.Win.Bounds.Width, S); dirtySettings = true; }
    bool PetRight(PointF p) { if (petHead.Width <= 0 || !petHead.Contains(p) || pressPet) return false; Appear(); Open(new("pet", body.At.X, 340, PetRows)); return true; }
    void Splash(float speed) {
        if (speed > 1000) petOuch = Stage.Now; if (!settings.PetSplash || speed < 420 || st.AnimSeconds <= 0) return; (splashAt, splashP, splashV) = (Stage.Now, body.At, MathF.Min(speed, 2400) * S);
        if (st.Wanted && PetSpot.OnBar(body.At.X, Rect(layout.Bar), S)) { waves.Emit(MathF.Min(1.5f, speed / 1300)); songWave = Stage.Now + 1.3; thudAt = Stage.Now; thudX = body.At.X; }
    }
    double thudAt = -9; float thudX;
    void StepPet(Scene scene, float dt, PointF p, bool ready, double now) {
        bool still = st.AnimSeconds <= 0; if (pressPet && !holdingPet && MathF.Abs(p.X - petPressAt.X) + MathF.Abs(p.Y - petPressAt.Y) > 7 * S) { holdingPet = true; playedOut = false; ClosePanel(); body.Grab(); } StepPong(scene, dt, p); StepPlay(dt);
        (body.Bounce, body.Jelly, body.Weight) = (settings.PetBounce, settings.PetJelly, settings.PetWeight); float width = st.Win.Bounds.Width, z = 1; var goal = PetGoal(p); if (pong is { } g) { z = PongZoom; goal = new(g.Ball.X, g.Ball.Y + 20 * S * z); } else if (play is not null) goal = PlayGoal();
        if (still) { var feet = holdingPet || PongOn ? goal : new(goal.X, FloorAt(goal.X)); body.Place(feet); if (petThrown) Settle(); } else { body.Solids = PetWalls(); body.Step(dt, goal, FloorAt(body.At.X), PetSpot.Half * S, width - PetSpot.Half * S, S); float hit = body.TakeImpact(); if (hit > 0) Splash(hit); PetTouch(hit); bool rally = petThrown && hitBar && hitMusic; if (body.TakeLanding() && petThrown) Settle(); if (rally) { hitBar = hitMusic = false; if (settings.PongThrow) { StartPong(); if (PongOn) { StepPet(scene, 0, p, ready, now); return; } } } }
        bool loose = PetFlies || PetAway || playedOut, there = PetFlies || play is not null || playedOut && (pressPet || body.Moving && now - petHappy < 1.2) || !playedOut && !Near(tipShape) && !Near(islandShape) && (loose ? (ready || PetKeeps) && (panel is null || !Near(panelShape)) : ready && panel is null); st.StayDraw = 1;
        petThere = there && settings.Pet != "aucun" && !quiet; petOut = Slide(petOut, petThere, still ? 1 : dt); float e = Fade(petOut); if (e <= 0) { petHead = petFace = default; if (petThrown) Settle(); if (play is null) playedOut = false; if (!holdingPet && !PongOn && play is null) body.Place(PetGoal(p)); return; } if (PetKeeps && !still) st.StayDraw = petNap > 0.9f ? 0.2 : 0.05;
        var was = mood; float beat = PetBass; mood = PetMind.Of(now - petHappy < 1.6, battery.Low, beat, PetFlies || play is not null ? 0 : TestIdle ?? Native.IdleSeconds(), DateTime.Now.Hour); petNap += ((mood == Mood.Asleep ? 1 : 0) - petNap) * MathF.Min(1, dt * 3); if (still) petNap = mood == Mood.Asleep ? 1 : 0; if (was == Mood.Asleep && mood == Mood.Happy && DateTime.Now.Hour is >= 23 or < 6 && was == Mood.Asleep) Award("reveil");
        // Un coup de basse : la tete part, ou tout le corps saute.
        if (beat > 0.3f && beat - petBassWas > 0.06f && now - petBeat > 0.2 && !still && !PetFlies && play is null) { petBeat = now; if (PetNods) body.Nod(settings.PetNod * (0.55f + 0.45f * MathF.Min(1, beat))); if (PetHops) body.Jump(210 * MathF.Sqrt(settings.PetWeight)); } petBassWas = beat;
        float breath = still || PetFlies ? 0 : (float)Math.Sin(now * (petNap > 0.5f ? 1.5 : 2.4) % (2 * Math.PI)) * 0.7f, x = body.At.X, y = body.At.Y + (loose ? 0 : (1 - e) * 44 * S), nap = petNap, grip = body.Grip, sy = 1 + body.Squash, sx = 1 - 0.6f * body.Squash; if (loose) z *= e; // loin de la barre, elle grandit sur place
        PointF hd = body.Head, bl = body.Belly, er = body.Ears; GlassShape Part(float cx, float top, float w, float h, float r, float melt, PointF off) => new(x + (cx - w / 2) * sx * S * z + off.X * z, y + top * sy * S * z + off.Y * z, w * sx * S * z, h * sy * S * z, r * MathF.Min(sx, sy) * S * z) { Melt = melt * S * z }; float head = -34 + 11 * nap - breath * 0.6f, lean = -4 * nap + (play is { } py ? 4 * py.Face : 0);
        float neck = MathF.Max(0, (bl.Y - hd.Y) / S / sy); /* la gelee s'etire jusqu'a la tete, elle ne se coupe pas */ scene.Shapes.Add(Part((play is { } pz ? -4 * pz.Face : 4) * (1 - grip) + (hd.X - bl.X) / S * 0.25f, -15 - breath * 0.5f - neck, 34 + breath - 9 * grip - MathF.Min(8, neck * 0.5f), 16 + 9 * grip + neck, 8 + 3 * grip, 9, bl)); scene.Shapes.Add(Part(lean, head, 29, 23, 11, 3.5f, hd)); float sad = mood == Mood.Worried ? 3.5f : 0; var tip = new PointF(hd.X + er.X * 0.45f, hd.Y); float perk = Math.Clamp(-er.Y / S, -6, 9); // les oreilles s'allongent ou se couchent, leur base reste sur la tete
        var (ew, eh, erd, ex, ey) = settings.Pet switch { "lapin" => (6.5f, 21f, 3.2f, 6f, -16f), "ours" => (10f, 10f, 5f, 10.5f, -4f), _ => (12f, 15f, 1.8f, 8.6f, -8f) }; float point = settings.Pet == "chat" ? 0.8f : 0; scene.Shapes.Add(Part(lean - ex, head + ey + sad - perk, ew, eh + perk, erd, 3, tip) with { Taper = point }); scene.Shapes.Add(Part(lean + ex, head + ey + sad - perk, ew, eh + perk, erd, 3, tip) with { Taper = point });
        if (play is { Paw: > 0.05f } hit1 && scene.Shapes.Count <= 11) { float way = ballAt.X < x ? -1 : 1, k = hit1.Paw; bool above = ballAt.Y < y - 52 * S; /* la balle est en l'air : la patte se leve */ scene.Shapes.Add(above ? Part(way * 14, -24 - 20 * k, 8, 14 + 12 * k, 4, 5, hd) : Part(way * (9 + 12 * k), -13 - 7 * MathF.Sin(k * MathF.PI), 10 + 5 * k, 8, 4, 5, default)); }
        AddBall(scene); // Tenue, ses pattes pendent ; a l'impact, deux gouttes giclent. Seulement s'il reste de la place pour ces formes.
        if (grip > 0.25f && scene.Shapes.Count <= 10) for (int i = -1; i <= 1; i += 2) scene.Shapes.Add(Part(i * 6.5f, 5, 8, 6 + 7 * grip, 4, 5, new(bl.X * 1.5f, bl.Y * 1.3f)));
        else if (Splashing && scene.Shapes.Count <= 10) { float a = (float)(now - splashAt), r = 6.5f * S * (1 - a / 0.55f); for (int i = -1; i <= 1; i += 2) scene.Shapes.Add(new(splashP.X + i * (14 * S + splashV * 0.13f * a) - r, splashP.Y - 4 * S - splashV * 0.24f * a + 1100 * S * a * a - r, 2 * r, 2 * r, r) { Melt = 14 * S }); }
        petFace = loose ? new(x + ((lean - 14.5f) * sx * S + hd.X) * z, y + (head * sy * S + hd.Y) * z, 29 * sx * S * z, 23 * sy * S * z) : default; petHead = PongOn ? default : new(x + (lean - 15) * S + hd.X, y + (head * sy - 6) * S + hd.Y, 30 * S, 30 * S); petBlink = still ? 0 : (float)(now % 4.3); petAt = (x + (lean * sx * S + hd.X) * z, y + ((head + 11.5f) * sy * S + hd.Y) * z); petZoom = z;
        // Caresse : la souris passe et repasse sur sa tete.
        if (!PetFlies && petHead.Contains(p)) { petStir += MathF.Abs(p.X - petLast.X) + MathF.Abs(p.Y - petLast.Y); if (petStir > 60 * S && now - petStrokeAt > 0.7) { petStir = 0; petStrokeAt = petHappy = now; body.Poke(0.5f); Award("chat"); } } else petStir = 0; petLast = p;
    }
    float petZoom = 1;
    (float X, float Y) petAt;
    void PaintPet(Color4 ink) {
        float S = this.S * petZoom; bool ouch = Stage.Now - petOuch < 0.4, wide = PetFlies && !ouch;
        if (petOut <= 0 || petHead.Width <= 0 && !PongOn) return; float a = Math.Clamp((Fade(petOut) - 0.4f) / 0.6f, 0, 1); if (petFace.Width > 0) paint.Fill(petFace, 11 * S, st.Glass.Theme > 0.5f ? new(1, 1, 1, 0.3f * a) : new(0.04f, 0.05f, 0.08f, 0.3f * a)); ink = ink with { A = a }; var (x, y) = petAt; PaintBall(ink); var p = play is null ? Pointer : ballAt; float dx = p.X - x, dy = p.Y - y, d = MathF.Max(1, MathF.Sqrt(dx * dx + dy * dy)), far = MathF.Min(1, d / (60 * S)), lx = dx / d * 1.7f * far * S, ly = dy / d * 1.3f * far * S;
        for (int i = -1; i <= 1; i += 2) {
            float ex = x + i * 6 * S; if (ouch) { paint.Path([new(ex + i * 2.6f * S, y - 2.4f * S), new(ex - i * 1.8f * S, y), new(ex + i * 2.6f * S, y + 2.4f * S)], 1.7f * S, ink); continue; } if (wide) { paint.Fill(new(ex + lx - 3.1f * S, y + ly - 3.4f * S, 6.2f * S, 6.8f * S), 3.1f * S, ink); continue; } if (mood == Mood.Happy) { paint.Path([new(ex - 3 * S, y + 1.2f * S), new(ex, y - 1.8f * S), new(ex + 3 * S, y + 1.2f * S)], 1.7f * S, ink); continue; }
            if (petNap > 0.5f || petBlink < 0.12f) { paint.Path([new(ex - 2.8f * S, y), new(ex, y + 1.1f * S), new(ex + 2.8f * S, y)], 1.6f * S, ink); continue; } float r = (mood == Mood.Worried ? 2.6f : 2.2f) * S; paint.Fill(new(ex + lx - r, y + ly - r * 1.15f, 2 * r, 2.3f * r), r, ink);
        }
        float m = y + 4.6f * S; if (wide) paint.Fill(new(x - 1.7f * S, m - 0.4f * S, 3.4f * S, 3.8f * S), 1.7f * S, ink); else if (settings.Pet == "chat") paint.Path(mood == Mood.Worried ? [new(x - 2.2f * S, m + 0.9f * S), new(x, m - 0.3f * S), new(x + 2.2f * S, m + 0.9f * S)] : [new(x - 3 * S, m - 0.7f * S), new(x - 1.5f * S, m + 0.7f * S), new(x, m - 0.5f * S), new(x + 1.5f * S, m + 0.7f * S), new(x + 3 * S, m - 0.7f * S)], 1.2f * S, ink); else paint.Fill(new(x - 1.5f * S, m - 1 * S, 3 * S, 2.2f * S), 1.1f * S, ink);
        if (settings.PetWear == "noeud") { float by = y + 11.5f * S; paint.Path([new(x - 6 * S, by - 3 * S), new(x, by), new(x - 6 * S, by + 3 * S)], 0, new(0.86f, 0.2f, 0.24f, a), true); paint.Path([new(x + 6 * S, by - 3 * S), new(x, by), new(x + 6 * S, by + 3 * S)], 0, new(0.86f, 0.2f, 0.24f, a), true); }
        else if (settings.PetWear == "lunettes") { for (int i = -1; i <= 1; i += 2) paint.Outline(new(x + i * 6 * S - 4.6f * S, y - 4.2f * S, 9.2f * S, 8.4f * S), 4 * S, 1.5f * S, ink); paint.Fill(new(x - 1.4f * S, y - 1.2f * S, 2.8f * S, 1.5f * S), 0, ink); }
        else if (settings.PetWear == "casque") { var arc = new PointF[13]; for (int i = 0; i < 13; i++) { float t = MathF.PI * (1 + i / 12f); arc[i] = new(x + 15 * S * MathF.Cos(t), y + 1 * S + 14 * S * MathF.Sin(t)); } paint.Path(arc, 2 * S, new(0.86f, 0.2f, 0.24f, a)); for (int i = -1; i <= 1; i += 2) paint.Fill(new(x + i * 15 * S - 3 * S, y - 4 * S, 6 * S, 10 * S), 3 * S, new(0.86f, 0.2f, 0.24f, a)); }
        else if (settings.PetWear == "couronne") { float cy = y - 11 * S; paint.Path([new(x - 6 * S, cy), new(x - 6.5f * S, cy - 6 * S), new(x - 3 * S, cy - 3 * S), new(x, cy - 7 * S), new(x + 3 * S, cy - 3 * S), new(x + 6.5f * S, cy - 6 * S), new(x + 6 * S, cy)], 0, new(0.95f, 0.76f, 0.28f, a), true); }
    }
    bool PetDown(PointF p) {
        if (dropShape.W > 0 && RectangleF.Inflate(Rect(dropShape), 5 * S, 5 * S).Contains(p) && !layout.Bar.Contains(p.X, p.Y)) { ClosePanel(); holdingDrop = true; bounced = 0; dropHigh = false; drop.Grab(p); Native.SetCapture(st.Win.Handle); return true; }
        if (petHead.Width > 0 && petHead.Contains(p)) { StopPlay(); pressPet = true; petPressAt = p; petOff = new(p.X - body.At.X, p.Y - body.At.Y); Native.SetCapture(st.Win.Handle); return true; } return false;
    }
    bool PetUp(bool click = true) {
        if (pressPet) { pressPet = false; if (holdingPet) { holdingPet = false; petThrown = peekMute = true; hitBar = hitMusic = false; body.Release(); } else if (click) { petHappy = Stage.Now; body.Jump(300 * MathF.Sqrt(settings.PetWeight)); } if (click) Native.ReleaseCapture(); return true; }
        if (wiping) { wiping = false; if (click) Native.ReleaseCapture(); return true; } if (!holdingDrop) return false; holdingDrop = false; bool thrown = drop.Speed > 400 * S; drop.Release(); if (click) Native.ReleaseCapture(); if (thrown) Award("lancer"); return true;
    }

    // --- Buee --------------------------------------------------------------------------------
    readonly Fog fog = new(264, 132); ID2D1Bitmap? fogImage; bool wiping; PointF wipeFrom; const float FogTall = 250; byte[]? fogPixels;
    public Fog FogNow => fog; public RectangleF FogPlace => FogArea() ?? default; public bool Suckling => Sucking; void OpenFog() { fog.Reset(); Open(new("fog", layout.Bar.X + layout.Bar.W / 2, 520, FogRows)); }
    List<Row> FogRows() => [new() { Header = true, Text = L.T("Dessine avec la souris") }, new() { Tall = FogTall, Draw = PaintFog }, new() { Text = L.T("Remettre de la buée"), Glyph = "\uE72C", Click = fog.Reset }];
    RectangleF? FogArea() { if (panel is not { Id: "fog" } || closing) return null; foreach (var (_, row, r) in RowRects()) if (row.Tall == FogTall) return r; return null; }
    bool FogDown(PointF p) { if (FogArea() is not { } r || !r.Contains(p)) return false; wiping = true; wipeFrom = p; Native.SetCapture(st.Win.Handle); Award("buee"); return true; }
    void StepFog(float dt, PointF p) {
        if (FogArea() is not { } r) return; if (wiping) { PointF G(PointF q) => new((q.X - r.X) / r.Width * fog.W, (q.Y - r.Y) / r.Height * fog.H); var (a, b) = (G(wipeFrom), G(p)); fog.Wipe(a.X, a.Y, b.X, b.Y, 6); wipeFrom = p; } fog.Step(dt);
    }
    void PaintFog(RectangleF r, float a, Color4 ink) {
        fogPixels ??= new byte[fog.W * fog.H * 4]; for (int y = 0, i = 0; y < fog.H; y++) for (int x = 0; x < fog.W; x++, i += 4) { float v = fog[x, y], grain = 0.94f + 0.06f * ((x * 7919 + y * 104729) % 97 / 96f); byte k = (byte)(v * grain * 168); fogPixels[i] = fogPixels[i + 1] = fogPixels[i + 2] = fogPixels[i + 3] = k; }
        fogImage?.Dispose(); fogImage = paint.Bitmap(fogPixels, fog.W, fog.H); paint.Spread(fogImage, r, 14 * S, a);
    }

    // --- Fenetres aspirees ----------------------------------------------------------------------
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct PLACE { public int Length, Flags, Show; public Point Min, Max; public Native.RECT Normal; }
    [System.Runtime.InteropServices.DllImport("user32")] static extern bool GetWindowPlacement(nint h, ref PLACE p);
    nint suctionHook; Native.WinEventProc? onMinimize; (RectangleF From, nint Window, double At)? ghost; const double SuckTime = 0.42; bool Sucking => ghost is { } g && (g.At == 0 || Stage.Now - g.At < SuckTime);
    public bool TestSuction; public void HookSuction() => WatchSuction();
    void WatchSuction() {
        EndSuction(); if (!settings.Suction || TestPointer is not null && !TestSuction) return; onMinimize = (_, _, h, obj, child, _, _) => { if (obj == 0 && child == 0) Suck(h); }; suctionHook = Native.SetWinEventHook(0x16, 0x16, 0, onMinimize, 0, 0, 2);
    }
    void EndSuction() { if (suctionHook != 0) Native.UnhookWinEvent(suctionHook); suctionHook = 0; }
    void Suck(nint h) {
        if (Full || suspended || native.Peeking || InCinema || !Desktop_Animated || h == st.Win.Handle || !Native.IsWindowVisible(h) || Native.GetWindow(h, 4) != 0) return; var p = new PLACE { Length = System.Runtime.InteropServices.Marshal.SizeOf<PLACE>() }; if (!GetWindowPlacement(h, ref p)) return;
        var r = (p.Flags & 2) != 0 ? new RectangleF(0, 0, st.Win.Bounds.Width, st.Win.Bounds.Height - 40) : RectangleF.FromLTRB(p.Normal.L, p.Normal.T, p.Normal.R, p.Normal.B); if (r.Width < 60 || r.Height < 40) return; Suck(r, h);
    }
    public void Suck(RectangleF from, nint h = 0) { ghost = (from, h, 0); if (!st.Live) { Prepare(); st.Stay = true; } }
    static bool Desktop_Animated => Shell.Desktop.Animations;
    void StepGhost(Scene scene, double now) {
        if (ghost is not { } g) return; if (g.At == 0) ghost = g = g with { At = now }; float t = (float)((now - g.At) / SuckTime); if (t >= 1 || quiet || st.AnimSeconds <= 0) { ghost = null; return; }
        int i = apps.Entries.ToList().FindIndex(e => e.Windows.Any(w => w.Handle == g.Window)); PointF to = lastE > 0.9f && i >= 0 && i < layout.Icons.Count ? new(layout.Icons[i].X + layout.Cell / 2, layout.Bar.Y + layout.Bar.H / 2) : new(st.Win.Bounds.Width / 2f, st.Win.Bounds.Height + 20 * S);
        float k = t * t * (3 - 2 * t), fall = t * t * t, w = Mix(g.From.Width, 26 * S, 1 - MathF.Pow(1 - k, 2)), hh = Mix(g.From.Height, 26 * S, k), cx = Mix(g.From.X + g.From.Width / 2, to.X, k), cy = Mix(g.From.Y + g.From.Height / 2, to.Y, fall);
        scene.Shapes.Add(new(cx - w / 2, cy - hh / 2, w, hh, Mix(10 * S, MathF.Min(w, hh) / 2, k)) { Melt = 40 * S, Through = true });
    }

    // --- Reglages ------------------------------------------------------------------------------------
    List<Row> PetRows() {
        Row Pick(string id, string name, Func<string> now, Action<string> set, bool open = true) => new() { Text = L.T(name), Glyph = open ? "\uE76E" : "\uE72E", Selected = now() == id, Detail = now() == id ? L.T("Choisi") : open ? null : L.T("À débloquer"), Click = () => { if (!open) { Open(new("trophies", panel!.Anchor, 360, TrophyRows)); return; } set(id); dirtySettings = true; panel?.Update(); } };
        List<Row> rows = [new() { Header = true, Text = L.T("Mascotte") }, .. Pets.Select(k => Pick(k.Id, k.Name, () => settings.Pet, v => settings.Pet = v))]; if (settings.Pet == "aucun") return rows;
        rows.Add(new() { Header = true, Text = L.T("Glisse-la pour la déplacer") });
        rows.Add(new() { Text = L.T("Place"), Glyph = "\uE7C2", Detail = settings.PetPlaced ? L.T("Remettre") : L.T("D'origine"), Click = () => { settings.PetPlaced = settings.PetFree = false; dirtySettings = true; panel?.Update(); } });
        if (PetAway) rows.Add(Toggle(L.T("Reste sans la barre"), "\uE718", () => settings.PetStay, v => settings.PetStay = v));
        rows.Add(Sub(L.T("Corps et rebonds"), "\uEB42", null, "jelly", JellyRows)); rows.Add(Sub(L.T("Jeu de balle"), "\uE7FC", null, "play", BallRows)); rows.Add(Sub(L.T("Pong"), "\uE7FC", null, "pong", PongRows));
        rows.Add(new() { Header = true, Text = L.T("Accessoire") }); rows.AddRange(Wears.Select(k => Pick(k.Id, k.Name, () => settings.PetWear, v => settings.PetWear = v, k.Id.Length == 0 || !settings.Trophies || trophies.Unlocked(k.Id)))); return rows;
    }
    List<Row> MatterRows() {
        List<Row> rows = [new() { Header = true, Text = L.T("Matière du verre") }, .. Matters.Select(k => { bool now = settings.Matter == k.Id; return new Row { Text = L.T(k.Name), Glyph = "\uE81E", Selected = now, Detail = now ? L.T("Choisi") : null, Click = () => { settings.Matter = k.Id; dirtySettings = true; panel?.Update(); } }; })];
        if (settings.Matter != "verre") { rows.Add(new() { Text = L.T("Intensité"), Glyph = "\uE9E9" }); rows.Add(new() { Glyph = "", Get = () => (settings.MatterPower - 0.2f) / 0.8f, Set = v => { settings.MatterPower = MathF.Round((0.2f + v * 0.8f) * 20) / 20; dirtySettings = true; }, Value = () => L.Percent(settings.MatterPower * 100) }); } return rows;
    }
    List<Row> LiveRows() {
        List<Row> rows = [new() { Header = true, Text = L.T("Île et effets") }, Toggle(L.T("Île d'activité"), "\uE7F4", () => settings.Island, v => settings.Island = v)];
        if (settings.Island) { rows.Add(new() { Text = L.T("Place de l'île"), Glyph = "\uE74A", Detail = L.T(settings.IslandTop ? "En haut" : "En bas"), Click = () => { settings.IslandTop = !settings.IslandTop; dirtySettings = true; panel?.Update(); } }); rows.Add(Toggle(L.T("Suivre les téléchargements"), "\uE896", () => settings.Follow, v => settings.Follow = v)); }
        rows.Add(Toggle(L.T("Liquide au branchement"), "\uEA93", () => settings.Charge, v => settings.Charge = v)); rows.Add(Toggle(L.T("Goutte à lancer"), "\uEB42", () => settings.Drop, v => settings.Drop = v)); rows.Add(Toggle(L.T("Fenêtres aspirées"), "\uE73F", () => settings.Suction, v => { settings.Suction = v; WatchSuction(); }));
        rows.Add(Toggle(L.T("Succès"), "\uE734", () => settings.Trophies, v => settings.Trophies = v)); rows.Add(Toggle(L.T("Compter le temps de jeu"), "\uE7FC", () => settings.PlayTime, v => settings.PlayTime = v)); return rows;
    }
    IEnumerable<Row> CompanionRows() { yield return Sub(L.T("Île et effets"), "\uE945", null, "live", LiveRows); yield return Sub(L.T("Mascotte"), "\uE76E", L.T(Pets.First(k => k.Id == settings.Pet).Name), "pet", PetRows); yield return Sub(L.T("Matière du verre"), "\uE81E", L.T(Matters.First(k => k.Id == settings.Matter).Name), "matter", MatterRows); }
}
