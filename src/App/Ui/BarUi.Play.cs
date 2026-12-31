using LiquidWindows.Core;
using LiquidWindows.Glass;
using LiquidWindows.Shell;
using Color4 = LiquidWindows.Ui.Ink;

namespace LiquidWindows.Ui;

/// La mascotte joue a la balle quand personne ne touche plus au PC. Barre cachee, elle sort en bas de l'ecran, puis rentre.
sealed partial class BarUi {
    PetPlay? play; bool playedOut, playAsked; double playLast = -1; PointF playHome; int playSeed = 1; PointF ballAt; float ballR, ballTurn, ballK; public PetPlay? PlayNow => play; public PointF BallNow => ballAt; bool PetPlays => play is not null || playedOut || ballK > 0; double PlayIdle => TestIdle ?? Native.IdleSeconds();
    /// Personne ne joue pendant un jeu, un film, un appel ou l'ecran de veille.
    bool PlayBlocked => settings.Pet == "aucun" || Full || quiet || suspended || InCinema || native.Peeking || Ringing || PongOn || holdingPet || petThrown || pressPet || panel is not null || st.AnimSeconds <= 0;
    /// Chaque seconde : est-ce le moment ?
    void StepPlayTime() {
        double idle = PlayIdle; if (idle < 5) playLast = -1; if (play is not null || playedOut || PlayBlocked || battery.Low || DropAway || !PlayRule.Starts(settings.PetPlay, settings.PetPlayAfter, idle, playLast)) return; if (!st.Shown && !PetKeeps && !settings.PetPlayOut) return;
        var t = TestTrack ?? media.Now; bool film = t is { Playing: true } && (t.Video || t.Web); if (TestPointer is null && (Desktop.Presenting() || !SaverRule.Alone(true, film, Tools.Power.OthersAsk()))) { playLast = idle; return; } StartPlay(false);
    }
    /// La balle est la goutte de l'utilisateur ; elle est dessinee par `StepDrop`.
    bool playDrop, dropBored; double dropGo = -9; PointF dropFrom, dropTo; const double DropTrip = 0.6; public bool PlaysDrop => play is not null && playDrop; const float DropCatch = 135;
    void WatchDrop() {
        if (drop.State is not (Droplet.Mode.Held or Droplet.Mode.Flying)) { dropBored = false; return; } float dx = (drop.At.X - body.At.X) / S, dy = (drop.At.Y - body.At.Y) / S + 25, d = MathF.Sqrt(dx * dx + dy * dy);
        if (d > DropCatch * 1.3f) dropBored = false; if (dropBored || d > DropCatch || !settings.PetDrop || playedOut || petHead.Width <= 0 || PlayBlocked || play is { } g && (playDrop || g.Y > 3)) return; // lassee, elle attend qu'on l'eloigne
        if (islandShape.W > 0 && (Near(islandShape) || IslandZone.Contains(drop.At))) return; StopPlay(); dropBored = false; StartPlay(true, true);
    }
    PointF InPlay(PointF p) => new((p.X - playHome.X) / S, (playHome.Y - p.Y) / S);
    void StepWithDrop(PetPlay g) {
        float r = DropRadius; if (dropGo > 0) { // elle quitte sa place en cloche, jusqu'a la mascotte
            float k = Math.Clamp((float)((Stage.Now - dropGo) / DropTrip), 0, 1), e = k * k * (3 - 2 * k); if (drop.State != Droplet.Mode.Played) dropGo = -9; else { drop.Carry(new(dropFrom.X + (dropTo.X - dropFrom.X) * e, dropFrom.Y + (dropTo.Y - dropFrom.Y) * e - 4 * 70 * S * k * (1 - k))); var w = InPlay(drop.At); g.Hold(w.X, w.Y, r); g.TakeTap(); if (k >= 1) { dropGo = -9; g.Take(w.X, w.Y, 0, -60, r); } return; }
        }
        var q = InPlay(drop.At); if (drop.State == Droplet.Mode.Flying && g.Reaches(q.X, q.Y, r)) { var v = drop.Speeds; g.Take(q.X, q.Y, v.X / S, -v.Y / S, r); drop.Carry(drop.At); }
        else if (drop.State is Droplet.Mode.Held or Droplet.Mode.Flying) { g.Hold(q.X, q.Y, r); if (g.TakeTap() is var (x, y) && (x != 0 || y != 0)) { drop.Nudge(x * S, -y * S); body.Poke(0.4f); } }
        else if (drop.State != Droplet.Mode.Played) g.Lose();
    }
    public void StartPlay(bool asked, bool near = false) {
        if (asked) CloseNow(); if (PlayBlocked && !(asked && panel is not null && settings.Pet != "aucun" && !Full && !InCinema && st.AnimSeconds > 0)) return; bool bar = BarHere && !PetAway, onGround = PetKeeps || PetAway && petThere; if (petHead.Width <= 0 && !playedOut) body.Place(PetGoal(Pointer)); float w = st.Win.Bounds.Width; playedOut = !bar && !onGround; PointF home; float lo, hi, reach = (near ? 420 : 230) * S; playDrop = near || settings.PetBall == "goutte" && settings.Drop && !DropAway;
        if (bar) { var b = Rect(layout.Bar); home = new(body.At.X, FloorAt(body.At.X)); (lo, hi) = (b.X + 14 * S + (playDrop ? 0 : DropRoom), b.Right - 14 * S); }
        else if (onGround && player.Shape is { } m && MathF.Abs(body.At.Y - m.Y) < 60 * S && body.At.X > m.X && body.At.X < m.Right) { home = body.At; (lo, hi) = (m.X + 8 * S, m.Right - 8 * S); }
        else { home = playedOut ? new(Math.Clamp(PetGoal(Pointer).X, w * 0.15f, w * 0.85f), st.Win.Bounds.Height - 2 * S) : body.At; (lo, hi) = (10 * S, w - 10 * S); }
        lo = MathF.Max(lo, home.X - reach); hi = MathF.Min(hi, home.X + reach); if (hi - lo < 110 * S) { playedOut = false; playLast = PlayIdle; return; }
        playAsked = asked; playHome = home; play = new(settings.Pet, (lo - home.X) / S, (hi - home.X) / S, settings.PetPlayLong, settings.PetPlayPace, playSeed++); ballAt = near ? drop.At : new(playHome.X + play.BallX * S, playHome.Y - play.BallY * S); dropGo = -9; if (playDrop && !near) { if (BarHere) { (dropFrom, dropTo, dropGo) = (DropHome, new(ballAt.X, playHome.Y - 110 * S), Stage.Now); ballAt = dropFrom; } else play.Take(play.BallX, play.BallY, 0, 0, DropRadius); drop.Carry(ballAt); } if (playedOut) body.Place(home); body.Ride(); if (!st.Live) Prepare(); st.Stay = true;
    }
    /// La balle disparait ; la mascotte retourne a sa place, ou rentre si la barre est cachee.
    void StopPlay() { if (play is null) return; play = null; playLast = PlayIdle; body.Drop(); if (playDrop) { drop.Leave(); ballK = 0; dropGo = -9; dropBored = true; } }
    void WatchPlay() { WatchDrop(); if (play is not null && (PlayBlocked || !playAsked && PlayIdle < 0.8 || !playedOut && !PetKeeps && !BarHere || IslandInPlay)) StopPlay(); }
    /// Une bulle de l'ile arrive sur le terrain : elle lui laisse la place.
    bool IslandInPlay => islandShape.W > 0 && (Near(islandShape) || IslandZone.Contains(ballAt)); RectangleF IslandZone => RectangleF.Inflate(Rect(islandShape), 24 * S, 24 * S);
    /// Le sol du jeu bouge avec ce qui la porte.
    void StepPlay(float dt) {
        if (play is not { } g) { ballK = MathF.Max(0, ballK - dt * 5); return; } if (playDrop) StepWithDrop(g); g.Step(dt); if (g.Done) { ballK = 0; StopPlay(); return; }
        if (!playedOut) { float floor = FloorAt(playHome.X); if (MathF.Abs(floor - playHome.Y) > 40 * S) { StopPlay(); return; } playHome.Y = floor; } if (g.TakeThump() is > 0 and var v) Splash(v);
        body.Crouch = g.Crouch; ballAt = new(playHome.X + g.BallX * S, playHome.Y - g.BallY * S); (ballR, ballTurn, ballK) = (g.Radius * S, g.Turn, playDrop ? 0 : g.Size); if (playDrop && dropGo > 0) ballAt = drop.At; else if (playDrop && drop.State == Droplet.Mode.Played) { if (g.Now == PetPlay.Act.Home) drop.Leave(); else drop.Carry(ballAt); }
    }
    PointF PlayGoal() => new(playHome.X + play!.X * S, playHome.Y - play.Y * S);
    void AddBall(Scene scene) { float r = ballR * ballK; if (r > 1 && scene.Shapes.Count < 12) scene.Shapes.Add(new(ballAt.X - r, ballAt.Y - r, 2 * r, 2 * r, r) { Melt = 0 }); }
    static readonly (string Id, string Name)[] BallLooks = [("goutte", "Balle antistress"), ("auto", "Selon l'animal"), ("pelote", "Pelote"), ("tennis", "Balle de tennis"), ("cirque", "Ballon de cirque"), ("verre", "Verre")];
    static string BallOf(string pet) => pet switch { "lapin" => "tennis", "ours" => "cirque", _ => "pelote" };
    /// La goutte est en verre, comme la mascotte : un voile et un bord net pour ne pas la perdre quand elles se touchent.
    void PaintDropBall(Color4 ink) {
        if (dropShape.W <= 0) return; float r = DropRadius * S, x = dropShape.X + dropShape.W / 2, y = dropShape.Y + dropShape.H / 2; bool lit = st.Glass.Theme > 0.5f; RectangleF all = new(x - r, y - r, 2 * r, 2 * r); paint.Fill(all, r, lit ? new(0.16f, 0.42f, 0.78f, 0.62f) : new(0.62f, 0.86f, 1, 0.58f)); paint.Outline(RectangleF.Inflate(all, -0.8f * S, -0.8f * S), r - 0.8f * S, 1.6f * S, new(1, 1, 1, 0.92f));
        Span<PointF> c = stackalloc PointF[9]; for (int i = 0; i < 9; i++) { var (s1, c1) = MathF.SinCos(3.55f + 1.1f * i / 8); c[i] = new(x + 0.6f * r * c1, y + 0.6f * r * s1); } paint.Path(c, 0.17f * r, new(1, 1, 1, 0.95f));
        var (sin, cos) = MathF.SinCos(ballTurn); float q = 0.15f * r; paint.Fill(new(x + 0.45f * r * cos - q, y + 0.45f * r * sin - q, 2 * q, 2 * q), q, new(1, 1, 1, 0.55f)); // une bulle dedans, pour la voir rouler
    }
    void PaintBall(Color4 ink) {
        if (play is not null && playDrop) { PaintDropBall(ink); return; }
        float r = ballR * ballK - 0.8f * S; if (r <= 1) return; string look = settings.PetBall is "auto" or "goutte" ? BallOf(settings.Pet) : settings.PetBall; float x = ballAt.X, y = ballAt.Y; var (sin, cos) = MathF.SinCos(ballTurn); PointF P(float u, float v) => new(x + (u * cos - v * sin) * r, y + (u * sin + v * cos) * r);
        Color4 red = new(0.86f, 0.2f, 0.24f, 1), gold = new(0.95f, 0.76f, 0.28f, 1), cream = new(0.98f, 0.96f, 0.92f, 1); RectangleF all = new(x - r, y - r, 2 * r, 2 * r); Span<PointF> c = stackalloc PointF[13];
        // Arc de cercle dans la balle : centre (u, v), rayon q, de a a b.
        void Arc(Span<PointF> at, float u, float v, float q, float a, float b, float thick, Color4 k) { for (int i = 0; i < 13; i++) { var (s1, c1) = MathF.SinCos(a + (b - a) * i / 12); at[i] = P(u + q * c1, v + q * s1); } paint.Path(at, thick * r, k); }
        if (look == "verre") { Arc(c, 0, 0, 0.55f, 3.6f, 4.8f, 0.16f, ink with { A = 0.8f }); return; }
        if (look == "tennis") { paint.Fill(all, r, new(0.80f, 0.90f, 0.26f, 1)); Arc(c, -1.15f, 0, 0.95f, -0.9f, 0.9f, 0.14f, cream); Arc(c, 1.15f, 0, 0.95f, 2.24f, 4.04f, 0.14f, cream); return; }
        if (look == "cirque") { paint.Fill(all, r, cream); Span<PointF> w = stackalloc PointF[8]; for (int k = 0; k < 6; k += 1) { if (k % 2 == 1) continue; w[0] = P(0, 0); for (int i = 0; i < 7; i++) { var (s1, c1) = MathF.SinCos((k + i / 6f) * MathF.PI / 3); w[i + 1] = P(c1, s1); } paint.Path(w, 0, k == 2 ? gold : red, true); } paint.Fill(new(x - 0.2f * r, y - 0.2f * r, 0.4f * r, 0.4f * r), 0.2f * r, cream); return; }
        paint.Fill(all, r, red); var thread = new Color4(1, 0.62f, 0.62f, 0.75f); for (int i = -1; i <= 1; i++) Arc(c, -1.3f + 0.42f * i, 0, 1.25f, -0.62f, 0.62f, 0.10f, thread); Arc(c, 0.3f, 1.35f, 1.25f, 4.2f, 5.0f, 0.10f, thread); Arc(c, 0.3f, 1.0f, 1.25f, 4.25f, 4.95f, 0.10f, thread);
    }

