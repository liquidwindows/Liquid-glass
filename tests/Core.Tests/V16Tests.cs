using System.Drawing;
using LiquidWindows.Core;
using Xunit;

public class ShutdownPlanTests {
    static readonly DateTime T = new(2026, 12, 29, 22, 0, 0);
    [Fact] public void Fires_once_at_the_hour() { var p = new ShutdownPlan(); p.In(TimeSpan.FromHours(1), T); Assert.False(p.Step(T.AddMinutes(59), false)); Assert.False(p.Warns(T.AddMinutes(58))); Assert.True(p.Warns(T.AddMinutes(59))); Assert.True(p.Step(T.AddHours(1), false)); Assert.False(p.Armed); Assert.False(p.Step(T.AddHours(1), false)); }
    [Fact] public void Cancel_stops_everything() { var p = new ShutdownPlan(); p.In(TimeSpan.FromMinutes(15), T); p.Cancel(); Assert.False(p.Step(T.AddMinutes(15), false)); p.WhenDownloaded(); p.Step(T, true); p.Cancel(); Assert.False(p.Step(T.AddMinutes(5), false)); Assert.False(p.Armed); }
    [Fact] public void Waking_from_sleep_does_not_shut_down() { var p = new ShutdownPlan(); p.In(TimeSpan.FromMinutes(15), T); Assert.False(p.Step(T.AddHours(8), false)); Assert.False(p.Armed); }
    [Fact] public void Always_leaves_a_minute() { var p = new ShutdownPlan(); p.In(TimeSpan.Zero, T); Assert.Equal(60, p.Left(T)); }
    [Fact] public void After_download_waits_for_one_then_for_calm() {
        var p = new ShutdownPlan(); p.WhenDownloaded(); Assert.False(p.Step(T.AddHours(1), false)); Assert.True(p.AfterDownload); p.Step(T, true); p.Step(T.AddSeconds(10), false); p.Step(T.AddSeconds(20), true); p.Step(T.AddSeconds(30), false);
        Assert.Null(p.At); Assert.False(p.Step(T.AddSeconds(60), false)); Assert.Equal(T.AddSeconds(120), p.At); Assert.True(p.Step(T.AddSeconds(120), false));
    }
}
public class AwakePlanTests {
    static readonly DateTime T = new(2026, 12, 29);
    [Fact] public void Ends_on_time() { var a = new AwakePlan(); Assert.False(a.Step(T, 80, true)); a.Start(TimeSpan.FromMinutes(30), T); Assert.True(a.Step(T.AddMinutes(29), 80, false)); Assert.False(a.Step(T.AddMinutes(30), 80, false)); }
    [Fact] public void Low_battery_stops_it_only_unplugged() { var a = new AwakePlan(); a.Start(null, T); Assert.True(a.Step(T, 5, true)); Assert.True(a.Step(T, 15, false)); Assert.False(a.Step(T, 14, false)); }
}
public class DownloadsTests {
    [Fact] public void Follows_growing_files_only() {
        var d = new Downloads(); Assert.False(d.Step([("jeu.zip.crdownload", 10), ("photo.png", 5)], 0)); Assert.Equal(1, d.Active); Assert.Equal("jeu.zip", d.Name); d.Step([("jeu.zip.crdownload", 10)], 19); Assert.Equal(1, d.Active); d.Step([("jeu.zip.crdownload", 10)], 21); Assert.Equal(0, d.Active);
        d.Step([("jeu.zip.crdownload", 30)], 22); Assert.Equal(30, d.Bytes); Assert.True(d.Step([("jeu.zip", 40)], 23)); Assert.Equal(0, d.Active); Assert.False(d.Step([], 24));
    }
    [Fact] public void Old_leftover_vanishing_is_not_a_finish() { var d = new Downloads(); d.Step([("a.part", 1)], 0); Assert.False(d.Step([], 60)); }
    [Theory] [InlineData("Unconfirmed 1234.crdownload", "")] [InlineData("Non confirmé 77.crdownload", "")] [InlineData("cours.pdf.part", "cours.pdf")] public void Hides_temporary_names(string n, string want) => Assert.Equal(want, Downloads.Title(n));
    [Fact] public void Weight_in_both_languages() { Assert.Equal("1,5 Go", Downloads.Weight(1610612736, false)); Assert.Equal("1.5 GB", Downloads.Weight(1610612736, true)); Assert.Equal("300 Mo", Downloads.Weight(314572800, false)); }
}
public class IslandTests {
    [Fact] public void Most_important_first() { Assert.Equal(ActivityKind.Shutdown, Island.Pick([new(ActivityKind.Awake), new(ActivityKind.Download), new(ActivityKind.Shutdown)]).Kind); Assert.Equal(ActivityKind.None, Island.Pick([default]).Kind); }
    [Fact] public void Liquid_rises_to_the_battery_then_leaves() { Assert.Equal(0, ChargeFill.At(0, 60).Level); Assert.Equal((0.6f, 1f), ChargeFill.At(2, 60)); Assert.Equal(default, ChargeFill.At(9, 60)); Assert.InRange(ChargeFill.At(2, 0).Level, 0.05f, 0.07f); }
}
public class ShelfTests {
    [Fact] public void Newest_first_without_doubles() { var s = new Shelf(); Assert.Equal(2, s.Add(["a", "b"])); Assert.Equal(["a", "b"], s.Items); Assert.Equal(0, s.Add(["B"])); Assert.Equal(["B", "a"], s.Items); Assert.True(s.Prune(p => p == "a")); Assert.Equal(["a"], s.Items); }
    [Fact] public void Keeps_thirty() { var s = new Shelf(); s.Add(Enumerable.Range(0, 50).Select(i => $"f{i}")); Assert.Equal(30, s.Items.Count); Assert.Equal("f0", s.Items[0]); }
}
public class DropletTests {
    static readonly RectangleF Area = new(20, 20, 1880, 1000); static readonly PointF Home = new(960, 1010);
    [Fact] public void Thrown_it_stays_on_screen_and_comes_home() {
        var d = new Droplet(); d.Step(0.016f, default, Home, Area, 1); d.Grab(Home); for (int i = 0; i < 12; i++) d.Step(1 / 60f, new(960 + i * 120, 1010 - i * 90), Home, Area, 1); d.Release(); Assert.True(d.Speed > 500);
        int n = 0; while (d.State != Droplet.Mode.Home && n++ < 2000) { d.Step(1 / 60f, default, Home, Area, 1); Assert.InRange(d.At.X, 20, 1900); Assert.InRange(d.At.Y, 20, 1020); Assert.True(float.IsFinite(d.Speed)); }
        Assert.True(n < 60 * 16); Assert.True(d.Bounces > 0); Assert.Equal(Home, d.At);
    }
    [Fact] public void Held_it_follows_the_mouse() { var d = new Droplet(); d.Grab(Home); for (int i = 0; i < 60; i++) d.Step(1 / 60f, new(300, 300), Home, Area, 1); Assert.InRange(d.At.X, 299, 301); Assert.Equal(Droplet.Mode.Held, d.State); }
    [Fact] public void A_frozen_frame_does_not_break_it() { var d = new Droplet(); d.Grab(Home); d.Step(0, new(0, 0), Home, Area, 1); d.Step(5, new(0, 0), Home, Area, 1); d.Release(); d.Step(5, default, Home, Area, 1); Assert.InRange(d.At.X, 20, 1900); }
}
