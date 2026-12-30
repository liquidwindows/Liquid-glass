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
        dropShape = new(drop.At.X - r, drop.At.Y - r, 2 * r, 2 * r, r) { Melt = (drop.State == Droplet.Mode.Held ? 46 : 18) * S }; scene.Shapes.Add(dropShape);
    }

    // --- Mascotte -------------------------------------------------------------------------
    /// Faite du meme verre que la barre : un corps, une tete et deux oreilles, que l'encre complete.
    float petOut, petNap, petHop, petHopV, petBlink, petStir = 1; double petHappy = -9, petStrokeAt, petBeat; PointF petLast; RectangleF petHead; Mood mood; public Mood PetMood => mood; public RectangleF PetHead => petHead;
    static readonly (string Id, string Name)[] Pets = [("chat", "Chat"), ("lapin", "Lapin"), ("ours", "Ours"), ("aucun", "Aucun")]; static readonly (string Id, string Name)[] Wears = [("", "Rien"), ("noeud", "Nœud papillon"), ("lunettes", "Lunettes"), ("casque", "Casque"), ("couronne", "Couronne")]; static readonly (string Id, string Name)[] Matters = [("verre", "Verre"), ("metal", "Métal liquide"), ("bulle", "Bulle de savon")];
    /// Une autre forme passe a sa place : elle s'efface.
    bool Near(GlassShape s) => s.W > 0 && s.Bottom > petFeet.Y - 60 * S && s.Y < petFeet.Y + 4 * S && s.X < petFeet.X + 34 * S && s.Right > petFeet.X - 34 * S;
    /// On la prend a la souris : `pressPet` au clic, `holdingPet` des qu'elle bouge. `petFeet` : ses pieds ; `petEase` : elle glisse vers sa place.
    bool pressPet, holdingPet, petEase; PointF petPressAt, petOff, petFeet; RectangleF petFace; public bool HoldingPet => holdingPet;
    /// Posee loin de la barre ; `PetKeeps` : et elle y reste, barre descendue.
    bool PetAway => settings.PetFree && settings.PetPlaced && settings.Pet != "aucun"; bool PetKeeps => PetAway && settings.PetStay && !InCinema && !suspended && !native.Peeking && !Full;
    bool petThere; bool PetMoves => pressPet || petEase || petHop > 0 || (petThere ? petOut < 1 : petOut > 0) || PetAway && petHead.Contains(Pointer); float DropRoom => settings.Drop ? layout.Bar.H * 0.75f + 38 * S : 0;
    /// Seule a l'ecran, barre descendue : la musique et les basses n'ont rien a animer, on garde un rythme economique.
    bool PetAlone => PetAway && !st.Wanted && !st.Shown && player.Shape is null && !CanStay && islandOut <= 0 && !DropAway && !Sucking;
    PointF PetGoal(PointF p) {
        var screen = (SizeF)st.Win.Bounds.Size; if (holdingPet) { var (fx, fy) = PetSpot.From(new(p.X - petOff.X, p.Y - petOff.Y), screen, S); return PetSpot.At(fx, fy, screen, S); }
        if (PetAway) return PetSpot.At(settings.PetX, settings.PetY, screen, S); float x = settings.PetPlaced ? PetSpot.BarX(settings.PetX, Rect(layout.Bar), S, DropRoom) : layout.Status.X + 26 * S; return new(x, layout.Bar.Y - Lift(x));
    }
    void LeavePet(PointF p) {
        var feet = PetGoal(p); holdingPet = false; settings.PetPlaced = true; settings.PetFree = !PetSpot.OnBar(feet, Rect(layout.Bar), S); petHopV = st.AnimSeconds > 0 ? 110 : 0; dirtySettings = peekMute = true;
        if (settings.PetFree) (settings.PetX, settings.PetY) = PetSpot.From(feet, st.Win.Bounds.Size, S); else settings.PetX = PetSpot.Along(feet.X, Rect(layout.Bar), S, DropRoom);
    }
    bool PetRight(PointF p) { if (petHead.Width <= 0 || !petHead.Contains(p) || pressPet) return false; Appear(); Open(new("pet", petFeet.X, 340, PetRows)); return true; }
    void StepPet(Scene scene, float dt, PointF p, bool ready, double now) {
        bool still = st.AnimSeconds <= 0; if (pressPet && !holdingPet && MathF.Abs(p.X - petPressAt.X) + MathF.Abs(p.Y - petPressAt.Y) > 7 * S) { holdingPet = petEase = true; ClosePanel(); }
        var goal = PetGoal(p); if (petEase && !still) { float k = 1 - MathF.Exp(-(holdingPet ? 26 : 13) * dt); petFeet = new(petFeet.X + (goal.X - petFeet.X) * k, petFeet.Y + (goal.Y - petFeet.Y) * k); if (!holdingPet && MathF.Abs(goal.X - petFeet.X) + MathF.Abs(goal.Y - petFeet.Y) < 0.6f * S) petEase = false; } else { petFeet = goal; petEase = holdingPet; }
        bool loose = holdingPet || PetAway, there = holdingPet || !Near(tipShape) && !Near(islandShape) && (loose ? (ready || PetKeeps) && (panel is null || !Near(panelShape)) : ready && panel is null); st.StayDraw = 1;
        petThere = there && settings.Pet != "aucun" && !quiet; petOut = Slide(petOut, petThere, still ? 1 : dt); float e = Fade(petOut); if (e <= 0) { petHead = petFace = default; petEase = holdingPet; petHop = petHopV = 0; return; } if (PetKeeps && !still) st.StayDraw = petNap > 0.9f ? 0.2 : 0.05;
        var was = mood; mood = PetMind.Of(now - petHappy < 1.6, battery.Low, Song && !PetAlone ? BassNow : 0, TestIdle ?? Native.IdleSeconds(), DateTime.Now.Hour); petNap += ((mood == Mood.Asleep ? 1 : 0) - petNap) * MathF.Min(1, dt * 3); if (still) petNap = mood == Mood.Asleep ? 1 : 0; if (was == Mood.Asleep && mood == Mood.Happy && DateTime.Now.Hour is >= 23 or < 6 && was == Mood.Asleep) Award("reveil");
        petHopV -= 900 * dt; petHop += petHopV * dt; if (petHop <= 0) { petHop = 0; petHopV = 0; } if (mood == Mood.Dance && !still && petHop <= 0 && now - petBeat > 0.3 && BassNow > 0.35f) { petBeat = now; petHopV = 95; } if (still) petHop = 0;
        float breath = still ? 0 : (float)Math.Sin(now * (petNap > 0.5f ? 1.5 : 2.4) % (2 * Math.PI)) * 0.7f, x = petFeet.X, y = petFeet.Y + (loose ? 0 : (1 - e) * 44 * S) - petHop * S; float nap = petNap, z = loose ? e : 1; // loin de la barre, elle grandit sur place
        GlassShape Part(float cx, float top, float w, float h, float r, float melt) => new(x + (cx - w / 2) * S * z, y + top * S * z, w * S * z, h * S * z, r * S * z) { Melt = melt * S * z }; float head = -34 + 11 * nap - breath * 0.6f, lean = -4 * nap;
        scene.Shapes.Add(Part(4, -15 - breath * 0.5f, 34 + breath, 16, 8, 9)); scene.Shapes.Add(Part(lean, head, 29, 23, 11, 3.5f)); float sad = mood == Mood.Worried ? 3.5f : 0;
        var (ew, eh, er, ex, ey) = settings.Pet switch { "lapin" => (6.5f, 21f, 3.2f, 6f, -16f), "ours" => (10f, 10f, 5f, 10.5f, -4f), _ => (12f, 15f, 1.8f, 8.6f, -8f) }; float point = settings.Pet == "chat" ? 0.8f : 0; scene.Shapes.Add(Part(lean - ex, head + ey + sad, ew, eh, er, 2.2f) with { Taper = point }); scene.Shapes.Add(Part(lean + ex, head + ey + sad, ew, eh, er, 2.2f) with { Taper = point });
        petFace = loose ? new(x + (lean - 14.5f) * S * z, y + head * S * z, 29 * S * z, 23 * S * z) : default; petHead = new(x + (lean - 15) * S, y + (head - 6) * S, 30 * S, 30 * S); petBlink = still ? 0 : (float)(now % 4.3); petAt = (x + lean * S, y + (head + 11.5f) * S);
        // Caresse : la souris passe et repasse sur sa tete.
        if (petHead.Contains(p)) { petStir += MathF.Abs(p.X - petLast.X) + MathF.Abs(p.Y - petLast.Y); if (petStir > 60 * S && now - petStrokeAt > 0.7) { petStir = 0; petStrokeAt = petHappy = now; Award("chat"); } } else petStir = 0; petLast = p;
    }
    (float X, float Y) petAt;
    void PaintPet(Color4 ink) {
        if (petHead.Width <= 0) return; float a = Math.Clamp((Fade(petOut) - 0.4f) / 0.6f, 0, 1); if (petFace.Width > 0) paint.Fill(petFace, 11 * S, st.Glass.Theme > 0.5f ? new(1, 1, 1, 0.3f * a) : new(0.04f, 0.05f, 0.08f, 0.3f * a)); ink = ink with { A = a }; var (x, y) = petAt; var p = Pointer; float dx = p.X - x, dy = p.Y - y, d = MathF.Max(1, MathF.Sqrt(dx * dx + dy * dy)), far = MathF.Min(1, d / (60 * S)), lx = dx / d * 1.7f * far * S, ly = dy / d * 1.3f * far * S;
        for (int i = -1; i <= 1; i += 2) {
            float ex = x + i * 6 * S; if (mood == Mood.Happy) { paint.Path([new(ex - 3 * S, y + 1.2f * S), new(ex, y - 1.8f * S), new(ex + 3 * S, y + 1.2f * S)], 1.7f * S, ink); continue; }
            if (petNap > 0.5f || petBlink < 0.12f) { paint.Path([new(ex - 2.8f * S, y), new(ex, y + 1.1f * S), new(ex + 2.8f * S, y)], 1.6f * S, ink); continue; } float r = (mood == Mood.Worried ? 2.6f : 2.2f) * S; paint.Fill(new(ex + lx - r, y + ly - r * 1.15f, 2 * r, 2.3f * r), r, ink);
        }
        float m = y + 4.6f * S; if (settings.Pet == "chat") paint.Path(mood == Mood.Worried ? [new(x - 2.2f * S, m + 0.9f * S), new(x, m - 0.3f * S), new(x + 2.2f * S, m + 0.9f * S)] : [new(x - 3 * S, m - 0.7f * S), new(x - 1.5f * S, m + 0.7f * S), new(x, m - 0.5f * S), new(x + 1.5f * S, m + 0.7f * S), new(x + 3 * S, m - 0.7f * S)], 1.2f * S, ink); else paint.Fill(new(x - 1.5f * S, m - 1 * S, 3 * S, 2.2f * S), 1.1f * S, ink);
        if (settings.PetWear == "noeud") { float by = y + 11.5f * S; paint.Path([new(x - 6 * S, by - 3 * S), new(x, by), new(x - 6 * S, by + 3 * S)], 0, new(0.86f, 0.2f, 0.24f, a), true); paint.Path([new(x + 6 * S, by - 3 * S), new(x, by), new(x + 6 * S, by + 3 * S)], 0, new(0.86f, 0.2f, 0.24f, a), true); }
        else if (settings.PetWear == "lunettes") { for (int i = -1; i <= 1; i += 2) paint.Outline(new(x + i * 6 * S - 4.6f * S, y - 4.2f * S, 9.2f * S, 8.4f * S), 4 * S, 1.5f * S, ink); paint.Fill(new(x - 1.4f * S, y - 1.2f * S, 2.8f * S, 1.5f * S), 0, ink); }
        else if (settings.PetWear == "casque") { var arc = new PointF[13]; for (int i = 0; i < 13; i++) { float t = MathF.PI * (1 + i / 12f); arc[i] = new(x + 15 * S * MathF.Cos(t), y + 1 * S + 14 * S * MathF.Sin(t)); } paint.Path(arc, 2 * S, new(0.86f, 0.2f, 0.24f, a)); for (int i = -1; i <= 1; i += 2) paint.Fill(new(x + i * 15 * S - 3 * S, y - 4 * S, 6 * S, 10 * S), 3 * S, new(0.86f, 0.2f, 0.24f, a)); }
        else if (settings.PetWear == "couronne") { float cy = y - 11 * S; paint.Path([new(x - 6 * S, cy), new(x - 6.5f * S, cy - 6 * S), new(x - 3 * S, cy - 3 * S), new(x, cy - 7 * S), new(x + 3 * S, cy - 3 * S), new(x + 6.5f * S, cy - 6 * S), new(x + 6 * S, cy)], 0, new(0.95f, 0.76f, 0.28f, a), true); }
    }
    bool PetDown(PointF p) {
        if (dropShape.W > 0 && RectangleF.Inflate(Rect(dropShape), 5 * S, 5 * S).Contains(p) && !layout.Bar.Contains(p.X, p.Y)) { ClosePanel(); holdingDrop = true; bounced = 0; dropHigh = false; drop.Grab(p); Native.SetCapture(st.Win.Handle); return true; }
        if (petHead.Width > 0 && petHead.Contains(p)) { pressPet = true; petPressAt = p; petOff = new(p.X - petFeet.X, p.Y - petFeet.Y); Native.SetCapture(st.Win.Handle); return true; } return false;
    }
    bool PetUp(bool click = true) {
        if (pressPet) { pressPet = false; if (holdingPet && click) LeavePet(Pointer); else if (holdingPet) { holdingPet = false; petEase = true; /* souris reprise par Windows : elle retourne d'ou elle vient */ } else if (click) { petHappy = Stage.Now; petHopV = 150; } if (click) Native.ReleaseCapture(); return true; }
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
        rows.Add(new() { Header = true, Text = L.T("Prends-la à la souris pour la déplacer") });
        rows.Add(new() { Text = L.T("Place"), Glyph = "\uE7C2", Detail = settings.PetPlaced ? L.T("Remettre") : L.T("D'origine"), Click = () => { settings.PetPlaced = settings.PetFree = false; petEase = true; dirtySettings = true; panel?.Update(); } });
        if (PetAway) rows.Add(Toggle(L.T("Reste sans la barre"), "\uE718", () => settings.PetStay, v => settings.PetStay = v));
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
