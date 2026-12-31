using System.Text.RegularExpressions;

namespace LiquidWindows.Core;

/// Texte ecrit rendu bon a dire a voix haute.
public static class Talk {
    /// Sans parentheses ni prononciations, coupe a une phrase entiere.
    public static string Short(string s, int max = 320) {
        for (int i = 0; i < 4; i++) s = Regex.Replace(s, @"\s*(?:\([^()]*\)|\[[^\[\]]*\])", ""); s = Regex.Replace(s, @"\s+", " ").Replace(" ,", ",").Replace(" .", ".").Trim(); if (s.Length <= max) return s;
        int cut = s.LastIndexOf(". ", max, StringComparison.Ordinal); return cut > 40 ? s[..(cut + 1)] : s[..max].TrimEnd() + "…";
    }
}
