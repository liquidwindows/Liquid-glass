using System.Globalization;
using System.Text.Json;

namespace LiquidWindows.Core;

public sealed record City(string Name, string Region, double Lat, double Lon);
public readonly record struct Day(DateOnly Date, int Code, int Min, int Max);
public sealed record Weather(int Temp, int Feels, int Code, bool IsDay, IReadOnlyList<Day> Days) {
    static string N(double d) => Math.Round(d, 2).ToString(CultureInfo.InvariantCulture);
    // Coordonnees arrondies a un kilometre environ : le service n'a pas besoin de mieux.
    public static string Url(City c) => $"https://api.open-meteo.com/v1/forecast?latitude={N(c.Lat)}&longitude={N(c.Lon)}&current=temperature_2m,apparent_temperature,weather_code,is_day&daily=weather_code,temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=5";
    public static string SearchUrl(string name) => $"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(name)}&count=5&language={L.Code}&format=json";

    public static Weather Parse(string json) {
        using var doc = JsonDocument.Parse(json); var c = doc.RootElement.GetProperty("current"); var d = doc.RootElement.GetProperty("daily");
        static int I(JsonElement e) => (int)Math.Round(e.GetDouble(), MidpointRounding.AwayFromZero);
        var t = d.GetProperty("time"); var days = new List<Day>();
        for (int i = 0; i < t.GetArrayLength(); i++) days.Add(new(DateOnly.Parse(t[i].GetString()!, CultureInfo.InvariantCulture), I(d.GetProperty("weather_code")[i]), I(d.GetProperty("temperature_2m_min")[i]), I(d.GetProperty("temperature_2m_max")[i])));
        return new(I(c.GetProperty("temperature_2m")), I(c.GetProperty("apparent_temperature")), I(c.GetProperty("weather_code")), I(c.GetProperty("is_day")) == 1, days);
    }
    public static List<City> ParseCities(string json) {
        using var doc = JsonDocument.Parse(json); if (!doc.RootElement.TryGetProperty("results", out var r)) return [];
        string S(JsonElement e, string k) => e.TryGetProperty(k, out var v) ? v.GetString() ?? "" : "";
        return r.EnumerateArray().Select(e => new City(S(e, "name"), string.Join(", ", new[] { S(e, "admin1"), S(e, "country") }.Where(x => x.Length > 0)), e.GetProperty("latitude").GetDouble(), e.GetProperty("longitude").GetDouble())).ToList();
    }
    /// Codes meteo de l'OMM.
    public static (string Icon, string Text) Describe(int code, bool day = true) => code switch {
        0 => (day ? "☀️" : "🌙", "Ciel dégagé"), 1 => (day ? "🌤️" : "🌙", "Peu nuageux"), 2 => (day ? "⛅" : "☁️", "Nuages épars"), 3 => ("☁️", "Couvert"),
        45 or 48 => ("🌫️", "Brouillard"), >= 51 and <= 57 => ("🌦️", "Bruine"), >= 61 and <= 67 => ("🌧️", "Pluie"), >= 71 and <= 77 or 85 or 86 => ("❄️", "Neige"),
        >= 80 and <= 82 => ("🌦️", "Averses"), >= 95 => ("⛈️", "Orage"), _ => ("☁️", "Variable") };
}
