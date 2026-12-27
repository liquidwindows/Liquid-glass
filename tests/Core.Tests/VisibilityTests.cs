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
}
