using System.Text.Json;

namespace LiquidWindows.Core;

/// Deux couleurs vives tirees d'une pochette, pour les contours.
public static class Palette {
    const int Bins = 12;
    static (float H, float S, float V) Hsv(Rgb c) {
        float hi = MathF.Max(c.R, MathF.Max(c.G, c.B)), lo = MathF.Min(c.R, MathF.Min(c.G, c.B)), d = hi - lo; if (d < 1e-4f) return (0, 0, hi);
        float h = hi == c.R ? (c.G - c.B) / d : hi == c.G ? 2 + (c.B - c.R) / d : 4 + (c.R - c.G) / d; return ((h / 6 + 1) % 1, d / hi, hi);
    }
    static Rgb From(float h, float s, float v) { float F(float n) { float k = (n + h * 6) % 6; return v - v * s * Math.Clamp(MathF.Min(k, 4 - k), 0, 1); } return new(F(5), F(3), F(1)); }
    /// Assez claire et coloree pour un trait lumineux ; un gris reste un gris clair.
    public static Rgb Vivid(Rgb c) { var (h, s, v) = Hsv(c); return s < 0.12f ? new(0.9f, 0.92f, 0.96f) : From(h, Math.Clamp(s * 1.25f, 0.45f, 0.9f), MathF.Max(v, 0.95f)); }
    /// `bgra` : pixels opaques.
    public static (Rgb A, Rgb B) Two(ReadOnlySpan<byte> bgra) {
        Span<double> w = stackalloc double[Bins]; w.Clear(); Span<double> r = stackalloc double[Bins], g = stackalloc double[Bins], b = stackalloc double[Bins]; r.Clear(); g.Clear(); b.Clear(); int n = 0;
        for (int i = 0; i + 3 < bgra.Length; i += 16) {
            var c = new Rgb(bgra[i + 2] / 255f, bgra[i + 1] / 255f, bgra[i] / 255f); var (h, s, v) = Hsv(c); n++; double k = s * s * v; if (s < 0.15f || v < 0.12f) continue;
            int q = Math.Min(Bins - 1, (int)(h * Bins)); w[q] += k; r[q] += k * c.R; g[q] += k * c.G; b[q] += k * c.B;
        }
        int one = 0; for (int i = 1; i < Bins; i++) if (w[i] > w[one]) one = i; if (n == 0 || w[one] < 0.004 * n) { var grey = new Rgb(0.9f, 0.92f, 0.96f); return (grey, new(0.55f, 0.62f, 0.75f)); }
        int two = -1; for (int i = 0; i < Bins; i++) { int d = Math.Abs(i - one); d = Math.Min(d, Bins - d); if (d >= 2 && w[i] > 0.08 * w[one] && (two < 0 || w[i] > w[two])) two = i; }
        Rgb At(double wi, double ri, double gi, double bi) => Vivid(new((float)(ri / wi), (float)(gi / wi), (float)(bi / wi)));
        var a = At(w[one], r[one], g[one], b[one]); if (two >= 0) return (a, At(w[two], r[two], g[two], b[two]));
        // Une seule couleur : la voisine sur le cercle, pour garder un degrade.
        var (ah, asat, av) = Hsv(a); return (a, From((ah + 0.09f) % 1, asat * 0.75f, av));
    }
    /// Pochette reduite a `n` x `n` couleurs moyennes, rendues lisibles : agrandies, elles donnent un fond tres flou.
    public static byte[] Blur(ReadOnlySpan<byte> bgra, int px, int n, bool darkText) {
        var o = new byte[n * n * 4];
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) {
            long r = 0, g = 0, b = 0, k = 0; for (int v = y * px / n; v < (y + 1) * px / n; v += 2) for (int u = x * px / n; u < (x + 1) * px / n; u += 2) { int i = (v * px + u) * 4; b += bgra[i]; g += bgra[i + 1]; r += bgra[i + 2]; k++; }
            var c = CoverTint.Tone(new(r / (255f * k), g / (255f * k), b / (255f * k)), darkText); int j = (y * n + x) * 4; o[j] = (byte)(c.B * 255); o[j + 1] = (byte)(c.G * 255); o[j + 2] = (byte)(c.R * 255); o[j + 3] = 255;
        }
        return o;
    }
}

