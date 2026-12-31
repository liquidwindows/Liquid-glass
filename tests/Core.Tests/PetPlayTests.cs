using LiquidWindows.Core;

public class PetPlayTests {
    public static TheoryData<string, float, float, int> All() { var d = new TheoryData<string, float, float, int>(); foreach (var pet in new[] { "chat", "lapin", "ours" }) foreach (var (lo, hi) in new[] { (-220f, 220f), (-20f, 260f), (-240f, 0f), (-70f, 70f) }) for (int seed = 1; seed < 6; seed++) d.Add(pet, lo, hi, seed); return d; }
    [Theory] [MemberData(nameof(All))] public void Joue_sans_sauter_ni_sortir_puis_rentre(string pet, float lo, float hi, int seed) {
        var g = new PetPlay(pet, lo, hi, 25, 1, seed); float px = g.X, py = g.Y, bx = g.BallX, by = g.BallY, secs = 0; var seen = new HashSet<PetPlay.Act>();
        for (; secs < 60 && !g.Done; secs += 1 / 120f) {
            g.Step(1 / 120f); seen.Add(g.Now); string at = $"{pet} {lo}..{hi} n{seed} {secs:F2}s {g.Now} : {g.X:F1},{g.Y:F1} balle {g.BallX:F1},{g.BallY:F1}";
            Assert.True(float.IsFinite(g.X + g.Y + g.BallX + g.BallY + g.Turn + g.Face + g.Crouch), at); Assert.True(g.X >= lo - 0.1f && g.X <= hi + 0.1f, at); Assert.True(g.BallX >= lo - 0.1f && g.BallX <= hi + 0.1f, at); Assert.True(g.Y >= 0 && g.BallY >= g.Radius - 0.6f, at);
            Assert.True(MathF.Abs(g.X - px) < 7 && MathF.Abs(g.Y - py) < 8, "saute " + at); if (g.Size > 0.05f) Assert.True(MathF.Abs(g.BallX - bx) < 9 && MathF.Abs(g.BallY - by) < 9, "balle " + at); (px, py, bx, by) = (g.X, g.Y, g.BallX, g.BallY);
        }
        Assert.True(g.Done, $"{pet} ne finit pas ({g.Now})"); Assert.InRange(secs, 24, 45); Assert.Equal(0, g.X, 0); Assert.Equal(0, g.Y); Assert.Equal(0, g.Size);
        PetPlay.Act[] own = pet switch { "lapin" => [PetPlay.Act.Juggle], "ours" => [PetPlay.Act.Mount, PetPlay.Act.Roll, PetPlay.Act.Fall], _ => [PetPlay.Act.Stalk, PetPlay.Act.Leap, PetPlay.Act.Bat] }; foreach (var a in own) Assert.Contains(a, seen);
    }
    [Fact] public void Chacun_son_jeu() { HashSet<PetPlay.Act> Of(string pet) { var g = new PetPlay(pet, -200, 200, 20); var s = new HashSet<PetPlay.Act>(); while (!g.Done) { g.Step(1 / 60f); s.Add(g.Now); } s.Remove(PetPlay.Act.Home); s.Remove(PetPlay.Act.Wait); return s; } Assert.Empty(Of("chat").Intersect(Of("lapin"))); Assert.Empty(Of("chat").Intersect(Of("ours"))); Assert.Empty(Of("lapin").Intersect(Of("ours"))); }
    [Fact] public void Le_lapin_garde_la_balle_en_l_air() { var g = new PetPlay("lapin", -200, 200, 20); float low = 999; while (g.Now == PetPlay.Act.Juggle) { g.Step(1 / 60f); if (g.Now == PetPlay.Act.Juggle) low = MathF.Min(low, g.BallY); } Assert.True(low > 50, $"{low}"); }
    [Fact] public void L_ours_tient_sur_le_ballon() { var g = new PetPlay("ours", -200, 200, 20); while (g.Now != PetPlay.Act.Roll) g.Step(1 / 60f); while (g.Now == PetPlay.Act.Roll) { Assert.InRange(g.Y, 25, 41); Assert.True(MathF.Abs(g.X - g.BallX) < 12); g.Step(1 / 60f); } }
    [Theory] [InlineData(1 / 20f)] [InlineData(1 / 240f)] public void Meme_lent_il_finit(float dt) { foreach (var pet in new[] { "chat", "lapin", "ours" }) { var g = new PetPlay(pet, -120, 180, 15, 0.6f); float s = 0; while (!g.Done && s < 90) { g.Step(dt); s += dt; } Assert.True(g.Done); } }
    [Fact] public void Quand_elle_joue() {
        Assert.False(PlayRule.Starts(true, 60, 59, -1)); Assert.True(PlayRule.Starts(true, 60, 60, -1)); Assert.False(PlayRule.Starts(false, 60, 90, -1)); Assert.False(PlayRule.Starts(true, 60, 100, 90)); Assert.True(PlayRule.Starts(true, 60, 151, 90)); Assert.False(PlayRule.Starts(true, 30, 100, 60)); Assert.False(PlayRule.Starts(true, 60, 4000, -1));
        Assert.Equal(60, PlayRule.Next(PlayRule.Delays, 30)); Assert.Equal(30, PlayRule.Next(PlayRule.Delays, 600));
    }
    /// Tient la balle en (x, y) pendant `secs` ; rend les coups donnes et la hauteur du plus haut saut.
    static (int Taps, float High) Tempt(PetPlay g, float x, float y, float secs) { int taps = 0; float high = 0, py = g.Y, px = g.X; for (float s = 0; s < secs; s += 1 / 60f) { g.Hold(x, y, 13); g.Step(1 / 60f); if (g.TakeTap() is var (a, b) && (a != 0 || b != 0)) taps++; Assert.True(MathF.Abs(g.Y - py) < 14 && MathF.Abs(g.X - px) < 9, $"saute {g.Now} {px},{py} -> {g.X},{g.Y}"); Assert.InRange(g.X, -300, 300); (px, py) = (g.X, g.Y); high = MathF.Max(high, g.Y); } return (taps, high); }
    [Theory] [InlineData("chat")] [InlineData("lapin")] [InlineData("ours")] public void On_approche_la_balle_il_veut_l_attraper(string pet) {
        var g = new PetPlay(pet, -300, 300, 25); var up = Tempt(g, 90, 95, 4); Assert.InRange(g.X, 60, 115); Assert.True(up.High > 4, $"{up.High}"); if (pet != "ours") Assert.True(up.Taps > 1, $"{up.Taps}"); if (pet != "lapin") Assert.True(Tempt(g, 60, 30, 2).Taps > 1);
        Tempt(g, 900, 700, 1.0f); Assert.Equal(PetPlay.Act.Tease, g.Now); for (int i = 0; i < 900 && !g.Done; i++) { g.Hold(900, 700, 13); g.Step(1 / 60f); } Assert.True(g.Done); Assert.Equal(0, g.X, 0);
    }
    [Theory] [InlineData("chat")] [InlineData("lapin")] [InlineData("ours")] public void On_la_lache_il_joue_avec(string pet) {
        for (int seed = 1; seed < 8; seed++) { var g = new PetPlay(pet, -300, 300, 15, 1, seed); Tempt(g, 70, 100, 1.3f); Assert.True(g.Reaches(70, 100, 13)); g.Take(70, 100, 500 - 150 * seed, 200, 13); var seen = new HashSet<PetPlay.Act>(); float s = 0, py = g.Y, by = g.BallY, bx = g.BallX; while (!g.Done && s < 45) { g.Step(1 / 60f); s += 1 / 60f; seen.Add(g.Now); Assert.True(MathF.Abs(g.Y - py) < 16, $"{pet} {seed} {g.Now} {py} -> {g.Y}"); if (g.Now != PetPlay.Act.Home) Assert.True(MathF.Abs(g.BallY - by) < 17 && MathF.Abs(g.BallX - bx) < 17, $"balle {pet} {seed} {g.Now} {bx},{by} -> {g.BallX},{g.BallY}"); (py, by, bx) = (g.Y, g.BallY, g.BallX); } Assert.True(g.Done, $"{pet} {seed} {g.Now}"); Assert.Contains(pet switch { "lapin" => PetPlay.Act.Juggle, "ours" => PetPlay.Act.Roll, _ => PetPlay.Act.Bat }, seen); }
    }
    [Fact] public void Trop_loin_elle_ne_la_prend_pas() { var g = new PetPlay("chat", -300, 300, 15); Assert.False(g.Reaches(310, 50, 13)); Assert.False(g.Reaches(280, 50, 13)); Assert.False(g.Reaches(50, 600, 13)); Assert.False(g.Reaches(50, -40, 13)); }
    [Fact] public void La_goutte_pretee_puis_rendue() { var d = new Droplet(); var home = new System.Drawing.PointF(500, 1000); var area = new System.Drawing.RectangleF(20, 20, 1880, 1040); d.Step(0.016f, default, home, area, 1); d.Carry(new(700, 800)); d.Step(0.016f, default, home, area, 1); Assert.Equal(700, d.At.X); d.Leave(); for (int i = 0; i < 200; i++) d.Step(1 / 60f, default, home, area, 1); Assert.Equal(Droplet.Mode.Home, d.State); d.Leave(); Assert.Equal(Droplet.Mode.Home, d.State); }
}
