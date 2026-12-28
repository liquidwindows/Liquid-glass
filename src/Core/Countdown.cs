namespace LiquidWindows.Core;

public static class Countdown {
    public static string Text(TimeSpan left) { int s = (int)Math.Ceiling(Math.Max(0, left.TotalSeconds)); return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}"; }
}

public static class MonthGrid {
    /// Semaines completes du lundi au dimanche qui couvrent le mois.
    public static DateOnly[][] Weeks(int year, int month) {
        var first = new DateOnly(year, month, 1); var d = first.AddDays(-(((int)first.DayOfWeek + 6) % 7)); var weeks = new List<DateOnly[]>();
        do { var start = d; weeks.Add(Enumerable.Range(0, 7).Select(i => start.AddDays(i)).ToArray()); d = d.AddDays(7); } while (d.Month == month && d.Year == year);
        return weeks.ToArray();
    }
}
