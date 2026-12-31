using System.Text.RegularExpressions;
using LiquidWindows.Core;
using Xunit;

public class LangTests {
    static string Src([System.Runtime.CompilerServices.CallerFilePath] string me = "") => Path.Combine(Path.GetDirectoryName(me)!, "..", "..", "src");
    static readonly string Lit = @"""((?:[^""\\]|\\.)*)""";
    [Theory] [InlineData("auto", "fr", false)] [InlineData("auto", "en", true)] [InlineData("auto", "de", true)] [InlineData("fr", "en", false)] [InlineData("en", "fr", true)]
    public void Langue(string choice, string windows, bool english) => Assert.Equal(english, L.Pick(choice, windows));
    [Fact] public void Chaque_texte_affiche_a_son_anglais() {
        var used = Directory.EnumerateFiles(Path.Combine(Src(), "App"), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains("obj")).SelectMany(f => Regex.Matches(File.ReadAllText(f), @"L\.T\(" + Lit).Select(m => m.Groups[1].Value)).ToList();
        Assert.True(used.Count > 120, $"{used.Count}"); Assert.Empty(used.Where(t => !L.Words.ContainsKey(t)).Distinct());
    }
    [Fact] public void Listes_themes_meteo_et_lecteurs_traduits() {
        var ui = File.ReadAllText(Path.Combine(Src(), "App", "Ui", "BarUi.cs")); var names = ui.Split('\n').Where(l => l.Contains("Kinds = [") || l.Contains("Stretches = [") || l.Contains("BassModes = [")).SelectMany(l => Regex.Matches(l, @"\(" + Lit + ", " + Lit).Select(m => m.Groups[2].Value)).ToList(); Assert.Equal(16, names.Count);
        names.AddRange(Themes.All.Select(t => t.Name)); names.AddRange(Enumerable.Range(0, 100).Select(c => Weather.Describe(c).Text)); Assert.Empty(names.Where(t => !L.Words.ContainsKey(t)).Distinct());
    }
    [Fact] public void Menu_du_plein_ecran_traduit() {
        var code = string.Join("\n", Directory.GetFiles(Path.Combine(Src(), "App", "Cinema"), "*.cs").Select(File.ReadAllText)); var fonts = new[] { "Georgia", "Cascadia Mono", "Segoe Print", "Arial Black", "Liquid Windows", "LiquidWindowsCinema" };
        var texts = Regex.Matches(code, @"""([A-ZÀ-Ý][a-zà-ÿ][^""]*)""").Select(m => m.Groups[1].Value).Except(fonts).ToList(); Assert.True(texts.Count > 60); Assert.Empty(texts.Where(x => !L.Words.ContainsKey(x)));
    }
    [Fact] public void Memes_emplacements_dans_les_deux_langues() => Assert.All(L.Words, w => Assert.Equal(Regex.Matches(w.Key, @"\{\d\}").Select(m => m.Value).Order(), Regex.Matches(w.Value, @"\{\d\}").Select(m => m.Value).Order()));
    [Fact] public void Etat_des_mises_a_jour_traduit() => Assert.Empty(Regex.Matches(File.ReadAllText(Path.Combine(Src(), "App", "Updater.cs")), @"state = (?:Configured \? """" : )?" + Lit).Select(m => m.Groups[1].Value).Where(t => t.Length > 0 && !L.Words.ContainsKey(t)));
    [Fact] public void Nouveautes_1_6_traduites() {
        var code = string.Join("\n", new[] { "Tools", "Pets", "Pong", "Play", "Games", "Notices", "Windows", "Style", "Away" }.Select(f => File.ReadAllText(Path.Combine(Src(), "App", "Ui", $"BarUi.{f}.cs")))); var texts = Regex.Matches(code, @"L\.T\([^()]*\)").SelectMany(m => Regex.Matches(m.Value, Lit).Select(x => x.Groups[1].Value)).Where(t => t.Any(char.IsLetter)).Distinct().ToList(); Assert.True(texts.Count > 80, $"{texts.Count}"); Assert.Empty(texts.Where(t => !L.Words.ContainsKey(t)));
        foreach (var list in new[] { "Pets = [", "Wears = [", "Matters = [", "PetTunes = [", "BallLooks = [" }) Assert.Empty(Regex.Matches(code.Split(list)[1].Split("];")[0], @"\(" + Lit + ", " + Lit).Select(m => m.Groups[2].Value).Where(t => !L.Words.ContainsKey(t))); Assert.Empty(Trophies.All.SelectMany(t => new[] { t.Name, t.What }).Where(t => !L.Words.ContainsKey(t)));
    }
    [Fact] public void Partage_de_style_traduit() { var code = File.ReadAllText(Path.Combine(Src(), "App", "Ui", "BarUi.Style.cs")); var texts = Regex.Matches(code, @"""([A-ZÀ-Ý][a-zà-ÿ][^""]*)""").Select(m => m.Groups[1].Value).Distinct().ToList(); Assert.True(texts.Count > 20); Assert.Empty(texts.Where(t => !L.Words.ContainsKey(t))); }
    [Fact] public void Langue_inconnue_refusee() { var s = new Settings { Language = "xx" }; s.Clamp(); Assert.Equal("auto", s.Language); }
}
