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
        d.Step([("jeu.zip.crdownload", 30)], 22); Assert.Equal(30, d.Bytes); Assert.True(d.Step([("jeu.zip", 40)], 23)); Assert.Equal(0, d.Active); Assert.False(d.Step(Array.Empty<(string, long)>(), 24));
    }
    [Fact] public void Old_leftover_vanishing_is_not_a_finish() { var d = new Downloads(); d.Step([("a.part", 1)], 0); Assert.False(d.Step(Array.Empty<(string, long)>(), 60)); }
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
public class QrTests {
    [Fact] public void Known_format_bits() { Assert.Equal(0b101010000010010, Qr.FormatBits(0)); Assert.Equal(0b100000011001110, Qr.FormatBits(5)); }
    [Fact] public void Known_error_correction() => Assert.Equal(new byte[] { 196, 35, 39, 119, 235, 215, 231, 226, 93, 23 }, Qr.Remainder([32, 91, 11, 120, 209, 114, 220, 77, 67, 64, 236, 17, 236, 17, 236, 17], 10));
    [Theory] [InlineData(14, 21)] [InlineData(15, 25)] [InlineData(213, 57)] public void Grows_with_the_text(int n, int size) => Assert.Equal(size, new Qr(new string('a', n)).Size);
    [Fact] public void Refuses_what_does_not_fit() => Assert.Throws<ArgumentException>(() => new Qr(new string('a', 214)));
}
public class LessonsTests {
    static string Cal(string body) => "BEGIN:VCALENDAR\r\nBEGIN:VEVENT\r\n" + body.Replace("|", "\r\n") + "\r\nEND:VEVENT\r\nEND:VCALENDAR\r\n"; static readonly DateTime T = new(2026, 12, 28, 9, 0, 0); // lundi
    [Fact] public void Reads_a_lesson_with_folds() { var l = Lessons.Parse(Cal("SUMMARY:Maths\\, gro|\tupe 2|LOCATION:B12|DTSTART:20261228T100000|DTEND:20261228T113000")).Next(T).Single(); Assert.Equal(("Maths, groupe 2", "B12", new DateTime(2026, 12, 28, 10, 0, 0), new DateTime(2026, 12, 28, 11, 30, 0)), (l.Title, l.Place, l.Start, l.End)); }
    [Fact] public void Current_lesson_stays_until_its_end() { var l = Lessons.Parse(Cal("SUMMARY:A|DTSTART:20261228T080000|DTEND:20261228T091500")); Assert.Single(l.Next(T)); Assert.Empty(l.Next(T.AddMinutes(15))); }
    [Fact] public void Repeats_every_other_week_except_one() {
        var l = Lessons.Parse(Cal("SUMMARY:B|DTSTART:20261130T100000|DTEND:20261130T110000|RRULE:FREQ=WEEKLY;INTERVAL=2;BYDAY=MO,WE;UNTIL=20270131|EXDATE:20261230T100000")); Assert.Equal([new(2026, 12, 28, 10, 0, 0), new(2027, 1, 11, 10, 0, 0)], l.Next(T, 5, 15).Select(x => x.Start));
    }
    [Fact] public void Cancelled_all_day_and_alarms_are_ignored() { Assert.Empty(Lessons.Parse(Cal("SUMMARY:C|STATUS:CANCELLED|DTSTART:20261228T100000")).Next(T)); Assert.Equal(0, Lessons.Parse(Cal("SUMMARY:Noel|DTSTART;VALUE=DATE:20261228")).Count); Assert.Equal("D", Lessons.Parse(Cal("SUMMARY:D|DTSTART:20261228T100000|BEGIN:VALARM|SUMMARY:Rappel|END:VALARM")).Next(T).Single().Title); }
    [Fact] public void A_moved_lesson_replaces_the_usual_one() { var s = Cal("UID:1|SUMMARY:E|DTSTART:20261228T100000|DTEND:20261228T110000|RRULE:FREQ=DAILY;COUNT=2") + Cal("UID:1|SUMMARY:E|RECURRENCE-ID:20261228T100000|DTSTART:20261228T140000|DTEND:20261228T150000"); Assert.Equal([14, 10], Lessons.Parse(s).Next(T).Select(x => x.Start.Hour)); }
    [Fact] public void Time_zones_become_local() { var l = Lessons.Parse(Cal("SUMMARY:F|DTSTART:20261228T100000Z|DTEND:20261228T110000Z")).Next(T.AddDays(-1)).Single(); Assert.Equal(new DateTime(2026, 12, 28, 10, 0, 0, DateTimeKind.Utc).ToLocalTime(), l.Start); }
    [Theory] [InlineData("webcal://a.fr/x.ics", "https://a.fr/x.ics")] [InlineData("https://a.fr/x", "https://a.fr/x")] [InlineData("http://a.fr/x", null)] [InlineData("file:///c:/x", null)] [InlineData("bonjour", null)] public void Only_safe_links(string s, string? want) => Assert.Equal(want, Lessons.Link(s));
    [Fact] public void Garbage_is_harmless() { Assert.Empty(Lessons.Parse("").Next(T)); Assert.Empty(Lessons.Parse("BEGIN:VEVENT\nDTSTART:pas une date\nRRULE:x\nEND:VEVENT").Next(T)); }
}
public class GamesTests {
    const string Acf = "\"AppState\"\n{\n\t\"appid\"\t\t\"105600\"\n\t\"name\"\t\t\"Terraria\"\n\t\"StateFlags\"\t\t\"4\"\n\t\"installdir\"\t\t\"Terraria\"\n}";
    [Fact] public void Reads_steam() { var g = GameFiles.Steam(Acf, @"D:\Steam")!; Assert.Equal(("Terraria", "steam://rungameid/105600", @"D:\Steam\steamapps\common\Terraria"), (g.Name, g.Launch, g.Folder)); Assert.Null(GameFiles.Steam(Acf.Replace("Terraria", "Steamworks Common Redistributables"), "D:")); Assert.Null(GameFiles.Steam(Acf.Replace("\"4\"", "\"1026\""), "D:")); Assert.Null(GameFiles.Steam("", "")); Assert.Equal([@"C:\Steam"], GameFiles.SteamLibraries("\"path\"\t\t\"C:\\\\Steam\"")); }
    [Fact] public void Reads_epic() { Assert.Equal("epic:Fortnite", GameFiles.Epic("{\"AppName\":\"Fortnite\",\"DisplayName\":\"Fortnite\",\"InstallLocation\":\"C:\\\\F\"}")!.Id); Assert.Null(GameFiles.Epic("{\"AppName\":\"a&b\",\"DisplayName\":\"x\",\"InstallLocation\":\"C:\"}")); Assert.Null(GameFiles.Epic("pas du json")); }
    [Fact] public void Knows_the_running_game() { Game a = new("a", "A", "", @"C:\Jeux\Foo"), b = new("b", "B", "", @"C:\Jeux\Foo\Bar"); Assert.Equal(b, GameFiles.Of([a, b], @"c:\jeux\foo\bar\x.exe")); Assert.Null(GameFiles.Of([a], @"C:\Jeux\Foobar\x.exe")); }
    [Fact] public void Roulette_lands_on_the_pick() { var r = new Roulette(5, 3); Assert.Equal(0, r.At(0)); Assert.Equal(3, r.At(9) % 5); double last = 0; for (double t = 0; t < 4; t += 0.05) { Assert.True(r.At(t) >= last); last = r.At(t); } var x = new Random(1); for (int i = 0; i < 200; i++) { int d = Roulette.Draw(4, 2, x); Assert.InRange(d, 0, 3); Assert.NotEqual(2, d); } Assert.Equal(0, Roulette.Draw(1, 0, x)); }
    [Fact] public void Week_starts_on_monday() { var p = new PlayTime(); Game g = new("a", "A", "", ""); p.Add(g, 100, new(2026, 12, 27, 23, 0, 0)); p.Add(g, 4000, new(2026, 12, 28, 1, 0, 0)); var m = PlayTime.Monday(new(2026, 12, 29)); Assert.Equal(new DateTime(2026, 12, 28), m); Assert.Equal(4000, p.Total(m, m.AddDays(7))); Assert.Equal(("A", 100), p.Top(m.AddDays(-7), m).Single()); Assert.Equal("1 h 06", PlayTime.Text(4000)); }
}
public class TrophiesTests {
    [Fact] public void Unlocks_once() { var t = new Trophies(); Assert.Equal("lancer", t.Add("lancer")!.Id); Assert.Null(t.Add("lancer")); Assert.Null(t.Add("inconnu")); for (int i = 0; i < 99; i++) Assert.Null(t.Add("rebond")); Assert.False(t.Unlocked("lunettes")); Assert.NotNull(t.Add("rebond", 50)); Assert.True(t.Unlocked("lunettes")); Assert.Equal(100, t.At("rebond")); }
    [Fact] public void Different_things_count_once() { var t = new Trophies(); t.AddOnce("theme", "neon"); t.AddOnce("theme", "neon"); Assert.Equal(1, t.At("theme")); Assert.Equal(Trophies.All.Length, Trophies.All.Select(x => x.Id).Distinct().Count()); }
}
public class LiquidTests {
    [Fact] public void Digits_stay_in_their_box_and_melt() { for (int a = 0; a < 10; a++) for (int b = 0; b < 10; b++) foreach (var t in new[] { 0, 0.3f, 1 }) { var p = LiquidDigits.Between(a, b, t); Assert.Equal(LiquidDigits.Points, p.Length); Assert.All(p, q => { Assert.InRange(q.X, -0.02f, 1.02f); Assert.InRange(q.Y, -0.02f, 1.72f); }); } var (u, v) = (LiquidDigits.Between(3, 3, 0), LiquidDigits.Between(8, 3, 1)); for (int i = 0; i < u.Length; i++) { Assert.Equal(u[i].X, v[i].X, 3); Assert.Equal(u[i].Y, v[i].Y, 3); } }
    [Fact] public void Digits_have_even_points() { for (int a = 0; a < 10; a++) { var p = LiquidDigits.Between(a, a, 0); for (int i = 1; i < p.Length; i++) Assert.InRange(MathF.Abs(p[i].X - p[i - 1].X) + MathF.Abs(p[i].Y - p[i - 1].Y), 0.01f, 0.25f); } }
    [Fact] public void Fog_is_wiped_then_comes_back() { var f = new Fog(80, 40); f.Wipe(10, 20, 60, 20, 5); Assert.Equal(0, f[30, 20]); Assert.Equal(1, f[30, 35]); f.Wipe(-50, -50, 200, 90, 6); for (int i = 0; i < 400; i++) f.Step(0.1f); Assert.Equal(1, f[30, 20]); Assert.Equal(0, f.Drips); }
    [Fact] public void Pet_mood() { Assert.Equal(Mood.Happy, PetMind.Of(true, true, 1, 0, 12)); Assert.Equal(Mood.Worried, PetMind.Of(false, true, 1, 0, 12)); Assert.Equal(Mood.Dance, PetMind.Of(false, false, 0.5f, 99, 12)); Assert.Equal(Mood.Awake, PetMind.Of(false, false, 0, 10, 12)); Assert.Equal(Mood.Asleep, PetMind.Of(false, false, 0, 10, 2)); }
    [Fact] public void Settings_refuse_nonsense() { var s = new Settings { Pet = "x", Matter = "x", PetWear = "x", MatterPower = float.NaN, Lessons = "file:///c:/x" }; s.Clamp(); Assert.Equal(("chat", "verre", "", 0.8f, null), (s.Pet, s.Matter, s.PetWear, s.MatterPower, s.Lessons)); }
}
public class ReviewTests {
    static readonly DateTime Now = new(2026, 12, 29, 12, 0, 0);
    static string Cal(string more) => $"BEGIN:VEVENT\nSUMMARY:X\nDTSTART:20261201T100000\n{more}\nEND:VEVENT";
    [Theory] [InlineData("DTEND:20261201T110000\nRRULE:FREQ=DAILY;UNTIL=99991231")] [InlineData("RRULE:FREQ=WEEKLY;BYDAY=MO;BYDAY=TU")] [InlineData("DTEND:99991231T235959\nRRULE:FREQ=DAILY")] [InlineData("DTEND;TZID=Nulle/Part:20261201T110000\nRRULE:FREQ=DAILY")]
    public void Strange_calendars_do_not_break(string more) { var l = Lessons.Parse(Cal(more)); Assert.Equal(1, l.Count); Assert.All(l.Next(Now), x => Assert.True(x.End > Now)); }
    [Fact] public void Old_series_keep_their_rhythm_and_are_fast() { var ics = string.Concat(Enumerable.Range(0, 400).Select(i => "BEGIN:VEVENT\nSUMMARY:X\nDTSTART:20160104T080000\nDTEND:20160104T090000\nRRULE:FREQ=WEEKLY;INTERVAL=2\nEND:VEVENT\n")); var l = Lessons.Parse(ics); var w = System.Diagnostics.Stopwatch.StartNew(); var n = l.Next(Now, 400); Assert.True(w.ElapsedMilliseconds < 300); Assert.All(n, x => { Assert.Equal(DayOfWeek.Monday, x.Start.DayOfWeek); Assert.Equal(0, (x.Start.Date - new DateTime(2016, 1, 4)).Days % 14); }); Assert.NotEmpty(n); }
    [Fact] public void Paused_download_does_not_shut_down() { var d = new Downloads(); d.Step([("a.crdownload", 1)], 0); d.Step([("a.crdownload", 2)], 5); d.Step([("a.crdownload", 2)], 500); Assert.Equal((0, 1), (d.Active, d.Pending)); d.Step(Array.Empty<(string, long)>(), 501); Assert.Equal(0, d.Pending); }
    [Fact] public void Old_leftover_is_ignored() { var d = new Downloads(); d.Step([("vieux.part", 9, false)], 0); Assert.Equal((0, 0), (d.Active, d.Pending)); d.Step([("vieux.part", 10, false)], 2); Assert.Equal((1, 1), (d.Active, d.Pending)); }
    [Fact] public void Waking_up_gives_a_full_minute() { var p = new ShutdownPlan(); p.In(TimeSpan.FromMinutes(30), Now); var late = Now.AddMinutes(30.5); p.Resumed(late); Assert.False(p.Step(late, false)); Assert.Equal(60, p.Left(late)); Assert.True(p.Step(late.AddSeconds(60), false)); p.In(TimeSpan.FromMinutes(30), Now); p.Resumed(Now.AddHours(8)); Assert.False(p.Step(Now.AddHours(8), false)); Assert.False(p.Armed); }
    [Fact] public void Small_files_have_a_size() { Assert.Equal("200 Ko", Downloads.Weight(204800, false)); Assert.Equal("1 KB", Downloads.Weight(12, true)); Assert.Equal("0 Ko", Downloads.Weight(0, false)); }
    [Fact] public void Damaged_play_time_is_repaired() { var t = System.Text.Json.JsonSerializer.Deserialize<PlayTime>("{\"Days\":null,\"Names\":null}")!; t.Repair(); Assert.Equal(0, t.All); t = System.Text.Json.JsonSerializer.Deserialize<PlayTime>("{\"Days\":{\"2026-12-28\":null}}")!; t.Repair(); Assert.Equal(0, t.All); }
}
