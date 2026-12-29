using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace LiquidWindows.Core;

/// Style a partager : l'apparence de la barre, du grand lecteur, ou des deux. Seuls les reglages de ces listes partent et sont acceptes :
/// jamais de note, de ville, d'emploi du temps, de liste d'applis, ni de reglage qui envoie quelque chose en ligne.
public sealed class Style {
    public const string Extension = ".liquidstyle", Prefix = "LW1-"; public const int MaxText = 20000;
    static readonly string[] BarNames = ["Theme", "ThemeHue", "ThemeAmount", "Size", "Strength", "Blur", "Contrast", "Stretch", "Matter", "MatterPower", "Shine", "ShinePower", "Pet", "Drop", "Charge", "IslandTop", "BassMode", "Bass", "BassPower", "PcSound", "PcPower", "Voice", "VoicePower",
        "Rim", "RimPower", "RimBeat", "RimDuo", "RimWave", "RimProgress", "PlayerTint", "PlayerLeft", "PlayerMini", "PlayerBounce", "PlayerFold", "CoverBack", "Vinyl", "CoverFlip", "Equalizer", "Karaoke", "LyricSize"];
    /// Le comportement du PC reste celui de la personne qui recoit.
    static readonly string[] Private = ["Saver", "SaverMinutes", "KeepOn"];
    public static readonly IReadOnlyList<PropertyInfo> Bar = BarNames.Select(n => typeof(Settings).GetProperty(n) ?? throw new MissingMemberException(n)).ToList();
    public static readonly IReadOnlyList<PropertyInfo> Player = typeof(Cinema).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanWrite && !Private.Contains(p.Name)).ToList();
    readonly List<(PropertyInfo P, object V)> bar = [], player = []; public bool HasBar => bar.Count > 0; public bool HasPlayer => player.Count > 0;

    public static string Export(Settings s, bool withBar, bool withPlayer) {
        static JsonObject Part(object o, IReadOnlyList<PropertyInfo> all) { var j = new JsonObject(); foreach (var p in all) j[p.Name] = JsonSerializer.SerializeToNode(p.GetValue(o), p.PropertyType); return j; }
        var root = new JsonObject { ["App"] = "Liquid Windows", ["Kind"] = "style" }; if (withBar) root["Bar"] = Part(s, Bar); if (withPlayer) root["Player"] = Part(s.Cinema, Player); return root.ToJsonString(new() { WriteIndented = true });
    }
    /// Le meme contenu, en un seul mot a coller dans un message.
    public static string Code(string json) {
        var small = JsonNode.Parse(json)!.ToJsonString(); using var ms = new MemoryStream(); using (var z = new DeflateStream(ms, CompressionLevel.SmallestSize, true)) z.Write(Encoding.UTF8.GetBytes(small));
        return Prefix + Convert.ToBase64String(ms.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
    /// Retrouve le code au milieu d'un message ; rend le texte tel quel s'il n'y en a pas.
    static string? Unpack(string text) {
        int i = text.IndexOf(Prefix, StringComparison.Ordinal); if (i < 0) return text; i += Prefix.Length; int n = i; while (n < text.Length && (char.IsAsciiLetterOrDigit(text[n]) || text[n] is '-' or '_')) n++;
        string b = text[i..n].Replace('-', '+').Replace('_', '/'); if (b.Length % 4 == 1) return null; b = b.PadRight((b.Length + 3) / 4 * 4, '=');
        try {
            using var z = new DeflateStream(new MemoryStream(Convert.FromBase64String(b)), CompressionMode.Decompress); var buf = new byte[MaxText + 1]; int got = z.ReadAtLeast(buf, buf.Length, false); // un petit code ne peut pas remplir la memoire
            return got > MaxText ? null : Encoding.UTF8.GetString(buf, 0, got);
        } catch (Exception e) when (e is FormatException or InvalidDataException) { return null; }
    }
    /// Lit un fichier, un code ou un ancien theme. Null si ce n'en est pas un : rien n'est alors change.
    public static Style? Read(string? text) {
        if (text is null || text.Length > MaxText || Unpack(text) is not { } json) return null; var r = new Style();
        try {
            if (JsonNode.Parse(json, null, new() { MaxDepth = 8 }) is not JsonObject root || root["App"]?.GetValue<string>() != "Liquid Windows") return null;
            if (root["Kind"]?.GetValue<string>() != "style") { var s = new Settings(); if (!ThemeFile.Import(json, s)) return null; foreach (var n in new[] { "Theme", "ThemeHue", "ThemeAmount", "Size", "Strength", "Blur", "Contrast", "BassMode", "PlayerTint" }) { var p = typeof(Settings).GetProperty(n)!; r.bar.Add((p, p.GetValue(s)!)); } return r; }
            foreach (var (name, all, to) in new[] { ("Bar", Bar, r.bar), ("Player", Player, r.player) }) if (root[name] is JsonObject part) foreach (var p in all) if (part.ContainsKey(p.Name)) { if (part[p.Name].Deserialize(p.PropertyType) is not { } v) return null; to.Add((p, v)); }
        } catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException or ArgumentException or NotSupportedException) { return null; }
        return r.HasBar || r.HasPlayer ? r : null;
    }
    public void Apply(Settings s, bool withBar, bool withPlayer) {
        if (withBar) foreach (var (p, v) in bar) p.SetValue(s, v);
        // Les elements sont recopies sur place : le grand lecteur ouvert garde les siens. Copies, car le meme style peut servir deux fois.
        if (withPlayer) foreach (var (p, v) in player) if (v is Block b && p.GetValue(s.Cinema) is Block mine) mine.Take(b); else p.SetValue(s.Cinema, v);
        s.Clamp();
    }
}
