using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LiquidWindows.Core;

/// Fichier `canal.json` livre avec l'appli : sa version, l'adresse des mises a jour et la cle publique qui les authentifie.
public sealed record Channel(string Version, string Manifest, string PublicKey) {
    public const string FileName = "canal.json";
    public static Channel? Load(string dir) {
        try { return JsonSerializer.Deserialize<Channel>(File.ReadAllText(Path.Combine(dir, FileName))); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }
    public void Save(string dir) => File.WriteAllText(Path.Combine(dir, FileName), JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
}
/// Annonce d'une version. Tout ce qu'elle contient est signe : un fichier modifie en route est refuse.
public sealed record Release(string Version, string Url, string Sha256, string Notes, string Signature = "") {
    byte[] Payload => Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new[] { "LiquidWindows", Version, Url, Sha256, Notes }));
    public Release Sign(ECDsa key) => this with { Signature = Convert.ToBase64String(key.SignData(Payload, HashAlgorithmName.SHA256)) };
    public bool IsAuthentic(string publicKey) {
        try { using var k = ECDsa.Create(); k.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKey), out _); return k.VerifyData(Payload, Convert.FromBase64String(Signature), HashAlgorithmName.SHA256); }
        catch (Exception e) when (e is FormatException or CryptographicException or ArgumentException) { return false; }
    }
    public bool IsNewerThan(string current) => System.Version.TryParse(Version, out var a) && System.Version.TryParse(current, out var b) && a > b;
    /// Https partout, sauf vers ce PC pour les essais.
    public static bool SafeUrl(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u) && (u.Scheme == "https" || u.Scheme == "http" && u.IsLoopback);
    public string ToJson() => JsonSerializer.Serialize(this);
    public static Release? Parse(string json) { try { return JsonSerializer.Deserialize<Release>(json) is { Version: not null, Url: not null, Sha256: not null, Notes: not null, Signature: not null } r ? r : null; } catch (JsonException) { return null; } }
}
/// Remplace les fichiers de l'appli ; au moindre echec, tout revient comme avant.
public static class FileSwap {
    public const string Old = ".ancienne", New = ".nouvelle";
    public static void Apply(string from, string to) {
        string old = Path.Combine(to, Old), fresh = Path.Combine(to, New); Clean(to);
        var files = Directory.GetFiles(from, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(from, f)).ToList();
        void Make(string f) => Directory.CreateDirectory(Path.GetDirectoryName(f)!);
        foreach (var f in files) { Make(Path.Combine(fresh, f)); Copy(Path.Combine(from, f), Path.Combine(fresh, f)); }
        var done = new List<(string File, bool Had)>();
        try {
            foreach (var f in files) {
                string live = Path.Combine(to, f), keep = Path.Combine(old, f); Make(live); Make(keep); bool had = File.Exists(live);
                if (had) File.Move(live, keep); done.Add((f, had)); File.Move(Path.Combine(fresh, f), live);
            }
        } catch {
            foreach (var (f, had) in Enumerable.Reverse(done)) { string live = Path.Combine(to, f); File.Delete(live); if (had) File.Move(Path.Combine(old, f), live); }
            Clean(to); throw;
        }
    }
    /// Attend que le fichier soit vraiment sur le disque : sans cela, un ecran bleu juste apres peut le laisser rempli de zeros.
    static void Copy(string a, string b) { File.Copy(a, b); File.SetAttributes(b, FileAttributes.Normal); using var s = new FileStream(b, FileMode.Open, FileAccess.Write); s.Flush(true); }
    public static void Clean(string dir) { foreach (var d in new[] { Old, New }) { var p = Path.Combine(dir, d); if (Directory.Exists(p)) Directory.Delete(p, true); } }
}
