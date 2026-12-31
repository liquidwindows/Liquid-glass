using LiquidWindows.Core;
using LiquidWindows.Glass;
using Color4 = LiquidWindows.Ui.Ink;

namespace LiquidWindows.Ui;

/// Pong avec la mascotte : la barre d'etat suit la souris, la musique lui repond. La barre se range pendant la partie.
sealed partial class BarUi {
    Pong? pong; bool PongOn => pong is not null; GlassShape pongLeft, pongRight, pongScore; double paddleHitL = -9, paddleHitR = -9; const float PongZoom = 1.45f; public Pong? PongNow => pong; public GlassShape PongScore => pongScore;
    static readonly string[] PongLevels = ["Facile", "Normal", "Difficile"];
    public void StartPong() { if (settings.Pet == "aucun" || Full || quiet || suspended || InCinema || native.Peeking) return; CloseNow(); pressPet = holdingPet = petThrown = false; pong = new(settings.PongLevel, settings.PongTo, settings.PongSpeed, settings.PongSize) { From = new(body.At.X, body.At.Y - 20 * S * PongZoom) }; body.Ride(); if (!st.Live) Prepare(); st.Stay = true; }
    void StopPong() { if (pong is null) return; bool won = pong.Won; pong = null; pongLeft = pongRight = pongScore = default; petOut = 0; body.Place(PetGoal(Pointer)); if (won) petHappy = Stage.Now; }
    /// Un jeu, un film, un verrouillage ou Echap y mettent fin.
    void WatchPong() { if (pong is not null && (pong.Finished || Full || quiet || suspended || InCinema || native.Peeking || settings.Pet == "aucun" || TestPointer is null && Native.GetAsyncKeyState(27) < 0)) StopPong(); }
    void StepPong(Scene scene, float dt, PointF p) {
        if (pong is not { } g) return; float w = st.Win.Bounds.Width, h = st.Win.Bounds.Height; g.Step(dt, p.Y, w, h, S); double now = Stage.Now; var t = g.TakeTouch();
        if (t.What is Pong.Touch.Paddle or Pong.Touch.Wall) { body.Bump(t.X, t.Y, t.Speed); if (t.Y == 0) { if (t.X > 0) paddleHitL = now; else paddleHitR = now; } }
        // La raquette touchee recule et gonfle un peu, comme de la gelee.
        GlassShape Paddle(bool left, float y, double hit) { float a = (float)(now - hit), k = a < 0.7f && st.AnimSeconds > 0 ? MathF.Exp(-6 * a) * MathF.Cos(24 * a) : 0, wide = Pong.Wide * S * (1 - 0.22f * k), tall = g.Tall(S) * (1 + 0.10f * k), x = left ? Pong.Edge * S - 9 * k * S : w - Pong.Edge * S - wide + 9 * k * S; return new(x, y - tall / 2, wide, tall, wide / 2); }
        scene.Shapes.Add(pongLeft = Paddle(true, g.LeftY, paddleHitL)); scene.Shapes.Add(pongRight = Paddle(false, g.RightY, paddleHitR)); float sw = (g.Over ? 230 : 150) * S, sh = 46 * S; scene.Shapes.Add(pongScore = new((w - sw) / 2, 18 * S, sw, sh, sh / 2));
    }
    void PaintPong(bool dark, Color4 ink) {
        if (pong is not { } g || pongScore.W <= 0) return; Backdrop(pongLeft, dark, 0.8f); Backdrop(pongRight, dark, 0.8f); Backdrop(pongScore, dark, 0.8f); var now = DateTime.Now; RectangleF l = Rect(pongLeft), r = Rect(pongRight), c = Rect(pongScore); float mid = l.Y + l.Height / 2;
        paint.Text(now.ToString("HH"), new(l.X, mid - 27 * S, l.Width, 26 * S), 19 * S, ink, Align.Center, true); paint.Text(now.ToString("mm"), new(l.X, mid - 3 * S, l.Width, 26 * S), 19 * S, ink, Align.Center, true); if (l.Height > 130 * S) { paint.Text("\uE767", new(l.X, l.Y + 14 * S, l.Width, 22 * S), 15 * S, ink, Align.Center, glyph: true); paint.Text("\uE701", new(l.X, l.Bottom - 36 * S, l.Width, 22 * S), 15 * S, ink, Align.Center, glyph: true); }
        float side = r.Width - 14 * S; mid = r.Y + r.Height / 2; var art = new RectangleF(r.X + 7 * S, mid - side / 2, side, side); if (cover is not null) paint.Spread(cover, art, 12 * S, 1); else paint.Text("\uE8D6", art, 24 * S, ink, Align.Center, glyph: true);
        if (r.Height > 130 * S) { paint.Text("\uE892", new(r.X, r.Y + 14 * S, r.Width, 22 * S), 14 * S, ink, Align.Center, glyph: true); paint.Text("\uE893", new(r.X, r.Bottom - 36 * S, r.Width, 22 * S), 14 * S, ink, Align.Center, glyph: true); }
        string score = $"{g.You} – {g.Music}"; if (g.Over) score = L.T(g.Won ? "Gagné {0}" : "Perdu {0}", score); paint.Text(score, c with { Width = c.Width - 34 * S, X = c.X + 6 * S }, 19 * S, ink, Align.Center, true); paint.Text("\uE711", new(c.Right - 40 * S, c.Y, 30 * S, c.Height), 12 * S, ink with { A = 0.8f }, Align.Center, glyph: true);
    }
    public List<Row> PetForTest() => PetRows();
    bool PongDown(PointF p) { if (pong is null) return false; if (Rect(pongScore).Contains(p)) StopPong(); return true; }

