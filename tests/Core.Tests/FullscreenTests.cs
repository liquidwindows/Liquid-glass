public class FullscreenTests {
    static readonly Rectangle S = new(0, 0, 1920, 1080);
    [Fact] public void Video_plein_ecran() => Assert.True(Fullscreen.Is(S, 0x96000000, S));
    [Fact] public void Fenetre_agrandie_classique() => Assert.False(Fullscreen.Is(new(-8, -8, 1936, 1096), 0x15CF0000, S));
    [Fact] public void Fenetre_agrandie_sans_titre() => Assert.False(Fullscreen.Is(S, 0x15070000, S));
    [Fact] public void Petite_fenetre() => Assert.False(Fullscreen.Is(new(10, 10, 800, 600), 0x96000000, S));
}
