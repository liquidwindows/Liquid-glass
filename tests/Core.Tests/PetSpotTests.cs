using System.Drawing;
using LiquidWindows.Core;

public class PetSpotTests {
    static readonly RectangleF Bar = new(400, 980, 1000, 77); static readonly SizeF Screen = new(1920, 1080);
    [Fact] public void Posee_sur_la_barre_seulement_tout_pres() {
        Assert.True(PetSpot.OnBar(new(700, 975), Bar, 1)); Assert.True(PetSpot.OnBar(new(700, 1040), Bar, 1)); Assert.True(PetSpot.OnBar(new(700, 940), Bar, 1));
        Assert.False(PetSpot.OnBar(new(700, 900), Bar, 1)); Assert.False(PetSpot.OnBar(new(200, 1040), Bar, 1)); Assert.False(PetSpot.OnBar(new(1700, 1040), Bar, 1));
    }
    [Fact] public void Le_long_de_la_barre_aller_retour() { foreach (var x in new[] { 500f, 900, 1370 }) Assert.Equal(x, PetSpot.BarX(PetSpot.Along(x, Bar, 1, 95), Bar, 1, 95), 1); Assert.Equal(495, PetSpot.BarX(PetSpot.Along(410, Bar, 1, 95), Bar, 1, 95), 1); Assert.Equal(1376, PetSpot.BarX(1, Bar, 1, 95), 1); }
    [Fact] public void Suit_la_largeur_de_la_barre() { float f = PetSpot.Along(1376, Bar, 1, 0); Assert.Equal(1576, PetSpot.BarX(f, Bar with { Width = 1200 }, 1, 0), 1); }
    [Theory] [InlineData(960, 500)] [InlineData(30, 70)] [InlineData(1890, 1070)] public void Sur_l_ecran_aller_retour(float x, float y) { var (fx, fy) = PetSpot.From(new(x, y), Screen, 1); var p = PetSpot.At(fx, fy, Screen, 1); Assert.Equal(x, p.X, 1); Assert.Equal(y, p.Y, 1); }
    [Theory] [InlineData(-500, -500)] [InlineData(9000, 9000)] public void Jamais_hors_de_l_ecran(float x, float y) { foreach (float s in new[] { 1f, 1.75f }) { var (fx, fy) = PetSpot.From(new(x, y), Screen, s); var p = PetSpot.At(fx, fy, Screen, s); Assert.InRange(p.X, 24 * s, 1920 - 24 * s); Assert.InRange(p.Y, 66 * s, 1080); } }
    [Fact] public void Place_absurde_ramenee() { var s = new Settings { PetX = float.NaN, PetY = 8 }; s.Clamp(); Assert.Equal((0.5f, 1f), (s.PetX, s.PetY)); Assert.False(new Settings().PetPlaced); Assert.True(new Settings().PetStay); }
    [Fact] public void La_place_ne_se_partage_pas() => Assert.DoesNotContain("PetX", Style.Export(new Settings { PetPlaced = true }, true, true));
}
