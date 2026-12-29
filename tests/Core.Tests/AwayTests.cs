using LiquidWindows.Core;
using Xunit;

public class AwayTests {
    static readonly DateTime T = new(2026, 12, 29, 16, 0, 0); static Notice N(uint id, string app, string body = "x", string name = "") => new(id, app, name.Length > 0 ? name : app, "Léa", body);
    [Fact] public void Regroupe_par_appli_la_plus_recente_d_abord() {
        var l = new AwayList(); l.Add(N(1, "discord"), T); l.Add(N(2, "mail"), T.AddMinutes(1)); l.Add(N(3, "DISCORD", "y"), T.AddMinutes(2)); var v = l.View;
        Assert.Equal(3, v.Count); Assert.Equal(2, v.Groups.Count); Assert.Equal([3u, 1u], v.Groups[0].Ids); Assert.Equal("mail", v.Groups[1].App);
    }
    [Fact] public void Compte_tout_mais_garde_les_dernieres() {
        var l = new AwayList(); for (uint i = 0; i < 50; i++) l.Add(N(i, "a"), T.AddSeconds(i)); Assert.Equal(50, l.View.Count); Assert.Equal(AwayList.PerApp, l.View.Groups[0].Items.Count); Assert.Equal(49u, l.View.Groups[0].Ids.First());
        for (uint i = 0; i < 30; i++) l.Add(N(i, "app" + i), T); Assert.Equal(AwayList.Apps, l.View.Groups.Count);
    }
    [Fact] public void Une_photo_ne_change_plus() { var l = new AwayList(); l.Add(N(1, "a"), T); var v = l.View; l.Add(N(2, "a"), T); l.Drop("A"); Assert.Equal(1, v.Count); Assert.Single(v.Groups[0].Items); Assert.Same(AwayView.Empty, l.View); }
    [Fact] public void Vider() { var l = new AwayList(); l.Add(N(1, "a"), T); l.Clear(); Assert.Equal(0, l.View.Count); }
    [Theory] [InlineData("Léa", "Salut", "Discord", "Léa : Salut")] [InlineData("Discord", "Salut", "Discord", "Salut")] [InlineData("", "Salut", "Discord", "Salut")] [InlineData("Léa", "", "Discord", "Léa")] [InlineData("", "", "Discord", "Nouvelle notification")]
    public void Une_ligne(string title, string body, string name, string want) { L.Set("fr"); Assert.Equal(want, NoticeLine.Of(new(1, "d", name, title, body))); }
    [Theory] [InlineData(true, false, false, true)] [InlineData(false, false, false, false)] [InlineData(true, true, false, false)] [InlineData(true, false, true, false)]
    public void Sans_musique_jamais_devant_une_video(bool wanted, bool film, bool asked, bool want) => Assert.Equal(want, SaverRule.Alone(wanted, film, asked));

    [Fact] public void Une_touche_reveille_apres_un_court_delai() { var w = new KeyWatch(1); Assert.False(w.Wakes(2, 10, false)); Assert.False(w.Wakes(2, 10.1, false)); Assert.True(w.Wakes(2, 10.3, false)); }
    [Fact] public void Un_clic_ne_reveille_pas() { var w = new KeyWatch(1); Assert.False(w.Wakes(2, 10, false)); w.Mouse(10.05); Assert.False(w.Wakes(2, 10.5, false)); Assert.False(w.Wakes(3, 10.6, false)); Assert.False(w.Wakes(3, 15, false)); }
    [Fact] public void Une_touche_de_son_ne_reveille_pas() { var w = new KeyWatch(1); Assert.False(w.Wakes(2, 10, true)); Assert.False(w.Wakes(2, 20, false)); Assert.False(w.Wakes(3, 21, false)); Assert.True(w.Wakes(3, 21.5, false)); }

    [Fact] public void Texte_cache_au_depart_et_jamais_partage() {
        var s = new Settings(); Assert.False(s.Cinema.SaverText); Assert.False(s.Cinema.Saver); Assert.True(s.Cinema.SaverAlone); s.Cinema.SaverText = true; var j = Style.Export(s, true, true);
        Assert.DoesNotContain("SaverText", j); Assert.DoesNotContain("SaverAlone", j); Assert.DoesNotContain("Notes", j);
    }
    [Fact] public void Disposition_et_bulle() {
        var c = new Cinema(); c.Notes.X = 0.2f; c.Notes.Y = 0.1f; foreach (var id in Cinema.Layouts) c.Apply(id); Assert.Equal((0.2f, 0.1f), (c.Notes.X, c.Notes.Y)); Assert.Equal(0, c.Shift(c.Notes, false));
        c.Notes = null!; c.Clamp(); Assert.Equal(0.94f, c.Notes.Y); Assert.True(c.Notes.On);
    }
    [Theory] [InlineData("{\"Cinema\":{\"Saver\":true}}", false)] [InlineData("{\"Cinema\":{\"Saver\":true,\"SaverAlone\":true}}", true)] [InlineData("{}", true)]
    public void Ancien_ecran_de_veille_reste_musical(string json, bool alone) { var f = Path.GetTempFileName(); try { File.WriteAllText(f, json); Assert.Equal(alone, Settings.Load(f).Cinema.SaverAlone); } finally { File.Delete(f); } }
}
