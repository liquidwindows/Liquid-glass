using System.Drawing;
using LiquidWindows.Core;
using Xunit;

public class OrderTests {
    static AppEntry E(string id) => new(id, id, false, null, []);
    static string Ids(IReadOnlyList<AppEntry> l) => string.Join("", l.Select(e => e.AppId));
    [Fact] public void Sans_ordre_rien_ne_change() => Assert.Equal("abc", Ids(AppOrder.Arrange([E("a"), E("b"), E("c")], null)));
    [Fact] public void Les_nouvelles_applis_vont_a_la_fin() => Assert.Equal("caxy", Ids(AppOrder.Arrange([E("a"), E("x"), E("y"), E("c")], ["C", "b", "a"])));
    [Theory, InlineData(0, 2, "bca"), InlineData(2, 0, "cab"), InlineData(1, 1, "abc"), InlineData(0, 9, "bca")] public void Deplacer(int from, int to, string want) => Assert.Equal(want, string.Join("", AppOrder.Move(null, ["a", "b", "c"], from, to)));
    [Fact] public void Une_appli_fermee_garde_sa_place() => Assert.Equal("bza", string.Join("", AppOrder.Move(["a", "z", "b"], ["a", "b"], 0, 1)));
}
public class BadgeTests {
    [Theory, InlineData("(3) Discord", 3), InlineData("(99+) WhatsApp", 99), InlineData("• Discord | general", -1), InlineData("Nouveau dossier (2)", 0), InlineData("(2024) film.mp4x", 0), InlineData("(abc) x", 0), InlineData("()", 0), InlineData("", 0), InlineData("(-3) x", 0)]
    public void Lit_le_nombre_au_debut_du_titre(string t, int n) => Assert.Equal(n, Badge.Count(t));
}
public class CalendarTests {
    [Fact] public void Decembre_2026() { var w = MonthGrid.Weeks(2026, 12); Assert.Equal(5, w.Length); Assert.Equal(new DateOnly(2026, 11, 30), w[0][0]); Assert.Equal(new DateOnly(2027, 1, 3), w[4][6]); }
    [Fact] public void Tous_les_mois_sont_entiers() { for (int m = 0; m < 240; m++) { int y = 2020 + m / 12, k = m % 12 + 1; var d = MonthGrid.Weeks(y, k).SelectMany(x => x).ToArray(); Assert.Equal(DateTime.DaysInMonth(y, k), d.Count(x => x.Month == k && x.Year == y)); Assert.All(d.Chunk(7), x => Assert.Equal(DayOfWeek.Monday, x[0].DayOfWeek)); } }
    [Theory, InlineData(59.2, "1:00"), InlineData(0, "0:00"), InlineData(-4, "0:00"), InlineData(3661, "1:01:01")] public void Minuteur(double s, string t) => Assert.Equal(t, Countdown.Text(TimeSpan.FromSeconds(s)));
}
public class ThemeTests {
    [Fact] public void Aller_retour_sans_rien_de_personnel() {
        var a = new Settings { Theme = "neon", ThemeHue = 0.2f, Blur = 2, Note = "secret", City = null, PlayerTint = true }; var f = ThemeFile.Export(a); Assert.DoesNotContain("secret", f); var b = new Settings { Note = "a moi" };
        Assert.True(ThemeFile.Import(f, b)); Assert.Equal(("neon", 0.2f, 2f, true, "a moi"), (b.Theme, b.ThemeHue, b.Blur, b.PlayerTint, b.Note));
    }
    [Theory, InlineData("{}"), InlineData("null"), InlineData("pas du json"), InlineData("{\"App\":\"Autre\"}"), InlineData("[]")] public void Un_autre_fichier_est_refuse(string t) { var s = new Settings { Theme = "clair" }; Assert.False(ThemeFile.Import(t, s)); Assert.Equal("clair", s.Theme); }
    [Fact] public void Valeurs_absurdes_ramenees() { var s = new Settings(); Assert.True(ThemeFile.Import("{\"App\":\"Liquid Windows\",\"Theme\":\"x\",\"Size\":900,\"Hue\":-4,\"Effect\":null}", s)); Assert.Equal(("verre", 1.3f, 0f, "vague"), (s.Theme, s.Size, s.ThemeHue, s.BassMode)); }
}
public class SpotTests {
    static readonly SizeF Area = new(1920, 1080), Size = new(250, 70);
    [Fact] public void Aller_retour() { var f = PlayerSpot.From(new(700, 400), Area, Size, 1.25f, true); var p = PlayerSpot.At(f.X, f.Y, Area, Size, 1.25f); Assert.Equal(700, p.X, 0); Assert.Equal(400, p.Y, 0); }
    [Fact] public void Aimante_aux_bords_et_reste_a_l_ecran() { Assert.Equal((0f, 1f), PlayerSpot.From(new(30, 5000), Area, Size, 1.25f, true)); var big = new SizeF(400, 96); var p = PlayerSpot.At(1, 1, Area, big, 1.25f); Assert.True(p.X + 400 <= 1920 && p.Y + 96 <= 1080); }
    [Fact] public void Options_au_depart() { var s = new Settings(); Assert.False(s.PlayerFull); Assert.False(s.Clipboard); Assert.False(s.PlayerPlaced); Assert.True(s.GameMode); }
}