/// Cinq bandes, du grave a l'aigu, de 0 a 1 quel que soit le volume.
public sealed class Equalizer {
    public const int Bands = 5; static readonly float[] Cuts = [130, 420, 1300, 4200]; readonly float[] low = new float[8], peak = new float[Bands]; readonly double[] sum = new double[Bands]; readonly float[] level = new float[Bands]; int count;
    public float this[int i] => Volatile.Read(ref level[i]);
    public void Quiet() { Array.Clear(level); Array.Clear(sum); count = 0; }
    public void Feed(ReadOnlySpan<float> samples, int channels, int rate) {
        if (channels < 1 || rate < 1000) return; Span<float> k = stackalloc float[4]; for (int i = 0; i < 4; i++) k[i] = 1 - MathF.Exp(-2 * MathF.PI * Cuts[i] / rate);
        for (int i = 0; i + channels <= samples.Length; i += channels) {
            float s = 0; for (int j = 0; j < channels; j++) s += samples[i + j]; s /= channels; if (!float.IsFinite(s)) s = 0; float before = 0;
            for (int b = 0; b < 4; b++) { low[b] += k[b] * (s - low[b]); low[b + 4] += k[b] * (low[b] - low[b + 4]); float v = low[b + 4] - before; before = low[b + 4]; sum[b] += v * v; } float top = s - before; sum[4] += top * top;
            if (++count >= rate / 50) Block();
        }
    }
    void Block() {
        for (int b = 0; b < Bands; b++) { float v = MathF.Sqrt((float)(sum[b] / count)); sum[b] = 0; peak[b] = MathF.Max(v, peak[b] * 0.997f); float to = peak[b] < 0.002f ? 0 : v / peak[b]; to *= to; level[b] = to > level[b] ? level[b] + (to - level[b]) * 0.7f : MathF.Max(to, level[b] - 0.09f); }
        count = 0;
    }
}

/// Paroles minutees au format LRC.
public sealed class LyricSheet(IReadOnlyList<(double At, string Text)> lines) {
    public int Count => lines.Count;
    public static LyricSheet? Parse(string? lrc) {
        if (string.IsNullOrWhiteSpace(lrc) || lrc.Length > 200000) return null; var all = new List<(double, string)>(); var times = new List<double>();
        foreach (var raw in lrc.Split('\n')) {
            var s = raw.Trim(); times.Clear();
            while (s.StartsWith('[') && s.IndexOf(']') is var e and > 0) { var t = s[1..e].Split(':'); if (t.Length != 2 || !int.TryParse(t[0], out int m) || m < 0 || !double.TryParse(t[1], System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out var sec)) break; times.Add(m * 60 + sec); s = s[(e + 1)..].TrimStart(); }
            foreach (var t in times) all.Add((t, s));
        }
        return all.Count == 0 ? null : new(all.OrderBy(x => x.Item1).ToList());
    }
    /// Phrase en cours ; vide avant la premiere et pendant les passages sans paroles.
    public string At(double t) { int lo = 0, hi = lines.Count; while (lo < hi) { int m = (lo + hi) / 2; if (lines[m].At <= t) lo = m + 1; else hi = m; } return lo == 0 || t - lines[lo - 1].At > 12 ? "" : lines[lo - 1].Text; }
}

public sealed record Song(string Title, string Artist, DateTime When);
/// Derniers morceaux, gardes dans un fichier du PC.
public sealed class SongLog(string path) {
    public const int Max = 40; readonly List<Song> all = Load(path); public IReadOnlyList<Song> Songs => all; public bool Dirty { get; private set; }
    static List<Song> Load(string path) { try { return File.Exists(path) ? (JsonSerializer.Deserialize<List<Song>>(File.ReadAllText(path)) ?? []).Where(s => s?.Title is not null && s.Artist is not null).Take(Max).ToList() : []; } catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { return []; } }
    /// Le plus recent devant ; un morceau deja la remonte au lieu d'apparaitre deux fois.
    public void Add(string title, string artist, DateTime when) { if (title.Length == 0) return; all.RemoveAll(s => s.Title == title && s.Artist == artist); all.Insert(0, new(title, artist, when)); if (all.Count > Max) all.RemoveRange(Max, all.Count - Max); Dirty = true; }
    public void Clear() { all.Clear(); Dirty = false; try { File.Delete(path); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Dirty = true; } }
    public void Save() { if (!Dirty) return; Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(all)); File.Move(path + ".tmp", path, true); Dirty = false; }
}

