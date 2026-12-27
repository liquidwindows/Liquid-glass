using System.Security.Cryptography;
using System.Text;

public class ResizeTests {
    static LayoutResult L(int apps, float width = 0, float left = 0, float right = 0, float scale = 1.25f) => BarLayout.Compute(apps, new SizeF(1920 * 0.96f, 700), 1920, scale, width, left, right);
    [Fact] public void La_largeur_choisie_est_respectee_et_centree() {
        var l = L(6, 900); Assert.Equal(900 * 1.25f, l.Bar.W, 1); Assert.Equal(1920 * 0.96f / 2, l.Bar.X + l.Bar.W / 2, 1); Assert.Equal(L(6).Icons[0].Width, l.Icons[0].Width, 1); Assert.Equal(l.Start.X - l.Bar.X, l.Status.X - l.Icons[^1].Right + 16 * 1.25f, 1);
    }
    [Theory, InlineData(100), InlineData(420), InlineData(700), InlineData(5000)] public void Rien_n_est_perdu_ni_ne_deborde(float width) {
        foreach (var n in new[] { 0, 3, 12, 40 }) { var l = L(n, width, 230, 290);
            Assert.Equal(n, l.Icons.Count + l.Overflow); Assert.True(l.Left!.Value.X >= 0 && l.Right!.Value.Right <= 1920 * 0.96f);
            Assert.All(l.Icons.Append(l.More ?? l.Start), r => Assert.True(r.Left >= l.Bar.X && r.Right <= l.Status.Left + 0.1f)); Assert.True(l.Left.Value.Right < l.Bar.X && l.Bar.Right < l.Right.Value.X); }
    }
    [Fact] public void Tirer_un_bord_suit_la_souris_des_deux_cotes() {
        var l = L(6, 800); float c = l.Bar.X + l.Bar.W / 2;
        Assert.Equal(1000, BarLayout.Resize(l, c + 625, 1.25f, 1400), 1); Assert.Equal(1000, BarLayout.Resize(l, c - 625, 1.25f, 1400), 1);
        Assert.Equal(1100, BarLayout.Resize(l, c + 9999, 1.25f, 1100), 1); Assert.Equal(BarLayout.MinWidth, BarLayout.Resize(l, c, 1.25f, 1100), 1);
    }
    [Fact] public void Zones_des_bords_et_des_gouttes() {
        var l = L(4, 0, 230, 290); float y = l.Bar.Y + 20; PointF C(RectangleF r) => new(r.X + r.Width / 2, y);
        Assert.Equal(new(HitKind.Grip, 0), BarLayout.HitTest(l, new(l.Bar.X + 3, y))); Assert.Equal(new(HitKind.Grip, 1), BarLayout.HitTest(l, new(l.Bar.Right - 3, y)));
        Assert.Equal(HitKind.Start, BarLayout.HitTest(l, C(l.Start)).Kind); Assert.Equal(HitKind.Widget, BarLayout.HitTest(l, new(l.Left!.Value.X + 30, y)).Kind);
        for (int i = 0; i < 4; i++) Assert.Equal(new(HitKind.Media, i), BarLayout.HitTest(l, C(l.Media![i])));
        Assert.Equal(HitKind.None, BarLayout.HitTest(l, new(l.Bar.Right + 5, y)).Kind);
    }
}
public class WeatherTests {
    [Fact] public void Lecture_de_la_meteo() {
        var w = Weather.Parse("""{"current":{"time":"2026-12-27T12:00","temperature_2m":-0.6,"apparent_temperature":-4.2,"weather_code":71,"is_day":1},"daily":{"time":["2026-12-27","2026-12-28"],"weather_code":[71,3],"temperature_2m_max":[2.5,6.1],"temperature_2m_min":[-3.4,0]}}""");
        Assert.Equal((-1, -4, 71, true), (w.Temp, w.Feels, w.Code, w.IsDay)); Assert.Equal(new Day(new(2026, 12, 28), 3, 0, 6), w.Days[1]); Assert.Equal("Neige", Weather.Describe(71).Text);
    }
    [Fact] public void Villes_trouvees_ou_non() {
        Assert.Empty(Weather.ParseCities("""{"generationtime_ms":0.5}"""));
        Assert.Equal(new City("Lyon", "Auvergne, France", 45.75, 4.85), Weather.ParseCities("""{"results":[{"name":"Lyon","latitude":45.75,"longitude":4.85,"admin1":"Auvergne","country":"France"}]}""")[0]);
    }
    [Fact] public void Coordonnees_arrondies_et_point_decimal() => Assert.Contains("latitude=48.86&longitude=2.35&", Weather.Url(new("Paris", "", 48.85661, 2.35222)));
}
public class UpdateTests : IDisposable {
    readonly string dir = Directory.CreateTempSubdirectory("lwmaj").FullName; public void Dispose() => Directory.Delete(dir, true);
    static Release Make(ECDsa k) => new Release("1.2.0", "https://exemple.fr/a.zip", "ABC", "Nouveautés").Sign(k);
    static string Pub(ECDsa k) => Convert.ToBase64String(k.ExportSubjectPublicKeyInfo());
    [Fact] public void Seule_une_annonce_intacte_est_acceptee() {
        using var k = ECDsa.Create(ECCurve.NamedCurves.nistP256); using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256); var r = Release.Parse(Make(k).ToJson())!;
        Assert.True(r.IsAuthentic(Pub(k))); Assert.False(r.IsAuthentic(Pub(other))); Assert.False((r with { Url = "https://pirate.fr/a.zip" }).IsAuthentic(Pub(k)));
        Assert.False((r with { Sha256 = "DEF" }).IsAuthentic(Pub(k))); Assert.False((r with { Signature = "" }).IsAuthentic(Pub(k))); Assert.False(r.IsAuthentic(""));
    }
    [Fact] public void Jamais_de_retour_en_arriere() {
        var r = new Release("1.10.0", "", "", ""); Assert.True(r.IsNewerThan("1.9.0")); Assert.False(r.IsNewerThan("1.10.0")); Assert.False(r.IsNewerThan("2.0.0")); Assert.False((r with { Version = "abc" }).IsNewerThan("1.0.0"));
    }
    [Theory, InlineData("https://a.fr/x", true), InlineData("http://a.fr/x", false), InlineData("http://127.0.0.1:80/x", true), InlineData("file:///c:/x", false), InlineData("x", false)] public void Adresses_sures(string u, bool ok) => Assert.Equal(ok, Release.SafeUrl(u));
    [Theory, InlineData("{"), InlineData("null"), InlineData("{}")] public void Annonce_abimee(string s) => Assert.Null(Release.Parse(s));
    string Dir(string n, params (string, string)[] f) { var d = Path.Combine(dir, n); foreach (var (p, t) in f) { Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(d, p))!); File.WriteAllText(Path.Combine(d, p), t); } return d; }
    [Fact] public void Remplacement_complet() {
        var a = Dir("a", ("x.exe", "v2"), ("fr/y.dll", "v2"), ("z.new", "v2")); var b = Dir("b", ("x.exe", "v1"), ("fr/y.dll", "v1"), ("perso.txt", "moi")); FileSwap.Apply(a, b); FileSwap.Clean(b);
        Assert.Equal("v2v2v2moi", string.Concat(new[] { "x.exe", "fr/y.dll", "z.new", "perso.txt" }.Select(f => File.ReadAllText(Path.Combine(b, f))))); Assert.Equal(4, Directory.GetFiles(b, "*", SearchOption.AllDirectories).Length);
    }
    [Fact] public void Un_fichier_bloque_remet_tout_en_place() {
        var a = Dir("a", ("a.dll", "v2"), ("b.dll", "v2"), ("c.new", "v2")); var b = Dir("b", ("a.dll", "v1"), ("b.dll", "v1"));
        using (File.Open(Path.Combine(b, "b.dll"), FileMode.Open, FileAccess.Read, FileShare.Read)) Assert.ThrowsAny<IOException>(() => FileSwap.Apply(a, b));
        Assert.Equal("v1v1", File.ReadAllText(Path.Combine(b, "a.dll")) + File.ReadAllText(Path.Combine(b, "b.dll"))); Assert.Equal(2, Directory.GetFiles(b, "*", SearchOption.AllDirectories).Length);
    }
}
public class NewSettingsTests {
    [Fact] public void Valeurs_absurdes_ramenees() { var s = new Settings { Width = 5, Widget = "rien", Note = new('a', 200), Contrast = 9 }; s.Clamp(); Assert.Equal((BarLayout.MinWidth, "meteo", 80, 1f), (s.Width, s.Widget, s.Note.Length, s.Contrast)); s.Width = -4; s.Clamp(); Assert.Equal(0, s.Width); }
}
