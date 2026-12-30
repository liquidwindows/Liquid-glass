public class VisibilityTests {
    static TimeSpan S(double s) => TimeSpan.FromSeconds(s);
    static readonly VisibilityInput Nothing = new(false, false, false, false), Edge = new(true, false, false, false), Inside = new(false, true, false, false);
    [Fact] public void Monte_au_bord_et_descend_apres_une_demi_seconde() {
        var v = new Visibility(); Assert.False(v.Update(Nothing, S(0))); Assert.True(v.Update(Edge, S(1))); Assert.True(v.Update(Inside, S(2)));
        Assert.True(v.Update(Nothing, S(2.4))); Assert.False(v.Update(Nothing, S(2.51)));
    }
    [Fact] public void Revenir_a_temps_annule_le_depart() {
        var v = new Visibility(); v.Update(Edge, S(0)); v.Update(Nothing, S(0.4)); v.Update(Inside, S(0.45)); Assert.True(v.Update(Nothing, S(0.9)));
    }
    [Fact] public void Un_panneau_ouvert_la_garde_affichee() {
        var v = new Visibility(); v.Update(Edge, S(0)); Assert.True(v.Update(new(false, false, true, false), S(60))); Assert.False(v.Update(Nothing, S(60.6)));
    }
    [Fact] public void Jamais_en_plein_ecran() {
        var v = new Visibility(); Assert.False(v.Update(new(true, false, false, true), S(0))); v.Update(Edge, S(1)); Assert.False(v.Update(new(false, true, false, true), S(1.1)));
    }
    [Fact] public void Toujours_visible_sauf_en_plein_ecran() {
        var always = new VisibilityInput(false, false, false, false, true); var v = new Visibility(); Assert.True(v.Update(always, S(0))); Assert.True(v.Update(always, S(500)));
        Assert.False(v.Update(always with { Fullscreen = true }, S(501))); Assert.True(v.Update(always, S(502)));
        Assert.True(v.Update(Nothing, S(502.4))); Assert.False(v.Update(Nothing, S(502.6))); // option retiree : elle redescend
    }
    [Fact] public void Toujours_visible_est_un_choix_personnel() { var s = new Settings(); Assert.False(s.AlwaysShow); Assert.False(s.LeaveRoom); Assert.DoesNotContain("AlwaysShow", Style.Export(new() { AlwaysShow = true }, true, true)); }
}
