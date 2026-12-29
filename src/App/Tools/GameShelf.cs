using System.Runtime.InteropServices;
using System.Text.Json;
using LiquidWindows.Core;
using Microsoft.Win32;

namespace LiquidWindows.Tools;

/// Jeux installes (Steam, Epic, Riot) lus sur le PC, et temps passe dans celui qui est devant.
sealed unsafe class GameShelf(string file) {
    public volatile IReadOnlyList<Game>? All; int reading; PlayTime? time; public PlayTime Time => time ??= Load(); bool dirty; double saveAt;
    PlayTime Load() { try { return File.Exists(file) ? JsonSerializer.Deserialize<PlayTime>(File.ReadAllText(file)) ?? new() : new(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return new(); } }
    public void Save() { if (!dirty) return; dirty = false; try { Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(Time)); File.Move(file + ".tmp", file, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Console.Error.WriteLine($"temps de jeu : {e.Message}"); } }
    public void Forget() { time = new(); dirty = true; Save(); }
    public void Refresh(Action? done = null) { if (Interlocked.Exchange(ref reading, 1) != 0) return; Task.Run(() => { try { All = Read(); } catch (Exception e) { Console.Error.WriteLine($"jeux : {e.Message}"); All ??= []; } finally { reading = 0; } done?.Invoke(); }); }
    static string Text(string f) { try { return new FileInfo(f) is { Exists: true, Length: < 4_000_000 } ? File.ReadAllText(f) : ""; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return ""; } }
    static IEnumerable<string> Files(string dir, string pattern) { try { return Directory.Exists(dir) ? Directory.GetFiles(dir, pattern) : []; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; } }
    static List<Game> Read() {
        var r = new List<Game>();
        if (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) is string steam) {
            steam = steam.Replace('/', '\\'); var cache = Path.Combine(steam, "appcache", "librarycache");
            foreach (var lib in GameFiles.SteamLibraries(Text(Path.Combine(steam, "steamapps", "libraryfolders.vdf"))).DefaultIfEmpty(steam)) foreach (var f in Files(Path.Combine(lib, "steamapps"), "appmanifest_*.acf")) if (GameFiles.Steam(Text(f), lib) is { } g) r.Add(g with { Cover = Cover(cache, g.Id[6..]) });
        }
        var data = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        foreach (var f in Files(Path.Combine(data, "Epic", "EpicGamesLauncher", "Data", "Manifests"), "*.item")) if (GameFiles.Epic(Text(f)) is { } g) r.Add(g);
        r.AddRange(Riot(data)); return r.DistinctBy(g => g.Id).OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }
    static string? Cover(string cache, string id) { foreach (var f in new[] { Path.Combine(cache, id, "library_600x900.jpg"), Path.Combine(cache, id + "_library_600x900.jpg") }) if (File.Exists(f)) return f; try { return Directory.Exists(Path.Combine(cache, id)) ? Directory.EnumerateFiles(Path.Combine(cache, id), "library_600x900.jpg", SearchOption.AllDirectories).FirstOrDefault() : null; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; } }
    static IEnumerable<Game> Riot(string data) {
        string client; try { using var d = JsonDocument.Parse(Text(Path.Combine(data, "Riot Games", "RiotClientInstalls.json"))); client = d.RootElement.TryGetProperty("rc_default", out var c) ? c.GetString() ?? "" : ""; } catch (JsonException) { yield break; } if (!File.Exists(client)) yield break;
        foreach (var (id, name) in new[] { ("valorant", "VALORANT"), ("league_of_legends", "League of Legends"), ("bacon", "Legends of Runeterra") }) {
            string yaml = Text(Path.Combine(data, "Riot Games", "Metadata", id + ".live", id + ".live.product_settings.yaml")); var m = System.Text.RegularExpressions.Regex.Match(yaml, "product_install_full_path:\\s*\"?([^\"\\r\\n]+)"); if (!m.Success) continue; var dir = m.Groups[1].Value.Trim().Replace('/', '\\'); if (Directory.Exists(dir)) yield return new("riot:" + id, name, "riot:" + client + "|" + id, dir);
        }
    }
    public static void Launch(Game g) {
        if (!g.Launch.StartsWith("riot:")) { Shell.Apps.Open(g.Launch); return; } var p = g.Launch[5..].Split('|');
        try { using var _ = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(p[0], $"--launch-product={p[1]} --launch-patchline=live") { UseShellExecute = false }); } catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException) { Console.Error.WriteLine($"jeu : {e.Message}"); }
    }
    nint lastWindow; Game? front; double tick;
    /// Une fois par seconde. Compte seulement un jeu connu, devant, et quelqu'un devant le PC (10 min sans rien toucher au plus).
    public void Step(bool on) {
        double now = Environment.TickCount64 / 1000.0; double dt = now - tick; tick = now; if (!on) return; if (All is null) { Refresh(); return; }
        nint h = Native.GetForegroundWindow(); if (h != lastWindow) { lastWindow = h; front = Exe(h) is { } exe ? GameFiles.Of(All, exe) : null; }
        if (front is null || dt is <= 0 or > 5 || Native.IdleSeconds() > 600) { if (front is null) Save(); return; } Time.Add(front, (int)Math.Round(dt), DateTime.Now); dirty = true; if (now > saveAt) { saveAt = now + 60; Save(); }
    }
    static string? Exe(nint h) { if (h == 0) return null; Native.GetWindowThreadProcessId(h, out var pid); nint p = Native.OpenProcess(0x1000, false, pid); if (p == 0) return null; try { var b = stackalloc char[1024]; uint n = 1024; return Native.QueryFullProcessImageNameW(p, 0, b, ref n) ? new(b, 0, (int)n) : null; } finally { Native.CloseHandle(p); } }
}
