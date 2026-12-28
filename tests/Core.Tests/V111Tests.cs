public class GlideTests {
    static (List<float> Path, int Hits, float Time) Go(float from, float to, float wall, bool bounce, float dt = 1 / 60f) {
        var g = new Glide(); g.Place(from); g.Send(); var path = new List<float>(); int hits = 0;
        while (!g.Settled && path.Count < 600) { g.Step(dt, to, wall, bounce); path.Add(g.X); if (g.TakeHit() != 0) hits++; }
        return (path, hits, path.Count * dt);
    }
    [Theory, InlineData(1500, 1000, 985), InlineData(1000, 1690, 1700)] public void Se_cogne_rebondit_puis_se_cale(float from, float to, float wall) {
        var r = Go(from, to, wall, true); Assert.InRange(r.Hits, 1, 6); Assert.Equal(to, r.Path[^1]); Assert.InRange(r.Time, 0.4f, 1.8f);
        Assert.All(r.Path, x => Assert.True(wall < to ? x >= wall : x <= wall)); int first = r.Path.FindIndex(x => x == wall || MathF.Abs(x - wall) < 25); Assert.True(r.Path.Skip(first).Max(x => MathF.Abs(x - to)) > 25);
    }
    [Fact] public void Sans_rebond_il_glisse_sans_depasser() { var r = Go(1500, 1000, 985, false); Assert.Equal(0, r.Hits); Assert.All(r.Path, x => Assert.True(x >= 999)); Assert.InRange(r.Time, 0.2f, 1.2f); }
    [Fact] public void Meme_fin_a_faible_cadence() => Assert.Equal(1000, Go(1500, 1000, 985, true, 0.05f).Path[^1]);
    [Fact] public void Cale_il_suit_la_barre() { var g = new Glide(); g.Place(10); g.Step(0.016f, 40, 30, true); Assert.Equal(40, g.X); }
}
public class PlayerTests {
    [Fact] public void Titre_court_immobile_titre_long_un_tour() {
        Assert.Equal(0, Marquee.Offset(5, 80, 100, 1, out var r)); Assert.False(r); Assert.Equal(0, Marquee.Offset(0.5, 200, 100, 1, out r)); Assert.True(r);
        Assert.Equal(42, Marquee.Offset(2.2, 200, 100, 1, out _), 1); Assert.Equal(0, Marquee.Offset(60, 200, 100, 1, out r)); Assert.False(r);
    }
    [Fact] public void Position_dans_le_morceau() { Assert.Equal(12, Timeline.At(10, 2, true, 200)); Assert.Equal(10, Timeline.At(10, 2, false, 200)); Assert.Equal(200, Timeline.At(199, 9, true, 200)); Assert.Equal("3:05", Timeline.Text(185.9)); }
    static float Ratio(float a, float b) => (MathF.Max(a, b) + 0.05f) / (MathF.Min(a, b) + 0.05f);
    [Fact] public void La_teinte_garde_le_texte_lisible() {
        foreach (var c in new Rgb[] { new(1, 1, 1), new(0, 0, 0), new(1, 0.3f, 0), new(1, 1, 0), new(0, 0, 1), new(0.5f, 0.5f, 0.5f) }) { Assert.True(Ratio(CoverTint.Tone(c, false).Luminance, 1) >= 4.5f); Assert.True(Ratio(CoverTint.Tone(c, true).Luminance, 0.003f) >= 4.5f); }
    }
    [Fact] public void La_couleur_vive_l_emporte_sur_le_gris() { var px = new byte[4 * 4000]; for (int i = 0; i < 4000; i++) { bool red = i / 4 % 3 == 0; px[4 * i] = px[4 * i + 1] = (byte)(red ? 0 : 128); px[4 * i + 2] = (byte)(red ? 255 : 128); } var c = CoverTint.Pick(px); Assert.True(c.R > 0.9f && c.G < 0.1f); }
}
public class BassTests {
    static float[] Tone(float hz, float vol, bool beat, float secs = 4) { const int rate = 48000; var s = new float[(int)(rate * secs) * 2]; for (int i = 0; i < s.Length / 2; i++) { float t = i / (float)rate, on = !beat || t % 0.5f < 0.12f ? 1 : 0; s[2 * i] = s[2 * i + 1] = on * vol * MathF.Sin(2 * MathF.PI * hz * t); } return s; }
    static (float Max, float Min) Run(float[] s) { var d = new BassDetector(); float hi = 0, lo = 1; for (int i = 0; i < s.Length; i += 960) { d.Feed(s.AsSpan(i, Math.Min(960, s.Length - i)), 2, 48000); if (i > s.Length / 2) { hi = MathF.Max(hi, d.Level); lo = MathF.Min(lo, d.Level); } } return (hi, lo); }
    [Theory, InlineData(0.8f), InlineData(0.08f)] public void Les_coups_de_basse_font_reagir_a_tout_volume(float vol) { var r = Run(Tone(55, vol, true)); Assert.True(r.Max > 0.8f, $"{r.Max}"); Assert.True(r.Min < 0.1f, $"{r.Min}"); }
    [Fact] public void Ni_les_aigus_ni_le_silence() { Assert.True(Run(Tone(3000, 0.8f, true)).Max < 0.12f); Assert.Equal(0, Run(new float[400000]).Max); }
}
public class StretchTests {
    static LayoutResult L(float width, IReadOnlyList<float>? labels = null, bool swap = false) => BarLayout.Compute(5, new SizeF(1920, 700), 1920, 1.25f, width, 176, 206, 0, swap, labels);
    [Fact] public void Les_titres_prennent_la_place_libre_sans_deborder() {
        float[] want = [0, 60, 190, 190, 0]; var l = L(900, want); Assert.True(l.Icons[^1].Right <= l.Status.Left + 0.1f); Assert.Equal(l.Cell, l.Icons[0].Width, 1); Assert.Equal(l.Cell + 60 * 1.25f, l.Icons[1].Width, 1); Assert.Equal(l.Icons[2].Width, l.Icons[3].Width, 1); Assert.True(l.Icons[2].Width > l.Icons[1].Width);
        var s = L(560, want); Assert.All(s.Icons, r => Assert.Equal(s.Cell, r.Width, 1));
        var few = BarLayout.Fit([0, 190, 190, 190], 150); Assert.Equal([0f, 75, 75, 0], few);
    }
    [Fact] public void Coin_gauche_les_gouttes_changent_de_cote() { var l = L(0, null, true); Assert.True(l.Right!.Value.Right < l.Bar.X && l.Left!.Value.X > l.Bar.Right); Assert.Equal(new(HitKind.Media, 2), BarLayout.HitTest(l, new(l.Media![2].X + 5, l.Bar.Y + 20))); Assert.Equal(new(HitKind.Media, 4), BarLayout.HitTest(l, new(l.Media[2].X + 5, l.Bar.Bottom - 6))); }
    [Fact] public void Reglages_absurdes() { var s = new Settings { Stretch = "x", BassPower = 90 }; s.Clamp(); Assert.Equal(("titres", 2f), (s.Stretch, s.BassPower)); }
}
public class WaveTests {
    [Fact] public void Une_vague_par_coup_qui_s_eloigne_et_disparait() {
        var w = new BassWaves(); for (int i = 0; i < 6; i++) w.Step(1 / 60f, 1, 900, true); Assert.Equal(1, w.Beats); Assert.True(w.At(80) > 4);
        for (int i = 0; i < 24; i++) w.Step(1 / 60f, 0.9f, 900, true); Assert.Equal(1, w.Beats); Assert.True(w.At(80) < 0.1f); Assert.True(w.At(w[0].Front) > 3); for (int i = 0; i < 60; i++) w.Step(1 / 60f, 0, 900, true); Assert.False(w.Any);
    }
    [Fact] public void Jamais_plus_de_quatre_vagues() { var w = new BassWaves(); for (int i = 0; i < 200; i++) w.Step(1 / 60f, i % 11 < 5 ? 1 : 0, 5000, true); Assert.True(w.Beats > 10); Assert.Equal(default, w[BassWaves.Max]); Assert.True(w.At(500) < 4 * BassWaves.Height); }
    [Fact] public void Mode_inconnu() { var s = new Settings { BassMode = "?" }; s.Clamp(); Assert.Equal("vague", s.BassMode); }
}
public class PcSoundTests {
    const int Rate = 48000;
    static float[] Make(float secs, Func<float, float> f) { var s = new float[(int)(Rate * secs)]; for (int i = 0; i < s.Length; i++) s[i] = f(i / (float)Rate); return s; }
    static float Sin(float hz, float t) => MathF.Sin(2 * MathF.PI * hz * t);
    /// Nombre de montees au-dessus de 0,45, et force maximale de la voix.
    static (int Hits, float Voice) Run(float[] s) { var d = new BassDetector(); int hits = 0; float last = 0, voice = 0; for (int i = 0; i + 480 <= s.Length; i += 480) { d.Feed(s.AsSpan(i, 480), 1, Rate); if (d.Sound >= 0.45f && last < 0.45f) hits++; last = d.Sound; voice = MathF.Max(voice, d.Voice); } return (hits, voice); }
    [Fact] public void Une_notification_dans_le_silence_compte_une_fois() => Assert.Equal(1, Run(Make(3, t => t is > 1 and < 1.4f ? 0.1f * Sin(900, t) : 0)).Hits);
    /// Des syllabes : quatre par seconde, sans vrai silence entre elles.
    [Fact] public void Une_voix_continue_ne_compte_qu_a_son_debut() { var r = Run(Make(6, t => 0.2f * (0.55f + 0.45f * Sin(4, t)) * (Sin(180, t) + Sin(700, t)) / 2)); Assert.InRange(r.Hits, 0, 2); Assert.True(r.Voice > 0.7f); }
    [Fact] public void Le_silence_ne_fait_rien() => Assert.Equal((0, 0f), Run(new float[Rate * 2]));
    [Fact] public void Voix_desactivee_au_depart_et_forces_bornees() { var s = new Settings { PcPower = 9, VoicePower = -1 }; s.Clamp(); Assert.Equal((false, true, 2f, 0.2f), (s.Voice, s.PcSound, s.PcPower, s.VoicePower)); }
}
