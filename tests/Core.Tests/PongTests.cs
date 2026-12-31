using System.Drawing;
using LiquidWindows.Core;

public class PongTests {
    static Pong Play(Func<Pong, float> mouse, int level = 1, int to = 3, float secs = 400, float speed = 1, float s = 1) { var g = new Pong(level, to, speed, 1); for (float t = 0; t < secs && !g.Finished; t += 1 / 60f) { g.Step(1 / 60f, mouse(g), 1920, 1080, s); Assert.InRange(g.Ball.Y, 0, 1080); Assert.InRange(g.Ball.X, -100, 2020); } return g; }
    [Fact] public void Personne_a_gauche_la_musique_gagne() { var g = Play(_ => 60); Assert.True(g.Finished); Assert.False(g.Won); Assert.Equal(3, g.Music); }
    [Theory] [InlineData(0)] [InlineData(1)] [InlineData(2)] public void Un_bon_joueur_peut_gagner(int level) { int n = 0; var g = Play(p => p.Ball.Y + 80 * MathF.Sin(n++ * 0.13f), level); Assert.True(g.Won, $"{g.You} - {g.Music}"); }
    [Fact] public void Le_chat_accelere_et_prend_de_l_angle() { var g = new Pong(1, 5, 1, 1); float first = 0, fast = 0; int n = 0; for (int i = 0; i < 60 * 40; i++) { g.Step(1 / 60f, g.Ball.Y + 70 * MathF.Sin(n++ * 0.1f), 1920, 1080, 1); float v = MathF.Sqrt(g.V.X * g.V.X + g.V.Y * g.V.Y); if (first == 0) first = v; fast = MathF.Max(fast, v); } Assert.True(fast > first * 1.2f); Assert.True(fast <= Pong.Fastest + 1); Assert.True(g.Best > 3); }
    [Fact] public void Chaque_choc_n_est_dit_qu_une_fois() { var g = new Pong(1, 5, 1, 1); for (int i = 0; i < 2000; i++) { g.Step(1 / 60f, g.Ball.Y, 1920, 1080, 1); var t = g.TakeTouch(); if (t.What == Pong.Touch.None) continue; Assert.Equal(Pong.Touch.Paddle, t.What); Assert.Equal(-1, t.X); Assert.Equal(Pong.Touch.None, g.TakeTouch().What); return; } Assert.Fail("aucun choc"); }
    [Fact] public void Rapide_il_ne_traverse_pas() { var g = Play(p => p.Ball.Y, 2, 11, 60, 1.8f, 1.75f); Assert.Equal(0, g.Music); }
    [Fact] public void Reglages_absurdes_ramenes() { var s = new Settings { PetBounce = float.NaN, PetJelly = 9, PetWeight = -1, PetMusic = "x", PetNod = 9, PongLevel = 9, PongTo = 0, PongSpeed = float.PositiveInfinity, PongSize = 0 }; s.Clamp(); Assert.Equal((0.65f, 1.5f, 0.3f, "tete", 2f, 2, 1, 1f, 0.6f), (s.PetBounce, s.PetJelly, s.PetWeight, s.PetMusic, s.PetNod, s.PongLevel, s.PongTo, s.PongSpeed, s.PongSize)); }
    [Fact] public void La_balle_part_de_la_mascotte_sans_sauter() { var g = new Pong(1, 5, 1, 1) { From = new(1700, 950) }; PointF was = new(1700, 950); for (int i = 0; i < 70; i++) { g.Step(1 / 60f, 500, 1920, 1080, 1); float d = MathF.Abs(g.Ball.X - was.X) + MathF.Abs(g.Ball.Y - was.Y); Assert.True(d < 45, $"{i} : {d}"); was = g.Ball; } Assert.NotEqual(0, g.V.X); }
}
