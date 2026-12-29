using LiquidWindows.Core;
using Xunit;

public class CinemaTests {
    static LyricSheet Sheet => LyricSheet.Parse("[00:01.00]un deux trois quatre\n[00:05.00]\n[00:08.00]cinq six")!;
    [Fact] public void Presets_place_every_block_inside_the_screen() {
        foreach (var id in Cinema.Layouts) { var c = new Cinema(); c.Apply(id); Assert.Equal(id, c.Layout); Assert.All(c.All, b => { Assert.InRange(b.X, 0, 1); Assert.InRange(b.Y, 0, 1); }); }
        var d = new Cinema(); var e = new Cinema(); e.Apply("cote"); for (int i = 0; i < 4; i++) { Assert.Equal(d.All[i].X, e.All[i].X); Assert.Equal(d.All[i].Y, e.All[i].Y); }
    }
    [Fact] public void Mirror_twice_gives_back_the_same() { var c = new Cinema(); c.Mirror(); Assert.Equal(0.3f, c.Lyrics.X, 3); Assert.Equal(2, c.Lyrics.Align); c.Mirror(); Assert.Equal(0.7f, c.Lyrics.X, 3); Assert.Equal(0, c.Lyrics.Align); }
    [Fact] public void A_layout_undoes_the_mirror_everywhere() { var c = new Cinema(); c.Clock.On = true; c.Mirror(); c.Apply("cote"); Assert.Equal(0.08f, c.Clock.X); Assert.Equal(0.7f, c.Bars.X); Assert.True(c.Clock.On); }
    [Fact] public void Without_lyrics_the_cover_column_moves_to_the_middle() {
        var c = new Cinema(); Assert.Equal(0, c.Shift(c.Cover, true)); Assert.Equal(0.5f, c.Cover.X + c.Shift(c.Cover, false), 3); Assert.Equal(0.5f, c.Controls.X + c.Shift(c.Controls, false), 3); Assert.Equal(0, c.Shift(c.Clock, false));
        c.CenterAlone = false; Assert.Equal(0, c.Shift(c.Cover, false)); c = new(); c.Apply("centre"); Assert.Equal(0, c.Shift(c.Cover, false));
    }
    [Fact] public void Snap_prefers_the_middle_then_the_neighbours() { var c = new Cinema(); Assert.Equal((0.5f, 0.2f), c.Snap(c.Cover, 0.507f, 0.2f)); Assert.Equal(0.7f, c.Snap(c.Cover, 0.705f, 0.2f).X); Assert.Equal((0f, 1f), c.Snap(c.Cover, -3, 9)); }
    [Fact] public void Bad_values_are_repaired() {
        var s = new Settings(); s.Cinema.Cover = null!; s.Cinema.Info.X = float.NaN; s.Cinema.Info.Size = 99; s.Cinema.Back = "?"; s.Cinema.Lines = 400; s.Clamp(); Assert.NotNull(s.Cinema.Cover); Assert.Equal(0.5f, s.Cinema.Info.X); Assert.Equal(Block.Max, s.Cinema.Info.Size); Assert.Equal("pochette", s.Cinema.Back); Assert.Equal(9, s.Cinema.Lines);
        s.Cinema = null!; s.Clamp(); Assert.NotNull(s.Cinema);
    }
    [Fact] public void Settings_survive_a_save() {
        var f = Path.Combine(Path.GetTempPath(), "lw" + Guid.NewGuid() + ".json"); try { var s = new Settings(); s.Cinema.Apply("paroles"); s.Cinema.Cover.X = 0.33f; s.Cinema.Shape = "ronde"; s.Save(f); var r = Settings.Load(f); Assert.Equal(0.33f, r.Cinema.Cover.X, 3); Assert.Equal("ronde", r.Cinema.Shape); Assert.Equal("paroles", r.Cinema.Layout); } finally { File.Delete(f); }
    }
    [Fact] public void Blur_keeps_flat_colours_and_softens_edges() {
        var flat = Enumerable.Repeat((byte)120, 32 * 32 * 4).ToArray(); Assert.All(Cinema.Blur(flat, 32, 5).Pixels, v => Assert.Equal(120, v));
        var half = new byte[32 * 32 * 4]; for (int i = 0; i < half.Length; i++) half[i] = (byte)(i / 4 % 32 < 16 ? 0 : 255); var (b, light) = Cinema.Blur(half, 32, 3); Assert.InRange(b[(16 * 32 + 15) * 4], 80, 175); Assert.InRange(light, 0.4f, 0.6f); Assert.Equal(half, Cinema.Blur(half, 32, 0).Pixels);
        Assert.InRange(Cinema.Blur(half, 32, 500).Pixels[0], 1, 254);
    }
    [Fact] public void Shrink_averages() { var px = new byte[4 * 4 * 4]; for (int i = 0; i < px.Length; i++) px[i] = (byte)(i / 4 % 2 * 200); Assert.All(Cinema.Shrink(px, 4, 2), v => Assert.Equal(100, v)); Assert.Same(px, Cinema.Shrink(px, 4, 9)); }
    [Fact] public void White_covers_are_dimmed_more() { var c = new Cinema(); Assert.True(c.Dim(1) > c.Dim(0.3f)); Assert.InRange((1 - c.Dim(1)) * 1f, 0, 0.5f); c.BackLight = 1; Assert.Equal(0, c.Dim(0.2f), 3); }
    [Fact] public void Index_follows_the_song() { var s = Sheet; Assert.Equal(-1, s.IndexAt(0)); Assert.Equal(0, s.IndexAt(2)); Assert.Equal(1, s.IndexAt(6)); Assert.Equal(2, s.IndexAt(99)); Assert.Null(s.LineAt(6)); Assert.Equal("cinq six", s.LineAt(8)!.Text); }
    [Fact] public void Long_lines_wrap_without_losing_words() {
        var f = new LyricFlow(Sheet, 10, 100, w => w.Length * 10, 0.2f); Assert.True(f.Rows[0].Length > 1); Assert.Equal(4, f.Rows[0].Sum(r => r.Count)); Assert.All(f.Rows[0], r => Assert.True(r.Count == 1 || r.Width <= 100)); Assert.True(f.Top[1] > f.Top[0]); Assert.True(f.Middle(-1) < f.Middle(0));
        Assert.Single(new LyricFlow(Sheet, 10, 5, w => 50, 0).Rows[2][0..1]); Assert.Equal(0, f.Rows[1][0].Count);
    }
    [Fact] public void Update_files_are_complete_after_a_swap() {
        var d = Directory.CreateTempSubdirectory("lwswap").FullName; try { string a = Path.Combine(d, "a"), b = Path.Combine(d, "b"); Directory.CreateDirectory(Path.Combine(a, "x")); Directory.CreateDirectory(b); File.WriteAllText(Path.Combine(a, "x", "n.txt"), "neuf"); File.SetAttributes(Path.Combine(a, "x", "n.txt"), FileAttributes.ReadOnly); FileSwap.Apply(a, b); Assert.Equal("neuf", File.ReadAllText(Path.Combine(b, "x", "n.txt"))); FileSwap.Apply(a, b); File.SetAttributes(Path.Combine(a, "x", "n.txt"), FileAttributes.Normal); } finally { Directory.Delete(d, true); }
    }
}
