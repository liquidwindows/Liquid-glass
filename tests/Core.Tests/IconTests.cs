public class IconTests {
    static byte[] Fill(int n, Func<int, int, (int B, int G, int R, int A)> f) { var d = new byte[n * n * 4]; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { var c = f(x, y); int i = (y * n + x) * 4; d[i] = (byte)c.B; d[i + 1] = (byte)c.G; d[i + 2] = (byte)c.R; d[i + 3] = (byte)c.A; } return d; }
    [Fact] public void Bord_a_moitie_transparent_est_melange() { var o = IconPixels.Prepare(Fill(8, (x, _) => (0, 0, 255, x == 0 ? 128 : 255)), 8, 8); Assert.Equal(128, o[2]); Assert.Equal(128, o[3]); Assert.Equal(255, o[4 + 2]); }
    [Fact] public void Image_deja_melangee_reste_intacte() { var s = Fill(8, (x, _) => (0, 0, x == 0 ? 100 : 255, x == 0 ? 128 : 255)); Assert.Equal(s, IconPixels.Prepare(s, 8, 8)); }
    [Fact] public void Reduction_garde_la_moyenne() { var o = IconPixels.Prepare(Fill(8, (x, _) => x % 2 == 0 ? (0, 0, 0, 255) : (200, 200, 200, 255)), 8, 4); Assert.All(o.Where((_, i) => i % 4 != 3), v => Assert.Equal(100, v)); }
    [Fact] public void Petite_icone_perdue_au_milieu_est_agrandie() { var o = IconPixels.Prepare(Fill(256, (x, y) => x is >= 104 and < 152 && y is >= 104 and < 152 ? (10, 20, 30, 255) : (0, 0, 0, 0)), 256, 128); Assert.Equal(255, o[3]); Assert.Equal(255, o[^1]); }
    [Fact] public void Icone_vide_ne_casse_rien() => Assert.All(IconPixels.Prepare(new byte[8 * 8 * 4], 8, 4), v => Assert.Equal(0, v));
    [Fact] public void Reconnait_la_feuille_blanche() {
        var sheet = Fill(16, (x, y) => x is > 3 and < 12 ? (250, 250, 250, 255) : (0, 0, 0, 0)); var close = (byte[])sheet.Clone(); for (int i = 0; i < 40; i++) close[i * 7] ^= 1; Assert.True(IconPixels.Same(sheet, close));
        Assert.False(IconPixels.Same(sheet, Fill(16, (x, y) => x is > 3 and < 12 ? (200, 90, 40, 255) : (0, 0, 0, 0)))); Assert.False(IconPixels.Same(sheet, new byte[8])); Assert.False(IconPixels.Same([], []));
    }
}
