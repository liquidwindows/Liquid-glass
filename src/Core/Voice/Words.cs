using System.Globalization;
using System.Text;

namespace LiquidWindows.Core;

/// Texte entendu remis a plat : minuscules, sans accents ni ponctuation, nombres en chiffres.
public static class Words {
    static readonly Dictionary<string, int> Small = new() {
        ["zero"] = 0, ["un"] = 1, ["une"] = 1, ["deux"] = 2, ["trois"] = 3, ["quatre"] = 4, ["cinq"] = 5, ["six"] = 6, ["sept"] = 7, ["huit"] = 8, ["neuf"] = 9, ["dix"] = 10, ["onze"] = 11, ["douze"] = 12, ["treize"] = 13, ["quatorze"] = 14, ["quinze"] = 15, ["seize"] = 16,
        ["vingt"] = 20, ["vingts"] = 20, ["trente"] = 30, ["quarante"] = 40, ["cinquante"] = 50, ["soixante"] = 60, ["septante"] = 70, ["huitante"] = 80, ["octante"] = 80, ["nonante"] = 90,
        ["zeros"] = 0, ["one"] = 1, ["two"] = 2, ["three"] = 3, ["four"] = 4, ["five"] = 5, ["seven"] = 7, ["eight"] = 8, ["nine"] = 9, ["ten"] = 10, ["eleven"] = 11, ["twelve"] = 12, ["thirteen"] = 13, ["fourteen"] = 14, ["fifteen"] = 15, ["sixteen"] = 16, ["seventeen"] = 17, ["eighteen"] = 18, ["nineteen"] = 19,
        ["twenty"] = 20, ["thirty"] = 30, ["forty"] = 40, ["fifty"] = 50, ["sixty"] = 60, ["seventy"] = 70, ["eighty"] = 80, ["ninety"] = 90 };
    public static string Plain(string s) {
        var b = new StringBuilder(s.Length + 8);
        foreach (char c in s.ToLowerInvariant().Replace("œ", "oe").Replace("%", " pour cent ").Normalize(NormalizationForm.FormD)) {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            b.Append(char.IsLetterOrDigit(c) || c is '+' or '*' or '/' ? c : c is ',' or '.' && b.Length > 0 && char.IsDigit(b[^1]) ? '.' : ' ');
        }
        // « 3. » en fin de phrase n'est pas un nombre a virgule ; « 8h30 » se separe.
        var t = new StringBuilder(); string x = b.ToString();
        for (int i = 0; i < x.Length; i++) { char c = x[i]; if (c == '.' && (i + 1 >= x.Length || !char.IsDigit(x[i + 1]))) { t.Append(' '); continue; } if (i > 0 && char.IsLetter(c) && char.IsDigit(x[i - 1]) || i > 0 && char.IsDigit(c) && char.IsLetter(x[i - 1])) t.Append(' '); t.Append(c); }
        return string.Join(' ', t.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
    /// Nombres en lettres remplaces par des chiffres. « un » et « une » seuls restent des mots, sauf devant une duree.
    public static string Digits(string plain) {
        var w = plain.Split(' ', StringSplitOptions.RemoveEmptyEntries); var o = new List<string>();
        for (int i = 0; i < w.Length;) {
            if (!Small.ContainsKey(w[i]) && w[i] is not ("cent" or "cents" or "mille" or "hundred" or "thousand") || w[i] == "cent" && i > 0 && w[i - 1] is "pour" or "per") { o.Add(w[i++]); continue; }
            int from = i, total = 0, cur = 0; string first = w[i];
            for (; i < w.Length; i++) {
                if (Small.TryGetValue(w[i], out int v)) {
                    if (cur % 100 == 4 && v == 20) cur += 76; // quatre-vingts
                    else if (i > from && cur > 0 && !(cur % 100 >= 20 && cur % 10 == 0 && v < 20 && (v < 10 || cur % 100 is 60 or 80 || v is >= 10 and < 17 && cur % 100 is 60 or 80) || cur % 100 == 0 || cur % 100 == 10 && v is 7 or 8 or 9 || cur % 100 is 70 or 90 && v is 7 or 8 or 9)) break;
                    else cur += v;
                } else if (w[i] is "cent" or "cents" or "hundred" && !(i > 0 && w[i - 1] is "pour" or "per")) cur = Math.Max(1, cur) * 100;
                else if (w[i] is "mille" or "thousand") { total += Math.Max(1, cur) * 1000; cur = 0; }
                else if (w[i] == "et" && i + 1 < w.Length && w[i + 1] is "un" or "une" or "onze" && cur % 100 is 20 or 30 or 40 or 50 or 60) continue;
                else break;
            }
            if (i == from + 1 && first is "un" or "une" && i == from + 1 && !(i < w.Length && Unit(w[i]))) o.Add(first); else o.Add((total + cur).ToString(CultureInfo.InvariantCulture));
        }
        return string.Join(' ', o);
    }
    static bool Unit(string s) => s.StartsWith("seconde") || s.StartsWith("minute") || s.StartsWith("heure") || s is "jour" or "jours";
    public static string Clean(string s) => Digits(Plain(s));
    /// Ressemblance de deux mots ou phrases, de 0 a 1.
    public static float Like(string a, string b) {
        if (a == b) return 1; if (a.Length == 0 || b.Length == 0) return 0; var p = new int[b.Length + 1]; for (int j = 0; j <= b.Length; j++) p[j] = j;
        for (int i = 1; i <= a.Length; i++) { int diag = p[0]; p[0] = i; for (int j = 1; j <= b.Length; j++) { int up = p[j]; p[j] = Math.Min(Math.Min(p[j] + 1, p[j - 1] + 1), diag + (a[i - 1] == b[j - 1] ? 0 : 1)); diag = up; } }
        return 1 - p[b.Length] / (float)Math.Max(a.Length, b.Length);
    }
    /// Comme ca se prononce, a peu pres : « Jarvi », « Jarvis » et « Jarvice » deviennent proches.
    public static string Sound(string s) {
        s = Plain(s).Replace(" ", ""); foreach (var (x, y) in new[] { ("ph", "f"), ("qu", "k"), ("ge", "je"), ("gi", "ji"), ("ce", "se"), ("ci", "si"), ("c", "k"), ("y", "i"), ("eau", "o"), ("au", "o"), ("z", "s"), ("w", "v"), ("h", "") }) s = s.Replace(x, y);
        var b = new StringBuilder(); foreach (char c in s) if (b.Length == 0 || b[^1] != c) b.Append(c); while (b.Length > 3 && b[^1] is 's' or 'e' or 't' or 'x' or 'd') b.Length--; return b.ToString();
    }
    /// Nom le plus proche de ce qui a ete dit ; -1 si rien ne ressemble assez.
    public static int Best(string said, IReadOnlyList<string> names, float least = 0.72f) {
        string s = Plain(said), k = Sound(said); int best = -1; float score = least; if (s.Length == 0) return -1;
        for (int i = 0; i < names.Count; i++) {
            string n = Plain(names[i]); if (n.Length == 0) continue; float v = n == s ? 2 : MathF.Max(Like(s, n), 0.98f * Like(k, Sound(names[i])));
            var parts = n.Split(' '); if (v < 0.97f && parts.Length > 1 && s.Length > 2) { if ((" " + n + " ").Contains(" " + s + " ")) v = MathF.Max(v, 0.96f - 0.01f * parts.Length); else foreach (var q in parts) if (q.Length > 3) v = MathF.Max(v, 0.93f * Like(s, q)); }
            if (v > score) { score = v; best = i; }
        }
        return best;
    }
}
