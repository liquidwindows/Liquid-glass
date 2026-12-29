using System.Text.Json;
using System.Text.RegularExpressions;

namespace LiquidWindows.Core;

/// `Folder` : dossier du jeu, pour reconnaitre ce qui tourne. `Launch` : adresse ou programme qui l'ouvre.
public sealed record Game(string Id, string Name, string Launch, string Folder, string? Cover = null);
/// Lit les fiches laissees par Steam et Epic sur le PC. Rien n'est demande a leurs sites.
public static class GameFiles {
    static string? Value(string vdf, string key) => Regex.Match(vdf, $"\"{key}\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.IgnoreCase) is { Success: true } m ? m.Groups[1].Value.Replace("\\\\", "\\").Replace("\\\"", "\"") : null;
    public static List<string> SteamLibraries(string vdf) => Regex.Matches(vdf, "\"path\"\\s+\"([^\"]+)\"").Select(m => m.Groups[1].Value.Replace("\\\\", "\\")).ToList();
    static readonly string[] Tools = ["Steamworks", "Proton", "Steam Linux Runtime", "SteamVR", "Redistributable", "Wallpaper Engine"];
    public static Game? Steam(string acf, string library) => Value(acf, "appid") is { Length: > 0 } id && id.All(char.IsDigit) && Value(acf, "name") is { Length: > 0 } n && Value(acf, "installdir") is { Length: > 0 } dir && !Tools.Any(t => n.Contains(t, StringComparison.OrdinalIgnoreCase))
        && (!int.TryParse(Value(acf, "StateFlags"), out int f) || (f & 4) != 0) ? new("steam:" + id, n, "steam://rungameid/" + id, Path.Combine(library, "steamapps", "common", dir)) : null;
    public static Game? Epic(string json) {
        try { using var d = JsonDocument.Parse(json); var r = d.RootElement; string S(string k) => r.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : ""; string app = S("AppName"), name = S("DisplayName"), at = S("InstallLocation");
            if (app.Length == 0 || name.Length == 0 || at.Length == 0 || !Regex.IsMatch(app, @"^[\w-]+$") || r.TryGetProperty("bIsApplication", out var a) && a.ValueKind == JsonValueKind.False) return null; return new("epic:" + app, name, $"com.epicgames.launcher://apps/{app}?action=launch&silent=true", at); } catch (JsonException) { return null; }
    }
    /// Le jeu dont le programme se trouve dans le dossier, au plus pres.
    public static Game? Of(IEnumerable<Game> games, string exe) => games.Where(g => g.Folder.Length > 3 && exe.StartsWith(g.Folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)).MaxBy(g => g.Folder.Length);
}

/// Roulette : la bande defile, ralentit et s'arrete pile sur le jeu tire.
public sealed class Roulette(int games, int pick, int laps = 4) {
    public const double Time = 3.4; public int Pick => pick;
    public double At(double t) { double goal = laps * games + pick, k = Math.Clamp(t / Time, 0, 1); return goal * (1 - Math.Pow(1 - k, 3)); }
    public static bool Done(double t) => t >= Time;
    /// Pas deux fois de suite le meme, s'il y a le choix.
    public static int Draw(int n, int last, Random r) { if (n <= 1) return 0; int i = r.Next(last >= 0 && last < n ? n - 1 : n); return last >= 0 && last < n && i >= last ? i + 1 : i; }
}

/// Secondes jouees par jour et par jeu, dans un fichier du PC. Un an est garde.
public sealed class PlayTime {
    public SortedDictionary<string, Dictionary<string, int>> Days { get; set; } = new(StringComparer.Ordinal); public Dictionary<string, string> Names { get; set; } = new();
    /// Remet d'aplomb un fichier abime.
    public void Repair() { Days ??= new(StringComparer.Ordinal); Names ??= new(); foreach (var k in Days.Where(d => d.Value is null).Select(d => d.Key).ToList()) Days.Remove(k); }
    static string Key(DateTime d) => d.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
    public void Add(Game g, int seconds, DateTime now) { if (seconds <= 0) return; Names[g.Id] = g.Name; if (!Days.TryGetValue(Key(now), out var d)) { Days[Key(now)] = d = new(); var old = Key(now.AddDays(-366)); foreach (var k in Days.Keys.Where(k => string.CompareOrdinal(k, old) < 0).ToList()) Days.Remove(k); } d[g.Id] = d.GetValueOrDefault(g.Id) + seconds; }
    public static DateTime Monday(DateTime d) => d.Date.AddDays(-(((int)d.DayOfWeek + 6) % 7));
    public int Total(DateTime from, DateTime to) => Range(from, to).Sum(d => d.Value.Values.Sum());
    IEnumerable<KeyValuePair<string, Dictionary<string, int>>> Range(DateTime from, DateTime to) => Days.Where(d => string.CompareOrdinal(d.Key, Key(from)) >= 0 && string.CompareOrdinal(d.Key, Key(to)) < 0);
    public List<(string Name, int Seconds)> Top(DateTime from, DateTime to) => Range(from, to).SelectMany(d => d.Value).GroupBy(g => g.Key).Select(g => (Names.GetValueOrDefault(g.Key, g.Key), g.Sum(x => x.Value))).OrderByDescending(x => x.Item2).ToList();
    public int All => Days.Values.Sum(d => d.Values.Sum());
    public static string Text(int s) => s < 60 ? "< 1 min" : s < 3600 ? $"{s / 60} min" : $"{s / 3600} h {s % 3600 / 60:00}";
}
