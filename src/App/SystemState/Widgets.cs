using System.Runtime.InteropServices;
using LiquidWindows.Core;

namespace LiquidWindows.SystemState;

/// Meteo (Open-Meteo, sans compte) et charge du PC. Rien ne part sur Internet tant qu'aucune ville n'est choisie.
sealed class WidgetData : IDisposable {
    static readonly HttpClient http = new(Net.Handler()) { Timeout = TimeSpan.FromSeconds(10) };
    readonly System.Threading.Timer timer; City? city; double nextFetch; int fetching; volatile bool active; long idle0, all0; int searchId;
    public volatile Weather? Weather; public volatile bool Failed; public volatile IReadOnlyList<City> Found = []; public volatile string SearchState = "";
    public int Cpu { get; private set; } public int Memory { get; private set; }
    public WidgetData() => timer = new(_ => { try { Tick(); } catch (Exception e) { Console.Error.WriteLine($"widget : {e.Message}"); } });
    public bool Active { set { if (active == value) return; active = value; timer.Change(value ? 0 : Timeout.Infinite, value ? 1000 : Timeout.Infinite); } }
    public City? City { set { if (city == value) return; city = value; Weather = null; Failed = false; Volatile.Write(ref nextFetch, 0); } }
    static double Now => Environment.TickCount64 / 1000.0;
    void Tick() {
        if (GetSystemTimes(out long idle, out long kernel, out long user)) { long all = kernel + user, da = all - all0; if (all0 != 0 && da > 0) Cpu = (int)Math.Clamp(100 - 100 * (idle - idle0) / da, 0, 100); idle0 = idle; all0 = all; }
        var m = new MEM { Size = 64 }; if (GlobalMemoryStatusEx(ref m)) Memory = (int)m.Load;
        if (city is { } c && Now >= Volatile.Read(ref nextFetch) && Interlocked.Exchange(ref fetching, 1) == 0) _ = Fetch(c);
    }
    async Task Fetch(City c) {
        Volatile.Write(ref nextFetch, Now + 1800);
        try { var w = Core.Weather.Parse(await http.GetStringAsync(Core.Weather.Url(c))); if (c == city) { Weather = w; Failed = false; } }
        catch (Exception e) { Console.Error.WriteLine($"meteo : {e.Message}"); Failed = true; Volatile.Write(ref nextFetch, Now + 120); }
        finally { fetching = 0; }
    }
    /// Cherche une ville apres une courte pause dans la frappe.
    public async void Search(string text) {
        int id = ++searchId; text = text.Trim(); if (text.Length < 2) { Found = []; SearchState = ""; return; }
        SearchState = "Recherche…"; await Task.Delay(400).ConfigureAwait(false); if (id != searchId) return;
        try { var r = Core.Weather.ParseCities(await http.GetStringAsync(Core.Weather.SearchUrl(text)).ConfigureAwait(false)); if (id == searchId) { Found = r; SearchState = r.Count == 0 ? "Aucune ville trouvée" : ""; } }
        catch (Exception e) { Console.Error.WriteLine($"ville : {e.Message}"); if (id == searchId) { Found = []; SearchState = "Pas de connexion, réessaie"; } }
    }
    [StructLayout(LayoutKind.Sequential)] struct MEM { public uint Size, Load; public ulong A, B, C, D, E, F, G; }
    [DllImport("kernel32")] static extern bool GlobalMemoryStatusEx(ref MEM m);
    [DllImport("kernel32")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    public void Dispose() => timer.Dispose();
}
