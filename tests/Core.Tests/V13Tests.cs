using LiquidWindows.Core;
using Xunit;

public class PaletteTests {
    static byte[] Px(params (byte R, byte G, byte B, int N)[] c) => c.SelectMany(x => Enumerable.Range(0, x.N * 4).SelectMany(_ => new byte[] { x.B, x.G, x.R, 255 })).ToArray();
    [Fact] public void Deux_couleurs_de_la_pochette() { var (a, b) = Palette.Two(Px((200, 30, 20, 60), (20, 40, 180, 40), (0, 0, 0, 100))); Assert.True(a.R > 0.9f && a.R > a.B * 1.8f); Assert.True(b.B > 0.9f && b.B > b.R * 1.8f); }
    [Fact] public void Une_seule_couleur_donne_un_degrade() { var (a, b) = Palette.Two(Px((10, 160, 60, 50))); Assert.True(a.G > a.R && b.G > b.R); Assert.NotEqual(a, b); }
    [Fact] public void Pochette_grise_ou_vide() { foreach (var p in new[] { Px((90, 90, 90, 50)), Px((0, 0, 0, 50)), [] }) { var (a, _) = Palette.Two(p); Assert.True(a.R > 0.8f && a.B > 0.8f); } }
    [Fact] public void Couleur_sombre_devient_lumineuse() { var v = Palette.Vivid(new(0.1f, 0.02f, 0.02f)); Assert.True(v.R > 0.9f && v.G < 0.6f); }
    [Theory, InlineData(true), InlineData(false)] public void Fond_flou_lisible(bool dark) { var b = Palette.Blur(Enumerable.Range(0, 64 * 64).SelectMany(i => new byte[] { (byte)i, (byte)(i / 9), 200, 255 }).ToArray(), 64, 6, dark); Assert.Equal(144, b.Length); for (int i = 0; i < 144; i += 4) { float l = new Rgb(b[i + 2] / 255f, b[i + 1] / 255f, b[i] / 255f).Luminance; Assert.True(dark ? l > 0.45f : l < 0.12f); } }
}
public class EqualizerTests {
    static float[] Tone(float hz, int n = 48000) => Enumerable.Range(0, n).Select(i => 0.3f * MathF.Sin(2 * MathF.PI * hz * i / 48000)).ToArray();
    [Theory, InlineData(60, 0), InlineData(9000, 4)] public void Chaque_son_dans_sa_bande(float hz, int band) { var e = new Equalizer(); e.Feed(Tone(200).Zip(Tone(2500), (a, b) => a + b).Zip(Tone(60), (a, b) => a + b).Zip(Tone(9000), (a, b) => a + b).ToArray(), 1, 48000); e.Feed(Tone(hz, 24000), 1, 48000); Assert.True(e[band] > 0.6f); Assert.True(e[band == 0 ? 4 : 0] < 0.3f); }
    [Fact] public void Silence_et_valeurs_folles() { var e = new Equalizer(); e.Feed(new float[9600], 2, 48000); e.Feed([float.NaN, float.PositiveInfinity], 1, 48000); e.Feed(new float[9600], 1, 48000); for (int i = 0; i < Equalizer.Bands; i++) Assert.Equal(0, e[i]); }
}
public class LyricTests {
    [Fact] public void Phrase_en_cours() { var l = LyricSheet.Parse("[ar:x]\n[00:10.50]Un\r\n[00:14.00][00:30.00] Deux\n[00:18.2]\nsans temps")!; Assert.Equal(4, l.Count); Assert.Equal("", l.At(2)); Assert.Equal("Un", l.At(10.5)); Assert.Equal("Deux", l.At(15)); Assert.Equal("", l.At(19)); Assert.Equal("Deux", l.At(31)); Assert.Equal("", l.At(60)); }
    [Theory, InlineData(null), InlineData(""), InlineData("rien"), InlineData("[xx:yy]a"), InlineData("[")] public void Pas_de_paroles(string? s) => Assert.Null(LyricSheet.Parse(s));
}
public class SongLogTests {
    [Fact] public void Garde_les_derniers_sans_doublon() {
        var f = Path.Combine(Directory.CreateTempSubdirectory("lwlog").FullName, "h.json"); var l = new SongLog(f); for (int i = 0; i < 60; i++) l.Add("t" + i, "a", DateTime.UtcNow); l.Add("t50", "a", DateTime.UtcNow); Assert.Equal(SongLog.Max, l.Songs.Count); Assert.Equal("t50", l.Songs[0].Title); Assert.Single(l.Songs, s => s.Title == "t50");
        l.Save(); Assert.Equal("t50", new SongLog(f).Songs[0].Title); l.Clear(); Assert.False(File.Exists(f)); File.WriteAllText(f, "[null,{\"Title\":null}]"); Assert.Empty(new SongLog(f).Songs); File.WriteAllText(f, "casse"); Assert.Empty(new SongLog(f).Songs);
    }
}
public class PlayersTests {
    const string Sp = "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify", Ch = "Chrome", V = "vlc.exe";
    [Fact] public void Le_bon_lecteur() {
        Assert.Equal(1, Players.Pick([(Ch, true), (Sp, true)], "spotify", null, Ch)); Assert.Equal(0, Players.Pick([(Ch, true), (Sp, false)], "spotify", null, Sp)); Assert.Equal(1, Players.Pick([(Ch, true), (V, true)], "spotify", null, V));
        Assert.Equal(1, Players.Pick([(Ch, false), (Sp, false)], "spotify", null, Ch)); Assert.Equal(0, Players.Pick([(Ch, false), (Sp, true)], "spotify", Ch, Sp)); Assert.Equal(-1, Players.Pick([], "spotify", Ch, Ch)); Assert.Equal(0, Players.Pick([(Sp, true)], "spotify", "parti", null));
    }
    [Theory, InlineData(Sp, "Spotify", false), InlineData("Spotify.exe", "Spotify", false), InlineData(Ch, "Chrome", true), InlineData("308046B0AF4A39CB", "Firefox", true), InlineData("Micro.Truc_ab!App", "Micro.Truc", false), InlineData("C:\\x\\Mon Lecteur.exe", "Mon Lecteur", false)] public void Noms(string id, string n, bool web) { Assert.Equal(n, Players.Name(id)); Assert.Equal(web, Players.IsWeb(id)); }
    [Fact] public void Reconnait_le_programme() { Assert.True(Players.Owns(Sp, "C:\\Program Files\\WindowsApps\\SpotifyAB\\Spotify.exe")); Assert.True(Players.Owns("308046B0AF4A39CB", "C:\\f\\firefox.exe")); Assert.False(Players.Owns(Ch, "C:\\f\\firefox.exe")); }
}
public class SleepTests {
    static readonly DateTime T = new(2026, 12, 28, 1, 0, 0);
    [Fact] public void Baisse_coupe_puis_rend_le_volume() {
        var s = new SleepFade(); Assert.Null(s.Start(T.AddMinutes(15))); Assert.Equal(default, s.Step(T, true, 0.8f)); var end = T.AddMinutes(15); Assert.Equal(0.4f, s.Step(end.AddSeconds(-10), true, 0.8f).Volume!.Value, 3); Assert.Equal(0.2f, s.Step(end.AddSeconds(-5), true, 0.4f).Volume!.Value, 3);
        Assert.True(s.Step(end, true, 0.1f).Pause); Assert.Equal(default, s.Step(end.AddSeconds(1), false, 0)); Assert.Equal(0.8f, s.Step(end.AddSeconds(2), false, 0).Volume!.Value, 3); Assert.Null(s.End);
    }
    [Fact] public void Annuler_rend_le_volume() { var s = new SleepFade(); s.Start(T); s.Step(T.AddSeconds(-5), true, 0.6f); Assert.Equal(0.6f, s.Cancel()); Assert.Null(s.Cancel()); }
    [Fact] public void Deja_en_pause_ne_relance_rien() { var s = new SleepFade(); s.Start(T); Assert.False(s.Step(T, false, 0.5f).Pause); s.Step(T.AddSeconds(2), false, 0.5f); Assert.Null(s.End); }
}