    // --- Reglages ------------------------------------------------------------------
    IEnumerable<Row> Slide(string text, string glyph, Func<float> get, Action<float> set, float low, float high) { yield return new() { Text = text, Glyph = glyph }; yield return new() { Glyph = "", Get = () => (get() - low) / (high - low), Set = v => { set(MathF.Round((low + v * (high - low)) * 20) / 20); dirtySettings = true; }, Value = () => L.Percent(get() * 100) }; }
    List<Row> PongRows() => [new() { Header = true, Text = L.T("Pong avec la mascotte") }, new() { Text = L.T("Jouer"), Glyph = "\uE768", Click = StartPong }, Toggle(L.T("En touchant les 2 barres"), "\uE8AB", () => settings.PongThrow, v => settings.PongThrow = v), new() { Header = true, Text = L.T("Échap pour quitter") },
        new() { Text = L.T("Niveau"), Glyph = "\uE7FC", Detail = L.T(PongLevels[settings.PongLevel]), Click = () => { settings.PongLevel = (settings.PongLevel + 1) % 3; dirtySettings = true; panel?.Update(); } },
        new() { Text = L.T("Points pour gagner"), Glyph = "\uE734", Detail = $"{settings.PongTo}", Click = () => { settings.PongTo = settings.PongTo switch { < 3 => 3, < 5 => 5, < 7 => 7, < 11 => 11, _ => 3 }; dirtySettings = true; panel?.Update(); } },
        .. Slide(L.T("Vitesse"), "\uEC4A", () => settings.PongSpeed, v => settings.PongSpeed = v, 0.6f, 1.8f), .. Slide(L.T("Taille des raquettes"), "\uE740", () => settings.PongSize, v => settings.PongSize = v, 0.6f, 1.8f)];
    static readonly (string Id, string Name)[] PetTunes = [("tete", "Bouge la tête"), ("saut", "Saute"), ("deux", "Les deux"), ("rien", "Rien")];
    List<Row> JellyRows() => [new() { Header = true, Text = L.T("Corps et rebonds") },
        .. Slide(L.T("Rebond"), "\uE74A", () => settings.PetBounce, v => { settings.PetBounce = v; body.Poke(1); }, 0, 1), .. Slide(L.T("Gelée"), "\uEB42", () => settings.PetJelly, v => settings.PetJelly = v, 0, 1.5f), .. Slide(L.T("Poids"), "\uE74B", () => settings.PetWeight, v => settings.PetWeight = v, 0.3f, 2), Toggle(L.T("Effet sur la barre"), "\uE945", () => settings.PetSplash, v => settings.PetSplash = v),
        new() { Header = true, Text = L.T("Avec la musique") }, .. PetTunes.Select(k => new Row { Text = L.T(k.Name), Glyph = "\uE8D6", Selected = settings.PetMusic == k.Id, Detail = settings.PetMusic == k.Id ? L.T("Choisi") : null, Click = () => { settings.PetMusic = k.Id; dirtySettings = true; panel?.Update(); } }), .. PetNods ? Slide(L.T("Force du mouvement"), "\uE9E9", () => settings.PetNod, v => settings.PetNod = v, 0.2f, 2) : []];
}
