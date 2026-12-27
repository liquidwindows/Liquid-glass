public class AppListTests {
    static readonly PinnedApp A = new("a", "Alpha", "a.exe"), B = new("b", "Beta", "b.exe");
    static AppWindow W(int h, string id, bool active = false) => new(h, id, "Fenetre " + h, active);

    [Fact] public void Favorites_d_abord_puis_ordre_d_ouverture() {
        var l = AppList.Build([B, A], [W(1, "z"), W(2, "a"), W(3, "y")]);
        Assert.Equal(["b", "a", "z", "y"], l.Select(e => e.AppId));
        Assert.Equal([true, true, false, false], l.Select(e => e.Pinned));
    }
    [Fact] public void Deux_fenetres_font_une_seule_entree() {
        var e = Assert.Single(AppList.Build([], [W(1, "z"), W(2, "Z")])); Assert.Equal(2, e.Windows.Count);
    }
    [Fact] public void Une_favorite_fermee_reste_presente() {
        var e = Assert.Single(AppList.Build([A], [])); Assert.Empty(e.Windows); Assert.Equal("a.exe", e.Launch); Assert.Equal("Alpha", e.Name);
    }
    [Fact] public void Clic_selon_les_fenetres() {
        ClickResult Click(params AppWindow[] w) => AppList.Decide(AppList.Build([A], w)[0], _ => true).Result;
        Assert.Equal(ClickResult.Launched, Click());
        Assert.Equal(ClickResult.Activated, Click(W(1, "a")));
        Assert.Equal(ClickResult.Minimized, Click(W(1, "a", true)));
        Assert.Equal(ClickResult.ShowList, Click(W(1, "a"), W(2, "a", true)));
    }
    [Fact] public void Fenetre_disparue_avant_le_clic() {
        var e = AppList.Build([], [W(1, "z")])[0]; Assert.Equal(ClickResult.Gone, AppList.Decide(e, _ => false).Result);
        var two = AppList.Build([], [W(1, "z"), W(2, "z")])[0]; var d = AppList.Decide(two, h => h == 2);
        Assert.Equal(ClickResult.Activated, d.Result); Assert.Equal(2, d.Window);
    }
}
