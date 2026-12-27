using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using LiquidWindows.Core;

namespace LiquidWindows.Creator;

/// Cle secrete et reglages du createur, chiffres pour ce compte Windows.
sealed class Vault(string dir) {
    public string Dir => dir; string KeyFile => Path.Combine(dir, "cle"); string TokenFile => Path.Combine(dir, "jeton"); string RepoFile => Path.Combine(dir, "depot.txt");
    public bool HasKey => File.Exists(KeyFile);
    static byte[] Lock(byte[] b) => ProtectedData.Protect(b, null, DataProtectionScope.CurrentUser);
    static byte[] Unlock(byte[] b) => ProtectedData.Unprotect(b, null, DataProtectionScope.CurrentUser);
    public ECDsa Key() {
        var k = ECDsa.Create(ECCurve.NamedCurves.nistP256); Directory.CreateDirectory(dir);
        if (HasKey) k.ImportPkcs8PrivateKey(Unlock(File.ReadAllBytes(KeyFile)), out _); else File.WriteAllBytes(KeyFile, Lock(k.ExportPkcs8PrivateKey())); return k;
    }
    public void Export(string file, string password) { using var k = Key(); File.WriteAllText(file, k.ExportEncryptedPkcs8PrivateKeyPem(password, new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 600000))); }
    public void Import(string file, string password) { using var k = ECDsa.Create(); k.ImportFromEncryptedPem(File.ReadAllText(file), password); Directory.CreateDirectory(dir); File.WriteAllBytes(KeyFile, Lock(k.ExportPkcs8PrivateKey())); }
    public string Token { get { try { return File.Exists(TokenFile) ? System.Text.Encoding.UTF8.GetString(Unlock(File.ReadAllBytes(TokenFile))) : ""; } catch (CryptographicException) { return ""; } }
        set { Directory.CreateDirectory(dir); if (value.Length == 0) File.Delete(TokenFile); else File.WriteAllBytes(TokenFile, Lock(System.Text.Encoding.UTF8.GetBytes(value))); } }
    public string Repo { get => File.Exists(RepoFile) ? File.ReadAllText(RepoFile).Trim() : ""; set { Directory.CreateDirectory(dir); File.WriteAllText(RepoFile, value); } }
}
sealed record Package(Release Release, string Zip, Channel Channel);

static partial class Publisher {
    [GeneratedRegex(@"^\d{1,4}\.\d{1,4}\.\d{1,4}$")] private static partial Regex VersionRx();
    [GeneratedRegex(@"^[A-Za-z0-9-]{1,39}/[A-Za-z0-9._-]{1,100}$")] private static partial Regex RepoRx();
    public static bool ValidVersion(string v) => VersionRx().IsMatch(v); public static bool ValidRepo(string r) => RepoRx().IsMatch(r);
    public static string CleanRepo(string r) => Regex.Replace(r.Trim(), @"^https?://github\.com/|\.git$|/$", "", RegexOptions.IgnoreCase).TrimEnd('/');
    public static string Next(string v) => Version.TryParse(v, out var x) ? $"{x.Major}.{x.Minor}.{Math.Max(0, x.Build) + 1}" : "1.1.0";
    public static string DownloadPage(string repo) => $"https://github.com/{repo}/releases/latest";

