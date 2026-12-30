using LiquidWindows.Core;
using Xunit;

public class InboxTests {
    static Notice N(uint id, string app, string body = "salut") => new(id, app, app.ToUpperInvariant(), "Titre", body);
    [Fact] public void Une_appli_a_la_fois_et_regroupee() {
        var b = new Inbox(); b.Add(N(1, "discord"), 5); b.Add(N(2, "mail"), 5); b.Add(N(3, "Discord", "fin"), 5); Assert.Equal(2, b.Now!.Count); Assert.Equal("fin", b.Now.Last.Body); Assert.Equal(new uint[] { 1, 3 }, b.Now.Ids);
        b.Step(5.1, true, false, 5); Assert.Equal("mail", b.Now!.Last.App); b.Step(5.1, true, false, 5); Assert.Null(b.Now); Assert.Equal(0, b.Missed);
    }
    [Fact] public void Un_nouveau_message_relance_le_temps() { var b = new Inbox(); b.Add(N(1, "a"), 5); b.Step(4, true, false, 5); b.Add(N(2, "a"), 5); b.Step(4, true, false, 5); Assert.NotNull(b.Now); b.Step(1.1, true, false, 5); Assert.Null(b.Now); }
    [Fact] public void Le_temps_attend_l_affichage_et_la_souris() { var b = new Inbox(); b.Add(N(1, "a"), 5); b.Step(60, false, false, 5); Assert.NotNull(b.Now); b.Step(4.9, true, false, 5); b.Step(60, true, true, 5); Assert.NotNull(b.Now); b.Step(1, true, false, 5); Assert.NotNull(b.Now); b.Step(0.3, true, false, 5); Assert.Null(b.Now); }
    [Fact] public void Le_trop_plein_est_compte() { var b = new Inbox(); for (uint i = 0; i < 8; i++) b.Add(N(i, "app" + i), 5); Assert.Equal(3, b.Missed); Assert.Equal(["APP5", "APP6", "APP7"], b.MissedNames); b.Forget(); Assert.Equal(0, b.Missed); Assert.Empty(b.MissedNames); }
    [Fact] public void Le_calme_vide_la_file_sauf_les_autorisees() { var b = new Inbox(); b.Add(N(1, "a"), 5); b.Add(N(2, "a"), 5); b.Add(N(3, "b"), 5); b.Hush(x => x == "b"); Assert.Equal("b", b.Now!.Last.App); Assert.Equal(2, b.Missed); }
    [Fact] public void Couper_une_appli_l_enleve() { var b = new Inbox(); b.Add(N(1, "a"), 5); b.Add(N(2, "b"), 5); b.Drop("A", 5); Assert.Equal("b", b.Now!.Last.App); b.Drop("b", 5); Assert.Null(b.Now); b.Drop("b", 5); b.Next(5); }
}
public class NoticeTextTests {
    [Fact] public void Une_ligne_sans_piege() { Assert.Equal("a b c", Notice.Clean("  a\r\n b\t\0c ", 50)); Assert.Equal("ab", Notice.Clean("a\u202Eb", 50)); Assert.Equal("", Notice.Clean(null, 5)); Assert.Equal("", Notice.Clean("\n\n", 5)); }
    [Fact] public void Coupe_sans_casser_un_emoji() { Assert.Equal("abcd…", Notice.Clean("abcdefgh", 5)); Assert.Equal("abc…", Notice.Clean("abc😀defgh", 5)); Assert.Equal("abcde", Notice.Clean("abcde", 5)); }
}
public class SeenTests {
    static readonly DateTimeOffset T = new(2026, 12, 29, 14, 0, 0, TimeSpan.Zero);
    [Fact] public void Les_anciennes_ne_sont_jamais_montrees() { var s = new Seen(); Assert.Empty(s.Step([(1, T), (2, T)], T)); Assert.Empty(s.Step([(1, T), (2, T)], T.AddSeconds(1))); Assert.Equal(new uint[] { 4, 3 }, s.Step([(3, T.AddSeconds(2)), (4, T.AddSeconds(1.5)), (2, T)], T.AddSeconds(2))); Assert.Empty(s.Step([(3, T.AddSeconds(2))], T.AddSeconds(3))); }
    [Fact] public void Apres_une_panne_rien_ne_revient() { var s = new Seen(); s.Step([(1, T), (2, T.AddSeconds(-600))], T); s.Step([], T.AddSeconds(1)); Assert.Empty(s.Step([(1, T.AddSeconds(-10)), (2, T.AddSeconds(-600))], T.AddSeconds(2))); Assert.Equal(new uint[] { 9 }, s.Step([(1, T.AddSeconds(-10)), (9, T.AddSeconds(30))], T.AddSeconds(31))); }
}
public class SeenRestartTests {
    static readonly DateTimeOffset T = new(2026, 12, 29, 14, 0, 0, TimeSpan.Zero);
    [Fact] public void L_heure_qui_recule_ne_perd_rien() { var s = new Seen(); s.Step([(1, T)], T); Assert.Equal(new uint[] { 2 }, s.Step([(1, T), (2, T.AddSeconds(-110))], T.AddSeconds(-109))); }
    /// Le service de Windows redemarre et peut renumeroter ce qu'il a garde.
    [Fact] public void Un_message_renumerote_ne_revient_pas() { var s = new Seen(); s.Step([], T); Assert.Single(s.Step([(5, T.AddSeconds(1))], T.AddSeconds(2))); s.Step([], T.AddSeconds(3)); Assert.Empty(s.Step([(900, T.AddSeconds(1))], T.AddSeconds(4))); Assert.Equal(new uint[] { 901 }, s.Step([(900, T.AddSeconds(1)), (901, T.AddSeconds(5))], T.AddSeconds(5))); }
}
public class DoNotDisturbTests {
    static DateTime H(int h, int m = 0) => new(2026, 12, 29, h, m, 0);
    [Theory] [InlineData(23, 8, 23, true)] [InlineData(23, 8, 3, true)] [InlineData(23, 8, 8, false)] [InlineData(23, 8, 22, false)] [InlineData(9, 17, 9, true)] [InlineData(9, 17, 17, false)] [InlineData(8, 8, 8, false)]
    public void Horaires_meme_apres_minuit(int from, int to, int hour, bool want) => Assert.Equal(want, DoNotDisturb.InHours(from, to, H(hour)));
    [Fact] public void Jusqu_a_demain() { Assert.Equal(H(8).AddDays(1), DoNotDisturb.Tomorrow(H(22), 8)); Assert.Equal(H(8), DoNotDisturb.Tomorrow(H(1), 8)); Assert.Equal(H(8).AddDays(1), DoNotDisturb.Tomorrow(H(7), 8)); Assert.Equal(H(18).AddDays(1), DoNotDisturb.Tomorrow(H(10), 18)); }
    [Fact] public void Une_heure_puis_fin() { var s = new Settings(); DoNotDisturb.Start(s, H(15)); Assert.Equal(Calm.Asked, DoNotDisturb.Now(s, H(14, 59), false)); Assert.Equal(Calm.None, DoNotDisturb.Now(s, H(15), false)); }
    [Fact] public void Sans_limite_puis_arret() { var s = new Settings(); DoNotDisturb.Start(s, null); Assert.Equal(Calm.Asked, DoNotDisturb.Now(s, H(15).AddDays(40), false)); DoNotDisturb.Stop(s, H(15)); Assert.Equal(Calm.None, DoNotDisturb.Now(s, H(15), false)); }
    [Fact] public void Reprendre_pendant_les_horaires_dure_jusqu_a_leur_fin() { var s = new Settings { QuietHours = true }; Assert.Equal(Calm.Hours, DoNotDisturb.Now(s, H(23, 30), false)); DoNotDisturb.Stop(s, H(23, 30)); Assert.Equal(Calm.None, DoNotDisturb.Now(s, H(3).AddDays(1), false)); Assert.Equal(Calm.Hours, DoNotDisturb.Now(s, H(23).AddDays(1), false)); }
    [Fact] public void Plein_ecran_au_choix() { var s = new Settings(); Assert.Equal(Calm.Full, DoNotDisturb.Now(s, H(12), true)); s.QuietFull = false; Assert.Equal(Calm.None, DoNotDisturb.Now(s, H(12), true)); }
    [Fact] public void Regles_par_appli() { var s = new Settings(); Assert.Equal("oui", DoNotDisturb.Rule(s, "x")); DoNotDisturb.SetRule(s, "Discord", "Discord", "toujours"); DoNotDisturb.SetRule(s, "discord", "Discord", "non"); Assert.Equal("non", DoNotDisturb.Rule(s, "DISCORD")); Assert.Single(s.NoticeRules); DoNotDisturb.SetRule(s, "discord", "Discord", "oui"); Assert.Empty(s.NoticeRules); }
    [Fact] public void Eteint_au_depart_et_reglages_abimes_repares() {
        var s = new Settings(); Assert.False(s.Notices); Assert.Equal(0, s.NoticeSound); (s.NoticeSeconds, s.NoticeSound, s.QuietFrom, s.QuietTo) = (900, float.NaN, -4, 77); s.NoticeRules = [new() { Id = "a", Rule = "non" }, new() { Id = "A", Rule = "toujours" }, new() { Id = "b", Rule = "??" }, new() { Id = "" }, null!]; s.Clamp();
        Assert.Equal((15, 0f, 0, 23), (s.NoticeSeconds, s.NoticeSound, s.QuietFrom, s.QuietTo)); Assert.Equal("a", Assert.Single(s.NoticeRules).Id); s.NoticeRules = null!; s.Clamp(); Assert.Empty(s.NoticeRules);
    }
}
public class ChimeTests {
    [Fact] public void Son_valide_et_volume_respecte() {
        static int Peak(byte[] w) { int m = 0; for (int i = 44; i < w.Length; i += 2) m = Math.Max(m, Math.Abs((int)BitConverter.ToInt16(w, i))); return m; }
        var full = Chime.Wav(1); Assert.Equal(full.Length - 8, BitConverter.ToInt32(full, 4)); Assert.Equal(full.Length - 44, BitConverter.ToInt32(full, 40)); Assert.InRange(Peak(full), 5000, 30000); Assert.InRange(Peak(Chime.Wav(0.5f)), Peak(full) * 0.45, Peak(full) * 0.55); Assert.Equal(0, Peak(Chime.Wav(float.NaN)));
    }
    [Fact] public void Le_reglage_du_texte_dit_ce_qui_se_passe() {
        var s = new Settings(); Assert.True(s.ShowNoticeText); s.Record = true; Assert.False(s.ShowNoticeText); // filmee : cache, et le reglage dit « Non »
        s.ShowNoticeText = true; Assert.True(s.ShowNoticeText); Assert.False(s.ShowSaverText); s.ShowNoticeText = false; Assert.False(s.ShowNoticeText); s.Record = false; Assert.False(s.ShowNoticeText);
        s.ShowNoticeText = true; Assert.False(s.NoticeFilmed); s.Record = true; Assert.False(s.ShowNoticeText); // demande sans etre filmee : ne vaut pas pour un partage
        Assert.DoesNotContain("Filmed", Style.Export(new() { NoticeFilmed = true }, true, true));
    }
}