    // --- Reglages -------------------------------------------------------------------------
    List<Row> BallRows() => [new() { Header = true, Text = L.T("Jeu de balle") }, new() { Text = L.T("Jouer maintenant"), Glyph = "\uE768", Click = () => StartPlay(true) }, Toggle(L.T("Quand tu es inactif"), "\uE823", () => settings.PetPlay, v => settings.PetPlay = v),
        Toggle(L.T("Avec la balle antistress"), "\uE815", () => settings.PetDrop, v => settings.PetDrop = v), new() { Text = L.T("Au bout de"), Glyph = "\uE916", Detail = PlaySpan(settings.PetPlayAfter), Click = () => { settings.PetPlayAfter = PlayRule.Next(PlayRule.Delays, settings.PetPlayAfter); dirtySettings = true; panel?.Update(); } },
        new() { Text = L.T("Pendant"), Glyph = "\uE917", Detail = PlaySpan(settings.PetPlayLong), Click = () => { settings.PetPlayLong = PlayRule.Next(PlayRule.Lengths, settings.PetPlayLong); dirtySettings = true; panel?.Update(); } }, Toggle(L.T("Même barre cachée"), "\uE75B", () => settings.PetPlayOut, v => settings.PetPlayOut = v),
        .. Slide(L.T("Vitesse"), "\uEC4A", () => settings.PetPlayPace, v => settings.PetPlayPace = v, 0.6f, 1.6f), new() { Header = true, Text = L.T("Balle") }, .. BallLooks.Select(k => new Row { Text = L.T(k.Name), Glyph = "\uEA3A", Selected = settings.PetBall == k.Id, Detail = settings.PetBall == k.Id ? L.T("Choisi") : null, Click = () => { settings.PetBall = k.Id; dirtySettings = true; panel?.Update(); } })];
    static string PlaySpan(int seconds) => seconds < 60 ? $"{seconds} s" : $"{seconds / 60} min";
    public void StopPlayForTest() => StopPlay(); public bool BallHere => ballK > 0;
}