    /// Fabrique le fichier a envoyer : l'appli, son canal de mise a jour et l'annonce signee. `site` : adresse de base, pour les essais.
    public static async Task<Package> Pack(string app, string repo, string version, string notes, ECDsa key, string output, Action<string> log, string? site = null) {
        if (!File.Exists(Path.Combine(app, "LiquidWindows.exe")) || !File.Exists(Path.Combine(app, "LiquidWindowsGuardian.exe"))) throw new InvalidOperationException("Ce dossier ne contient pas Liquid Windows.");
        string name = $"LiquidWindows-{version}.zip", zip = Path.Combine(output, name), root = $"https://github.com/{repo}/releases"; Directory.CreateDirectory(output); File.Delete(zip); log("Compression de l'appli…");
        var channel = new Channel(version, site is null ? $"{root}/latest/download/version.json" : site + "/version.json", Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()));
        await Task.Run(() => {
            using var z = ZipFile.Open(zip, ZipArchiveMode.Create);
            foreach (var f in Directory.GetFiles(app, "*", SearchOption.AllDirectories)) {
                string rel = Path.GetRelativePath(app, f).Replace('\\', '/'); if (rel == Channel.FileName || rel.StartsWith('.') || rel.EndsWith(".pdb")) continue;
                using var src = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); using var dst = z.CreateEntry(rel, CompressionLevel.Optimal).Open(); src.CopyTo(dst);
            }
            using var w = new StreamWriter(z.CreateEntry(Channel.FileName).Open()); w.Write(JsonSerializer.Serialize(channel));
        });
        string hash; await using (var s = File.OpenRead(zip)) hash = Convert.ToHexString(await SHA256.HashDataAsync(s));
        var r = new Release(version, site is null ? $"{root}/download/v{version}/{name}" : $"{site}/{name}", hash, notes).Sign(key);
        await File.WriteAllTextAsync(Path.Combine(output, "version.json"), r.ToJson()); log($"Fichier prêt : {new FileInfo(zip).Length / 1048576} Mo"); return new(r, zip, channel);
    }

    static HttpClient Client(string token) {
        var h = new HttpClient { Timeout = TimeSpan.FromMinutes(30) }; h.DefaultRequestHeaders.UserAgent.ParseAdd("LiquidWindows"); h.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        if (token.Length > 0) h.DefaultRequestHeaders.Authorization = new("Bearer", token); return h;
    }
    static StringContent Json(object o) => new(JsonSerializer.Serialize(o), System.Text.Encoding.UTF8, "application/json");
    static async Task<JsonElement> Read(HttpResponseMessage m, string what) {
        string t = await m.Content.ReadAsStringAsync(); if (m.IsSuccessStatusCode) return t.Length == 0 ? default : JsonDocument.Parse(t).RootElement;
        throw new InvalidOperationException(what + " : " + m.StatusCode switch { HttpStatusCode.Unauthorized => "GitHub refuse le jeton. Il est faux ou expiré.", HttpStatusCode.Forbidden => "ce jeton n'a pas le droit d'écrire. Il lui faut « Contents : Read and write » sur ce dépôt.",
            HttpStatusCode.NotFound => "dépôt introuvable, ou jeton sans accès à ce dépôt.", HttpStatusCode.UnprocessableEntity => "GitHub refuse la version. Le dépôt est vide (ajoute un README) ou la version existe déjà.", _ => $"erreur {(int)m.StatusCode} de GitHub." });
    }
    /// Derniere version en ligne, ou null s'il n'y en a pas.
    public static async Task<string?> Latest(string repo, string token, string api = "https://api.github.com") {
        using var h = Client(token); var info = await Read(await h.GetAsync($"{api}/repos/{repo}"), "Dépôt");
        if (info.GetProperty("private").GetBoolean()) throw new InvalidOperationException("Ce dépôt est privé : personne d'autre ne pourrait télécharger. Rends-le public sur GitHub.");
        using var m = await h.GetAsync($"{api}/repos/{repo}/releases/latest"); return m.StatusCode == HttpStatusCode.NotFound ? null : (await Read(m, "Version en ligne")).GetProperty("tag_name").GetString()!.TrimStart('v');
    }
    /// Tout est envoye dans un brouillon invisible, rendu public seulement a la fin.
    public static async Task Send(Package p, string repo, string token, Action<string> log, Action<int> progress, string api = "https://api.github.com", string upload = "https://uploads.github.com") {
        var v = p.Release.Version; if (await Latest(repo, token, api) is { } live && !p.Release.IsNewerThan(live)) throw new InvalidOperationException($"La version {live} est déjà en ligne : choisis un numéro plus grand.");
        using var h = Client(token); log("Création du brouillon…");
        var d = await Read(await h.PostAsync($"{api}/repos/{repo}/releases", Json(new { tag_name = "v" + v, name = "Liquid Windows " + v, body = p.Release.Notes, draft = true })), "Création"); long id = d.GetProperty("id").GetInt64();
        try {
            foreach (var f in new[] { p.Zip, Path.Combine(Path.GetDirectoryName(p.Zip)!, "version.json") }) {
                log($"Envoi de {Path.GetFileName(f)}…"); await using var s = File.OpenRead(f); using var c = new ProgressContent(s, n => { if (f == p.Zip) progress((int)(n * 100 / Math.Max(1, s.Length))); }); c.Headers.ContentType = new("application/octet-stream");
                await Read(await h.PostAsync($"{upload}/repos/{repo}/releases/{id}/assets?name={Uri.EscapeDataString(Path.GetFileName(f))}", c), "Envoi");
            }
            log("Mise en ligne…"); await Read(await h.PatchAsync($"{api}/repos/{repo}/releases/{id}", Json(new { draft = false, make_latest = "true" })), "Mise en ligne");
        } catch { try { await h.DeleteAsync($"{api}/repos/{repo}/releases/{id}"); } catch (HttpRequestException) { } throw; }
    }
    sealed class ProgressContent(Stream s, Action<long> tick) : HttpContent {
        protected override async Task SerializeToStreamAsync(Stream o, TransportContext? c) { var b = new byte[1 << 17]; long n = 0; for (int r; (r = await s.ReadAsync(b)) > 0;) { await o.WriteAsync(b.AsMemory(0, r)); tick(n += r); } }
        protected override bool TryComputeLength(out long l) { l = s.Length; return true; }
    }
}
