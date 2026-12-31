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
}
