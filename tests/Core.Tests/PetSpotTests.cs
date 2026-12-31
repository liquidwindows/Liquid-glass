using System.Drawing;
using LiquidWindows.Core;

public class PetSpotTests {
    static readonly RectangleF Bar = new(400, 980, 1000, 77);
    [Fact] public void Au_dessus_de_la_barre() { Assert.True(PetSpot.OnBar(700, Bar, 1)); Assert.True(PetSpot.OnBar(1410, Bar, 1)); Assert.False(PetSpot.OnBar(300, Bar, 1)); Assert.False(PetSpot.OnBar(1500, Bar, 1)); }
    [Fact] public void Le_long_de_la_barre_aller_retour() { foreach (var x in new[] { 500f, 900, 1370 }) Assert.Equal(x, PetSpot.BarX(PetSpot.Along(x, Bar, 1, 95), Bar, 1, 95), 1); Assert.Equal(495, PetSpot.BarX(PetSpot.Along(410, Bar, 1, 95), Bar, 1, 95), 1); Assert.Equal(1376, PetSpot.BarX(1, Bar, 1, 95), 1); }
    [Fact] public void Suit_la_largeur_de_la_barre() { float f = PetSpot.Along(1376, Bar, 1, 0); Assert.Equal(1576, PetSpot.BarX(f, Bar with { Width = 1200 }, 1, 0), 1); }
    [Theory] [InlineData(960, 960)] [InlineData(-500, 24)] [InlineData(9000, 1896)] public void Le_long_du_bas_de_l_ecran(float x, float seen) => Assert.Equal(seen, PetSpot.GroundX(PetSpot.Ground(x, 1920, 1), 1920, 1), 1);
    [Fact] public void Place_absurde_ramenee() { var s = new Settings { PetX = float.NaN }; s.Clamp(); Assert.Equal(0.5f, s.PetX); Assert.False(new Settings().PetPlaced); Assert.True(new Settings().PetStay); }
    [Fact] public void La_place_ne_se_partage_pas() => Assert.DoesNotContain("PetX", Style.Export(new Settings { PetPlaced = true }, true, true));
}

