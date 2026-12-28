public class BarLayoutTests {
    static LayoutResult L(int apps, float scale = 1, float screen = 1920) => BarLayout.Compute(apps, new SizeF(screen * 0.96f, 700 * scale), screen, scale);
    [Fact] public void Centree_et_large_selon_les_applis() {
        var a = L(3); var b = L(8);
        Assert.Equal(1920 * 0.96f / 2, a.Bar.X + a.Bar.W / 2, 1); Assert.True(b.Bar.W > a.Bar.W); Assert.Equal(76.8f, a.Bar.H, 1);
        Assert.Equal(40, a.IconSize, 1);
    }
    [Theory, InlineData(5), InlineData(25), InlineData(60)] public void Rien_n_est_perdu(int n) {
        var l = L(n); Assert.Equal(n, l.Icons.Count + l.Overflow); Assert.True(l.Bar.W <= 1920 * 0.92f + 1); Assert.Equal(l.Overflow > 0, l.More is not null);
    }
    [Fact] public void Les_icones_retrecissent_avant_de_deborder() {
        var sizes = Enumerable.Range(1, 60).Select(n => L(n)).ToList();
        Assert.Contains(sizes, l => l.IconSize < 40 && l.Overflow == 0);
        Assert.All(sizes, l => Assert.InRange(l.IconSize, 28, 40.01f));
        Assert.All(sizes.Where(l => l.Overflow > 0), l => Assert.Equal(28, l.IconSize, 1));
    }
    [Theory, InlineData(1f), InlineData(1.25f), InlineData(1.5f)] public void Zone_sous_la_souris(float scale) {
        var l = L(6, scale); PointF C(RectangleF r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);
        for (int i = 0; i < 6; i++) Assert.Equal(new HitTarget(HitKind.App, i), BarLayout.HitTest(l, C(l.Icons[i])));
        Assert.Equal(HitKind.Start, BarLayout.HitTest(l, C(l.Start)).Kind); Assert.Equal(HitKind.Status, BarLayout.HitTest(l, C(l.Status)).Kind);
        Assert.Equal(HitKind.None, BarLayout.HitTest(l, new(l.Bar.X - 5, l.Bar.Y)).Kind);
    }
    [Fact] public void Tout_tient_dans_la_barre() {
        foreach (var n in new[] { 0, 1, 20, 60 }) { var l = L(n, 1.25f);
            Assert.True(l.Start.Left >= l.Bar.X && l.Status.Right <= l.Bar.Right); Assert.All(l.Icons, r => Assert.True(r.Left >= l.Start.Right && r.Right <= l.Status.Left + 0.1f)); }
    }
}
