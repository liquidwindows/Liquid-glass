using System.Drawing;
using LiquidWindows.Core;
using Xunit;

public class SaverTests {
    [Theory] [InlineData(true, 3, 180, true, true)] [InlineData(true, 3, 179, true, false)] [InlineData(false, 3, 999, true, false)] [InlineData(true, 3, 999, false, false)] [InlineData(true, 0, 30, true, false)]
    public void Opens_only_when_asked_idle_and_playing(bool on, int min, double idle, bool song, bool want) => Assert.Equal(want, SaverRule.Opens(on, min, idle, song));
    [Fact] public void Off_by_default() => Assert.False(new Settings().Cinema.Saver);
    [Fact] public void Mouse_move_wakes_but_not_a_tremble() { var w = new SaverWatch(10, 500, 500); Assert.False(w.Wakes(10, 500, 500, false)); Assert.False(w.Wakes(11, 502, 501, false)); Assert.False(w.Wakes(12, 500, 500, false)); Assert.True(w.Wakes(13, 506, 503, false)); }
    [Fact] public void Slow_drift_wakes_in_the_end() { var w = new SaverWatch(1, 0, 0); bool woke = false; for (uint i = 2; i < 14; i++) woke |= w.Wakes(i, (int)i, 0, false); Assert.True(woke); }
    [Fact] public void Key_wakes_volume_key_does_not() { var w = new SaverWatch(1, 5, 5); Assert.False(w.Wakes(2, 5, 5, true)); Assert.False(w.Wakes(2, 5, 5, false)); Assert.True(w.Wakes(3, 5, 5, false)); }
}
public class BatteryGuardTests {
    [Fact] public void Alerts_once_then_every_five_points() {
        var g = new BatteryGuard(); Assert.False(g.Step(true, 40, false, 20)); Assert.True(g.Step(true, 20, false, 20)); Assert.False(g.Step(true, 20, false, 20)); Assert.False(g.Step(true, 16, false, 20)); Assert.True(g.Step(true, 15, false, 20)); Assert.True(g.Low);
        Assert.False(g.Step(true, 15, true, 20)); Assert.False(g.Low); Assert.True(g.Step(true, 14, false, 20));
    }
    [Fact] public void No_battery_no_alert() { var g = new BatteryGuard(); Assert.False(g.Step(false, 0, false, 20)); Assert.False(g.Low); }
    [Fact] public void Raising_the_limit_alerts_and_lowering_it_calms() { var g = new BatteryGuard(); Assert.False(g.Step(true, 30, false, 20)); Assert.True(g.Step(true, 30, false, 35)); Assert.False(g.Step(true, 30, false, 20)); Assert.False(g.Low); }
}
public class RingPathTests {
    [Theory] [InlineData(0f)] [InlineData(12f)] [InlineData(50f)] public void Follows_the_shape_evenly(float radius) {
        const int N = 400; var p = Enumerable.Range(0, N).Select(i => RingPath.At(100, 100, radius, i / (float)N)).ToArray(); float perimeter = 8 * (50 - radius) + 2 * MathF.PI * radius, step = perimeter / N;
        for (int i = 0; i < N; i++) { var (a, b) = (p[i], p[(i + 1) % N]); Assert.InRange(MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)), step * 0.69f, step * 1.02f); Assert.Equal(1, a.Nx * a.Nx + a.Ny * a.Ny, 3); Assert.InRange(MathF.Max(MathF.Abs(a.X), MathF.Abs(a.Y)), 35, 50.01f); Assert.True(a.X * a.Nx + a.Y * a.Ny > 0); }
        Assert.Equal((0f, -50f), (p[0].X, p[0].Y)); Assert.Equal(p[37].X, -p[N - 37].X, 2); Assert.Equal(p[37].Y, p[N - 37].Y, 2);
    }
}
public class DustTests {
    [Fact] public void Stays_on_screen_and_reacts_to_the_bass() {
        var d = new Dust(); for (int i = 0; i < 3000; i++) d.Step(1 / 60f, i % 30 < 5 ? 1 : 0); for (int i = 0; i < Dust.Max; i++) { var p = d[i]; Assert.InRange(p.X, -0.03f, 1.03f); Assert.InRange(p.Y, -0.02f, 1.02f); Assert.InRange(p.Glow, 0, 1); }
        float Travel(float beat) { var q = new Dust(); var a = Enumerable.Range(0, Dust.Max).Select(i => q[i]).ToArray(); q.Step(1 / 60f, beat); return Enumerable.Range(0, Dust.Max).Sum(i => MathF.Abs(q[i].X - a[i].X)); } Assert.True(Travel(1) > Travel(0) * 3);
    }
    [Fact] public void Count_is_bounded() { Assert.Equal(70, Dust.Count(1)); Assert.Equal(Dust.Max, Dust.Count(9)); Assert.Equal(0, Dust.Count(-1)); }
}
public class AppSearchTests {
    static readonly FoundApp[] Apps = [new("Visual Studio Code", "vsc"), new("Google Chrome", "chrome"), new("Paramètres", "set"), new("Éditeur de registre", "reg"), new("Discord", "discord"), new("Bloc-notes", "note"), new("LibreOffice Writer", "lo"), new("Steam", "steam"), new("Discord Canary", "canary")];
    static string? First(string q) => AppSearch.Find(Apps, q, 5).FirstOrDefault()?.Id;
    [Theory] [InlineData("chr", "chrome")] [InlineData("CODE", "vsc")] [InlineData("vsc", "vsc")] [InlineData("param", "set")] [InlineData("editeur", "reg")] [InlineData("notes", "note")] [InlineData("office", "lo")] [InlineData("chorme", "chrome")] [InlineData("dicord", "discord")] [InlineData("goo chr", "chrome")] [InlineData("disc", "discord")] [InlineData("bloc notes", "note")]
    public void Finds(string q, string id) => Assert.Equal(id, First(q));
    [Theory] [InlineData("")] [InlineData("   ")] [InlineData("zzz")] [InlineData("'")] [InlineData("xq")] public void Nothing(string q) => Assert.Empty(AppSearch.Find(Apps, q, 5));
    [Fact] public void Apps_of_the_bar_come_first_at_equal_score() => Assert.Equal("b", AppSearch.Find([new("Note A", "a"), new("Note Beta", "b")], "note", 5, a => a.Id == "b")[0].Id);
    [Theory] [InlineData("Uninstall Python", "x", false)] [InlineData("Désinstaller Truc", "x", false)] [InlineData("Aide", @"C:\a\aide.CHM", false)] [InlineData("Site", "https://a.fr", false)] [InlineData("Discord", "d", true)] public void Keeps_only_real_apps(string n, string id, bool keep) => Assert.Equal(keep, AppSearch.Keep(n, id));
    [Fact] public void Emoji_typed_in_two_halves_does_not_crash() { foreach (var q in new[] { "\uD83D", "\uD83D\uDE00", "\uDE00", "disc\uD83D", "\uFFFF" }) AppSearch.Find(Apps, q, 5); Assert.Equal("discord", First("disc\uD83D")); }
    [Theory] [InlineData("Revo Uninstaller", true)] [InlineData("BCUninstaller", true)] [InlineData("Uninstall Steam", false)] [InlineData("Uninstaller", false)] [InlineData("Truc Désinstallation", false)] public void Uninstaller_tools_stay(string n, bool keep) => Assert.Equal(keep, AppSearch.Keep(n, "x"));
    [Fact] public void Weird_names_do_not_crash() { foreach (var n in new[] { "", " ", "-", "®", "日本語", "a" }) foreach (var q in new[] { "a", "test", "-", "日本", "abcd" }) AppSearch.Score(n, q); }
}
public class SearchLayoutTests {
    static LayoutResult L(int apps, bool search, float width = 0) => BarLayout.Compute(apps, new SizeF(1920, 700), 1920, 1, width, tray: true, search: search);
    [Fact] public void Magnifier_sits_between_start_and_apps() { var l = L(5, true); var s = l.Search!.Value; Assert.Equal(l.Start.Right, s.X, 2); Assert.Equal(s.Right, l.Icons[0].X, 2); Assert.Equal(HitKind.Search, BarLayout.HitTest(l, new(s.X + s.Width / 2, s.Y + 9)).Kind); Assert.True(l.Icons[^1].Right <= l.Tray!.Value.X + 0.1f); Assert.Equal(L(5, false).Bar.W + BarLayout.SearchWidth, l.Bar.W, 2); Assert.Equal(BarLayout.Natural(5, true, true), l.Bar.W, 2); }
    [Fact] public void Without_it_nothing_changes() { Assert.Null(L(5, false).Search); Assert.Equal(L(5, false).Start.Right, L(5, false).Icons[0].X, 2); }
    [Fact] public void Apps_win_over_the_magnifier_on_a_tiny_bar() { var l = L(6, true, BarLayout.MinWidth); Assert.Null(l.Search); Assert.Equal(L(6, false, BarLayout.MinWidth).Icons.Count, l.Icons.Count); Assert.NotNull(L(1, true).Search); Assert.NotNull(L(0, true).Search); }
    [Theory] [InlineData(30, 0f)] [InlineData(12, 400f)] [InlineData(60, 900f)] public void Never_overlaps(int apps, float width) { var l = L(apps, true, width); float right = l.More?.Right ?? l.Icons[^1].Right; Assert.True(right <= l.Tray!.Value.X + 0.1f, $"{right} {l.Tray}"); }
}
