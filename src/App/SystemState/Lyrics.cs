using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using LiquidWindows.Core;

namespace LiquidWindows.SystemState;

/// Paroles minutees de LRCLIB (gratuit, sans compte). Rien ne part tant que l'option est eteinte ; ensuite, titre, artiste et duree sont envoyes.
sealed class Lyrics {
    static readonly HttpClient http = Client(); readonly ConcurrentDictionary<string, LyricSheet?> known = new(); readonly ConcurrentDictionary<string, long> asked = new();
    static HttpClient Client() { var h = new HttpClient(Net.Handler()) { Timeout = TimeSpan.FromSeconds(12) }; h.DefaultRequestHeaders.UserAgent.ParseAdd("LiquidWindows"); return h; }
    static string Key(Track t) => t.Title + "\n" + t.Artist;
    public LyricSheet? For(Track t) {
        if (known.TryGetValue(Key(t), out var l)) return l; if (t.Web || t.Artist.Length == 0 || t.Duration < 20) return null; long now = Environment.TickCount64;
        if (asked.TryGetValue(Key(t), out long at) && now - at < 60000) return null; asked[Key(t)] = now; _ = Fetch(t); return null;
    }
    async Task Fetch(Track t) {
        if (known.Count > 60) { known.Clear(); asked.Clear(); }
        try {
            using var r = await http.GetAsync($"https://lrclib.net/api/get?artist_name={Uri.EscapeDataString(t.Artist)}&track_name={Uri.EscapeDataString(t.Title)}&duration={(int)Math.Round(t.Duration)}").ConfigureAwait(false);
            if (r.StatusCode == HttpStatusCode.NotFound) { known[Key(t)] = null; return; } r.EnsureSuccessStatusCode();
            using var d = JsonDocument.Parse(await r.Content.ReadAsStringAsync().ConfigureAwait(false)); string? P(string n) => d.RootElement.TryGetProperty(n, out var s) && s.ValueKind == JsonValueKind.String ? s.GetString() : null; known[Key(t)] = LyricSheet.ParseWords(P("lyricsfile")) ?? LyricSheet.Parse(P("syncedLyrics"));
        } catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException) { Console.Error.WriteLine($"paroles : {e.Message}"); }
    }
    /// Pour les essais.
    public void Put(Track t, string lrc) => known[Key(t)] = LyricSheet.ParseWords(lrc) ?? LyricSheet.Parse(lrc);
}
