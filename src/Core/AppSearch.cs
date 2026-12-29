using System.Globalization;
using System.Text;

namespace LiquidWindows.Core;

/// `Id` : identite de l'appli dans le menu Demarrer.
public sealed record FoundApp(string Name, string Id);

/// Recherche d'applis : sans accents ni majuscules, par debut de mot, initiales, ou avec une faute de frappe.
public static class AppSearch {
    public static string Plain(string s) {
        // Un emoji arrive en deux moities : la premiere, seule, ferait echouer Normalize.
        var clean = new StringBuilder(s.Length); foreach (var r in s.EnumerateRunes()) if (r != Rune.ReplacementChar) clean.Append(r.ToString()); string d; try { d = clean.ToString().Normalize(NormalizationForm.FormD); } catch (ArgumentException) { d = clean.ToString(); }
        var b = new StringBuilder(s.Length); foreach (char c in d) if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) b.Append(char.ToLowerInvariant(c)); return b.Replace("œ", "oe").Replace("æ", "ae").ToString().Trim();
    }
    static readonly string[] Files = [".url", ".txt", ".htm", ".html", ".chm", ".pdf", ".rtf"];
    /// Ni desinstalleurs, ni liens web, ni notices.
    public static bool Keep(string name, string id) { var n = Plain(name); return n.Length > 0 && id.Length > 0 && n != "uninstaller" && !Words(n).Any(w => w is "uninstall" or "desinstaller" or "desinstallation") && !id.StartsWith("http", StringComparison.OrdinalIgnoreCase) && !Files.Any(f => id.EndsWith(f, StringComparison.OrdinalIgnoreCase)); }
    static string[] Words(string plain) => plain.Split([' ', '-', '_', '.', ':', '(', ')', '\'', '’', '&', '+', '/', ',', '®', '™'], StringSplitOptions.RemoveEmptyEntries);
    /// 0 : le meilleur ; -1 : sans rapport.
    public static int Score(string name, string query) {
        string n = Plain(name), q = Plain(query); if (q.Length == 0) return -1; if (n == q) return 0; if (n.StartsWith(q, StringComparison.Ordinal)) return 1; var w = Words(n); if (w.Any(x => x.StartsWith(q, StringComparison.Ordinal))) return 2;
        string tight = q.Replace(" ", ""); if (tight.Length >= 2 && w.Length >= 2 && string.Concat(w.Select(x => x[0])).StartsWith(tight, StringComparison.Ordinal)) return 3;
        var parts = Words(q); if (parts.Length > 1 && parts.All(p => w.Any(x => x.StartsWith(p, StringComparison.Ordinal)))) return 4; if (tight.Length >= 2 && string.Concat(w).Contains(tight)) return 5;
        return tight.Length >= 4 && w.Append(string.Concat(w)).Any(x => Near(x, tight)) ? 6 : -1;
    }
    /// Une seule faute (lettre en trop, oubliee, changee ou deux inversees) par rapport au debut du mot.
    static bool Near(string word, string q) {
        if (word.Length == 0 || word[0] != q[0]) return false; // la premiere lettre est rarement fausse, et cela evite les surprises
        for (int len = q.Length - 1; len <= q.Length + 1; len++) if (len <= word.Length && One(word.AsSpan(0, len), q)) return true; return false;
    }
    static bool One(ReadOnlySpan<char> a, ReadOnlySpan<char> b) {
        int i = 0; while (i < a.Length && i < b.Length && a[i] == b[i]) i++; var x = a[i..]; var y = b[i..];
        if (x.Length == y.Length) return x.Length == 0 || x[1..].SequenceEqual(y[1..]) || x.Length > 1 && x[0] == y[1] && x[1] == y[0] && x[2..].SequenceEqual(y[2..]);
        return x.Length > y.Length ? x[1..].SequenceEqual(y) : y[1..].SequenceEqual(x);
    }
    /// `known` : applis deja dans la barre, placees devant a pertinence egale.
    public static List<FoundApp> Find(IEnumerable<FoundApp> all, string query, int max, Func<FoundApp, bool>? known = null) =>
        all.Select(a => (App: a, Score: Score(a.Name, query))).Where(x => x.Score >= 0).OrderBy(x => x.Score).ThenBy(x => known?.Invoke(x.App) == true ? 0 : 1).ThenBy(x => x.App.Name.Length).ThenBy(x => x.App.Name, StringComparer.CurrentCultureIgnoreCase).DistinctBy(x => Plain(x.App.Name)).Take(max).Select(x => x.App).ToList();
}