/// Applis qui jouent de la musique, designees par l'identifiant que Windows leur donne.
public static class Players {
    static readonly (string Has, string Exe, string Name, bool Web)[] Known = [("spotify", "spotify", "Spotify", false), ("chrome", "chrome", "Chrome", true), ("msedge", "msedge", "Edge", true), ("308046b0af4a39cb", "firefox", "Firefox", true), ("firefox", "firefox", "Firefox", true), ("opera", "opera", "Opera", true), ("brave", "brave", "Brave", true), ("deezer", "deezer", "Deezer", false), ("vlc", "vlc", "VLC", false), ("zunemusic", "zunemusic", "Lecteur multimédia", false), ("applemusic", "applemusic", "Apple Music", false), ("tidal", "tidal", "TIDAL", false)];
    static string Token(string id) { int bang = id.LastIndexOf('!'); var s = bang >= 0 ? id[(bang + 1)..] : id; if (bang >= 0 && s.Equals("app", StringComparison.OrdinalIgnoreCase)) s = id[..bang].Split('_')[0]; s = s[(s.LastIndexOf('\\') + 1)..]; return s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? s[..^4] : s; }
    static (string Exe, string Name, bool Web) Find(string id) { foreach (var k in Known) if (id.Contains(k.Has, StringComparison.OrdinalIgnoreCase)) return (k.Exe, k.Name, k.Web); var t = Token(id); return (t, t.Length == 0 ? "Lecteur" : t, false); }
    public static string Name(string id) => Find(id).Name;
    /// Navigateur : une video n'est pas forcement un morceau.
    public static bool IsWeb(string id) => Find(id).Web;
    /// Le programme `path` est-il ce lecteur ?
    public static bool Owns(string id, string path) { var e = Find(id).Exe; return e.Length > 0 && (Path.GetFileNameWithoutExtension(path).Equals(e, StringComparison.OrdinalIgnoreCase) || path.Contains($"\\{e}", StringComparison.OrdinalIgnoreCase)); }
    /// Celui que l'utilisateur a choisi, sinon le prefere s'il joue, sinon celui qui joue deja, sinon un autre qui joue, sinon le prefere.
    public static int Pick(IReadOnlyList<(string Id, bool Playing)> all, string favorite, string? chosen, string? current) {
        int F(Func<(string Id, bool Playing), bool> f) { for (int i = 0; i < all.Count; i++) if (f(all[i])) return i; return -1; } bool Fav((string Id, bool Playing) x) => x.Id.Contains(favorite, StringComparison.OrdinalIgnoreCase);
        foreach (var f in new Func<(string Id, bool Playing), bool>[] { x => x.Id == chosen, x => x.Playing && Fav(x), x => x.Playing && x.Id == current, x => x.Playing, Fav, x => x.Id == current, _ => true }) if (F(f) is var i and >= 0) return i; return -1;
    }
}

/// Arret programme : le son baisse, la musique se met en pause, puis le volume d'origine revient.
public sealed class SleepFade {
    public const double Fade = 20; DateTime? paused; float? was; public DateTime? End { get; private set; }
    public float? Start(DateTime end) { var v = Cancel(); End = end; return v; }
    /// Rend le volume a retablir s'il avait commence a baisser.
    public float? Cancel() { var v = was; End = paused = null; was = null; return v; }
    public bool Near(DateTime now) => End is { } e && (e - now).TotalSeconds < Fade + 5;
    public (float? Volume, bool Pause) Step(DateTime now, bool playing, float? volume) {
        if (End is not { } e) return default; if (paused is { } q) return (now - q).TotalSeconds < 1.5 ? default : (Cancel(), false);
        double left = (e - now).TotalSeconds; if (left > Fade) return default; was ??= volume; if (!playing || left <= 0) { paused = now; return (null, playing); }
        return (was * (float)(left / Fade), false);
    }
}
