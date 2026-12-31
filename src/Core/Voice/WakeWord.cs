namespace LiquidWindows.Core;

/// Reconnait le nom de l'assistant dans ce qui a ete entendu, avec les facons de l'entendre apprises pendant l'entrainement.
public sealed class WakeWord(string name, IEnumerable<string>? learned = null, float ease = 0.5f) {
    readonly string key = Words.Sound(name); readonly HashSet<string> known = [.. (learned ?? []).Select(Words.Plain)]; readonly float least = 0.9f - 0.24f * Math.Clamp(ease, 0, 1);
    /// Mots courants qui ressemblent trop a un nom : jamais pris pour lui.
    static readonly HashSet<string> Never = ["j arrive", "service", "j avais", "j avis", "servir", "arrive", "jamais", "avis", "gratis"];
    /// Vrai si l'assistant est appele ; `rest` : ce qui suit (ou precede) son nom.
    public bool Hears(string heard, out string rest) {
        rest = ""; var w = Words.Plain(heard).Split(' ', StringSplitOptions.RemoveEmptyEntries); if (w.Length == 0 || key.Length == 0) return false;
        for (int at = 0; at < Math.Min(3, w.Length); at++) for (int n = Math.Min(3, w.Length - at); n >= 1; n--) if (Is(string.Join(' ', w, at, n))) { rest = string.Join(' ', w.Skip(at + n)); if (rest.Length == 0 && at > 1) rest = string.Join(' ', w.Take(at)); return true; }
        // « Ouvre Discord, Jarvis »
        for (int n = Math.Min(2, w.Length - 1); n >= 1; n--) if (w.Length > 3 && Is(string.Join(' ', w, w.Length - n, n))) { rest = string.Join(' ', w.Take(w.Length - n)); return true; }
        return false;
    }
    bool Is(string s) {
        if (known.Contains(s)) return true; if (Never.Contains(s)) return false; string k = Words.Sound(s); if (k.Length < 3) return false;
        // Deux ou trois mots colles doivent vraiment donner le nom.
        return Words.Like(k, key) >= (s.Contains(' ') ? MathF.Max(0.85f, least) : least);
    }
    /// Ce qui a ete entendu a la place du nom, pendant l'entrainement ; null si ce n'est pas exploitable.
    public string? Learn(string heard) { string s = Words.Plain(heard); if (s.Length < 3 || s.Split(' ').Length > 3 || Never.Contains(s) || !s.Any(char.IsLetter)) return null; if (Hears(heard, out var rest) && rest.Length == 0) return null; known.Add(s); return s; }
}

/// Ordres mal entendus pendant l'entrainement, et ce qu'ils voulaient dire.
public sealed class HeardAs { public string Heard { get; set; } = ""; public string Means { get; set; } = ""; }
