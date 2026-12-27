public class SettingsTests : IDisposable {
    readonly string dir = Directory.CreateTempSubdirectory("lw").FullName; string P => Path.Combine(dir, "sous", "reglages.json");
    public void Dispose() => Directory.Delete(dir, true);
    [Fact] public void Aller_retour() {
        var s = new Settings { Size = 1.1f, Strength = 0.5f, Blur = 2, Autostart = true, Pinned = [new("a", "Été", @"C:\a.exe")] }; s.Save(P);
        var r = Settings.Load(P); Assert.Equal((1.1f, 0.5f, 2f, true), (r.Size, r.Strength, r.Blur, r.Autostart)); Assert.Equal(s.Pinned, r.Pinned);
    }
    [Fact] public void Absent_donne_les_valeurs_par_defaut() {
        var r = Settings.Load(P); Assert.Equal((1f, 1f, 1f, false), (r.Size, r.Strength, r.Blur, r.Autostart)); Assert.Null(r.Pinned);
    }
    [Theory, InlineData("{ abime"), InlineData("null"), InlineData("")] public void Abime_garde_une_copie(string text) {
        Directory.CreateDirectory(Path.GetDirectoryName(P)!); File.WriteAllText(P, text);
        Assert.Equal(1f, Settings.Load(P).Size); Assert.Equal(text, File.ReadAllText(P + ".bak"));
    }
    [Fact] public void Hors_limites_ramene_dans_les_bornes() {
        Directory.CreateDirectory(Path.GetDirectoryName(P)!); File.WriteAllText(P, """{"Size":50,"Strength":-3,"Blur":99}""");
        var r = Settings.Load(P); Assert.Equal((1.3f, 0f, 3f), (r.Size, r.Strength, r.Blur));
    }
    [Fact] public void Fichier_verrouille_n_est_pas_ecrase() {
        new Settings { Size = 1.2f }.Save(P); Settings r; using (File.Open(P, FileMode.Open, FileAccess.Read, FileShare.None)) r = Settings.Load(P);
        r.Save(P); Assert.True(r.Locked); Assert.Equal(1.2f, Settings.Load(P).Size);
    }
}