public class PetBodyTests {
    const float Floor = 1000; static readonly PointF Spot = new(500, Floor);
    static PetBody Put() { var b = new PetBody(); b.Place(Spot); return b; }
    /// Fait tourner le temps ; rend l'ecrasement le plus fort et le nombre de secondes avant l'arret.
    static (float Low, float Secs) Run(PetBody b, float secs, PointF goal, float floor = Floor, float s = 1, float dt = 1 / 60f) { float low = 0, last = 0; for (float t = 0; t < secs; t += dt) { b.Step(dt, goal, floor, 24, 1896, s); low = MathF.Min(low, b.Squash); if (b.Moving) last = t; } return (low, last); }
    static PetBody DropFrom(PointF p, float s = 1, float dt = 1 / 60f) { var b = Put(); b.Grab(); Run(b, 2, p, Floor, s, dt); b.Release(); return b; }
    [Fact] public void Posee_elle_ne_bouge_pas() { var b = Put(); Run(b, 1, Spot); Assert.False(b.Moving); Assert.Equal(Spot, b.At); Assert.False(b.TakeLanding()); }
    [Fact] public void Lachee_en_l_air_elle_retombe_et_se_calme() {
        var b = DropFrom(new(700, 300)); Assert.Equal(300, b.At.Y, 0); var (low, secs) = Run(b, 6, new(700, Floor)); Assert.Equal(PetBody.Mode.Rest, b.State); Assert.Equal(Floor, b.At.Y, 1); Assert.True(low < -0.2f, $"{low}"); Assert.InRange(secs, 0.8f, 5); Assert.False(b.Moving); Assert.True(b.TakeLanding()); Assert.False(b.TakeLanding()); Assert.True(b.TakeImpact() > 1500); Assert.Equal(0, b.TakeImpact());
    }
    [Fact] public void Elle_rebondit() { var b = DropFrom(new(700, 300)); bool hit = false; float up = 0; for (int i = 0; i < 240; i++) { b.Step(1 / 60f, new(700, Floor), Floor, 24, 1896, 1); if (b.TakeImpact() > 0) hit = true; if (hit) up = MathF.Max(up, Floor - b.At.Y); } Assert.InRange(up, 100, 300); }
    [Fact] public void L_intensite_du_rebond_se_regle() { float Up(float bounce) { var b = DropFrom(new(700, 300)); b.Bounce = bounce; bool hit = false; float up = 0; for (int i = 0; i < 400; i++) { b.Step(1 / 60f, new(700, Floor), Floor, 24, 1896, 1); if (b.TakeImpact() > 0) hit = true; if (hit) up = MathF.Max(up, Floor - b.At.Y); } return up; } Assert.InRange(Up(0), 0, 1); Assert.True(Up(0.3f) > 20); Assert.True(Up(1) > 2 * Up(0.6f)); }
    [Fact] public void La_tete_marque_le_temps() { var b = Put(); b.Nod(1); float down = 0; for (int i = 0; i < 180; i++) { b.Step(1 / 60f, Spot, Floor, 24, 1896, 1); down = MathF.Max(down, b.Head.Y); } Assert.InRange(down, 3, 9); Assert.Equal(Spot, b.At); Assert.False(b.Moving); }
    [Fact] public void Secouee_son_ventre_suit_en_retard() { var b = Put(); b.Grab(); Run(b, 1, new(500, 500)); float far = 0; for (int i = 0; i < 60; i++) { b.Step(1 / 60f, new(500 + 120 * MathF.Sin(i * 0.4f), 500), Floor, 24, 1896, 1); far = MathF.Max(far, MathF.Abs(b.Belly.X)); Assert.InRange(MathF.Abs(b.Belly.X), 0, 16); } Assert.True(far > 6, $"{far}"); }
    [Fact] public void Lancee_elle_rebondit_sur_le_bord_sans_sortir() { var b = Put(); b.Grab(); for (int i = 0; i < 12; i++) b.Step(1 / 60f, new(500 + i * 120, 500), Floor, 24, 1896, 1); b.Release(); for (int i = 0; i < 300; i++) { b.Step(1 / 60f, new(b.At.X, Floor), Floor, 24, 1896, 1); Assert.InRange(b.At.X, 24, 1896); Assert.True(b.At.Y <= Floor + 0.01f); } Assert.Equal(PetBody.Mode.Rest, b.State); }
    [Fact] public void Le_sol_disparait_elle_tombe_le_sol_monte_elle_suit() { var b = Put(); Run(b, 2, new(500, 0), 1078); Assert.Equal(1078, b.At.Y, 1); Assert.True(b.TakeLanding()); Run(b, 2, new(500, 0), 980); Assert.Equal(980, b.At.Y, 1); Assert.Equal(PetBody.Mode.Rest, b.State); }
    [Fact] public void Lachee_sous_le_sol_elle_remonte() { var b = Put(); b.Grab(); Run(b, 2, new(700, 1050)); b.Release(); Run(b, 2, new(700, 0)); Assert.Equal(Floor, b.At.Y, 1); Assert.True(b.TakeLanding()); }
    [Fact] public void Un_saut_retombe_au_meme_endroit() { var b = Put(); b.Jump(300); float top = Floor; for (int i = 0; i < 120; i++) { b.Step(1 / 60f, Spot, Floor, 24, 1896, 1); top = MathF.Min(top, b.At.Y); } Assert.InRange(Floor - top, 8, 20); Assert.Equal(Spot, b.At); Assert.False(b.Moving); }
    [Theory] [InlineData(1 / 15f, 1)] [InlineData(1 / 144f, 1.75f)] [InlineData(1 / 240f, 2.5f)] public void Stable_a_toutes_les_vitesses(float dt, float s) { var b = DropFrom(new(700, 200), s, dt); Run(b, 8, new(700, Floor), Floor, s, dt); Assert.False(b.Moving); Assert.True(float.IsFinite(b.At.X + b.Head.X + b.Belly.Y + b.Squash)); Assert.Equal(Floor, b.At.Y, 1); }
    static readonly RectangleF Music = new(1000, 600, 300, 77);
    static (PetBody B, int What, float Far) Throw(PointF from, PointF push, int frames = 240, float floor = Floor, float bounce = 0.65f) { var b = Put(); b.Bounce = bounce; b.Grab(); Run(b, 2, from, floor); for (int i = 1; i <= 6; i++) b.Step(1 / 60f, new(from.X + push.X * i, from.Y + push.Y * i), floor, 24, 1896, 1); b.Release(); b.Solids = [Music]; int what = -1; float far = 0; for (int i = 0; i < frames; i++) { b.Step(1 / 60f, b.At, floor, 24, 1896, 1); var w = b.TakeWall(); if (w.What >= 0) what = w.What; far = MathF.Max(far, b.At.X); bool inside = b.At.X > Music.Left - PetBody.Half + 1 && b.At.X < Music.Right + PetBody.Half - 1 && b.At.Y > Music.Top + 3 && b.At.Y - PetBody.High < Music.Bottom - 1; Assert.False(inside, $"dans la barre : {b.At}"); } return (b, what, far); }
    [Fact] public void La_barre_de_musique_est_dure_de_cote() { var t = Throw(new(700, 640), new(60, 0)); Assert.Equal(0, t.What); Assert.True(t.Far <= Music.Left - PetBody.Half + 1, $"{t.Far}"); Assert.True(t.B.At.X < Music.Left - PetBody.Half - 5, $"{t.B.At}"); }
    [Fact] public void Et_par_dessous() { var t = Throw(new(1150, 900), new(0, -50)); Assert.Equal(0, t.What); Assert.Equal(Floor, t.B.At.Y, 0); }
    [Fact] public void Un_coin_la_repousse() { var b = Put(); b.Grab(); Run(b, 2, new(990, 400)); b.Release(); b.Solids = [Music]; for (int i = 0; i < 240; i++) b.Step(1 / 60f, b.At, Floor, 24, 1896, 1); Assert.True(b.At.X <= Music.Left - PetBody.Half + 1, $"{b.At}"); Assert.Equal(PetBody.Mode.Rest, b.State); }
    [Fact] public void Sans_obstacle_pas_de_mur() { var b = DropFrom(new(700, 300)); Run(b, 3, new(700, 0)); Assert.Equal(-1, b.TakeWall().What); }
}
