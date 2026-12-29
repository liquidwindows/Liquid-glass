using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace LiquidWindows.Tools;

/// Prete les fichiers choisis a un telephone du meme Wi-Fi, pendant dix minutes. L'adresse contient un jeton au hasard ; tout le reste est refuse.
sealed class PhoneShare : IDisposable {
    public const int Minutes = 10; readonly TcpListener server; readonly string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(12)).ToLowerInvariant(); readonly CancellationTokenSource stop = new(), accept = new(); int running; readonly SemaphoreSlim room = new(6);
    readonly IReadOnlyList<string> files; readonly bool english; public string Url { get; } public DateTime End { get; } = DateTime.UtcNow.AddMinutes(Minutes); public volatile int Sent; public bool Over => stop.IsCancellationRequested || DateTime.UtcNow >= End && Volatile.Read(ref running) == 0;
    PhoneShare(IPAddress at, IReadOnlyList<string> f, bool en) { files = f; english = en; server = new(at, 0); server.Start(8); Url = $"http://{at}:{((IPEndPoint)server.LocalEndpoint).Port}/{token}"; accept.CancelAfter(TimeSpan.FromMinutes(Minutes)); _ = Loop(); }
    /// Adresse du PC sur le reseau local : une carte branchee qui a une passerelle, et une adresse privee.
    public static IPAddress? Address() => NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType is NetworkInterfaceType.Wireless80211 or NetworkInterfaceType.Ethernet).Select(n => n.GetIPProperties()).Where(p => p.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)))
        .SelectMany(p => p.UnicastAddresses).Select(a => a.Address).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && Private(a));
    static bool Private(IPAddress a) { var b = a.GetAddressBytes(); return b[0] == 10 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] is >= 16 and < 32; }
    /// A lancer hors du thread d'affichage : un dossier reseau absent peut faire attendre.
    public static PhoneShare? Start(IEnumerable<string> f, bool english, IPAddress? at = null) { try { var list = f.Where(File.Exists).ToList(); return list.Count == 0 || (at ??= Address()) is null ? null : new(at, list, english); } catch (Exception e) when (e is SocketException or NetworkInformationException) { return null; } }
    async Task Loop() { try { while (true) { var c = await server.AcceptTcpClientAsync(accept.Token).ConfigureAwait(false); if (!room.Wait(0)) { c.Dispose(); continue; } _ = Task.Run(async () => { try { using (c) await Serve(c).ConfigureAwait(false); } catch (Exception e) when (e is IOException or SocketException or OperationCanceledException or UnauthorizedAccessException or ObjectDisposedException) { } finally { room.Release(); } }); } } catch (Exception e) when (e is OperationCanceledException or SocketException or ObjectDisposedException) { } finally { server.Stop(); } }
    async Task Serve(TcpClient c) {
        var s = c.GetStream(); using var slow = CancellationTokenSource.CreateLinkedTokenSource(stop.Token); slow.CancelAfter(10000); var b = new byte[8192]; int n = 0;
        while (n < b.Length) { int k = await s.ReadAsync(b.AsMemory(n), slow.Token).ConfigureAwait(false); if (k == 0) return; n += k; if (b.AsSpan(0, n).IndexOf("\r\n\r\n"u8) >= 0) break; }
        var first = Encoding.ASCII.GetString(b, 0, n).Split("\r\n")[0].Split(' '); if (first.Length < 2 || first[0] is not ("GET" or "HEAD")) { await Head(s, "405 Method Not Allowed", "text/plain", 0).ConfigureAwait(false); return; } bool body = first[0] == "GET"; var part = first[1].Split('?')[0].Trim('/').Split('/');
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(part[0]), Encoding.ASCII.GetBytes(token)) || part.Length > 2) { await Head(s, "404 Not Found", "text/plain", 0).ConfigureAwait(false); return; }
        if (part.Length == 1) { var page = Encoding.UTF8.GetBytes(Page()); await Head(s, "200 OK", "text/html; charset=utf-8", page.Length).ConfigureAwait(false); if (body) await s.WriteAsync(page, stop.Token).ConfigureAwait(false); return; }
        if (!int.TryParse(part[1], out int i) || i < 0 || i >= files.Count) { await Head(s, "404 Not Found", "text/plain", 0).ConfigureAwait(false); return; }
        FileStream f; try { f = new(files[i], FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 81920, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { await Head(s, "404 Not Found", "text/plain", 0).ConfigureAwait(false); return; }
        await using var _ = f; await Head(s, "200 OK", "application/octet-stream", f.Length, $"Content-Disposition: attachment; filename*=UTF-8''{Uri.EscapeDataString(Path.GetFileName(files[i]))}\r\n").ConfigureAwait(false);
        if (!body) return; Interlocked.Increment(ref running);
        // Un envoi commence va au bout, meme apres les dix minutes ; un telephone parti est lache au bout de 30 s.
        try { var copy = new byte[81920]; using var stuck = CancellationTokenSource.CreateLinkedTokenSource(stop.Token); int k; while ((k = await f.ReadAsync(copy, stop.Token).ConfigureAwait(false)) > 0) { stuck.CancelAfter(30000); await s.WriteAsync(copy.AsMemory(0, k), stuck.Token).ConfigureAwait(false); } Interlocked.Increment(ref Sent); } finally { Interlocked.Decrement(ref running); }
    }
    Task Head(NetworkStream s, string status, string type, long length, string more = "") => s.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nContent-Type: {type}\r\nContent-Length: {length}\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\nConnection: close\r\n{more}\r\n"), stop.Token).AsTask();
    static long? Size(string f) { try { return new FileInfo(f).Length; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; } }
    string Page() {
        var rows = string.Concat(files.Select((f, i) => Size(f) is not { } z ? "" : $"<li><a href=\"/{token}/{i}\">{WebUtility.HtmlEncode(Path.GetFileName(f))}</a><span>{Core.Downloads.Weight(z, english)}</span></li>")); var (t, p) = english ? ("Files from your PC", "Tap a file to save it. This link stops working after ten minutes.") : ("Fichiers de ton PC", "Touche un fichier pour l'enregistrer. Ce lien s'arrête au bout de dix minutes.");
        return $"<!DOCTYPE html><html lang=\"{(english ? "en" : "fr")}\"><meta charset=utf-8><meta name=viewport content=\"width=device-width\"><title>{t}</title><style>body{{font:17px/1.5 system-ui;margin:0;padding:28px 20px;background:#101216;color:#fff}}h1{{font-size:24px;margin:0 0 6px}}p{{margin:0 0 22px;color:#b9bec8}}ul{{list-style:none;margin:0;padding:0}}li{{display:flex;gap:16px;border-top:1px solid #2b2f38}}a{{flex:1;padding:16px 0;color:#fff;overflow-wrap:anywhere}}span{{padding:16px 0;color:#b9bec8;white-space:nowrap}}</style><h1>{t}</h1><p>{p}</p><ul>{rows}</ul></html>";
    }
    public void Dispose() { try { accept.Cancel(); stop.Cancel(); } catch (ObjectDisposedException) { } }
}
