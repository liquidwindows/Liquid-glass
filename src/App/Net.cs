using System.Net;
using System.Net.Sockets;

namespace LiquidWindows;

/// Connexions a Internet. Certaines box annoncent l'IPv6 sans qu'il marche : l'IPv4 passe d'abord, et chaque adresse n'a que quelques secondes.
static class Net {
    public static SocketsHttpHandler Handler() => new() { PooledConnectionLifetime = TimeSpan.FromMinutes(10), ConnectCallback = async (c, stop) => {
        var all = await Dns.GetHostAddressesAsync(c.DnsEndPoint.Host, stop).ConfigureAwait(false); Exception? last = null;
        foreach (var a in all.OrderBy(a => a.AddressFamily == AddressFamily.InterNetwork ? 0 : 1).Take(6)) {
            var s = new Socket(a.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true }; using var patience = CancellationTokenSource.CreateLinkedTokenSource(stop); patience.CancelAfter(3000);
            try { await s.ConnectAsync(new IPEndPoint(a, c.DnsEndPoint.Port), patience.Token).ConfigureAwait(false); return new NetworkStream(s, true); }
            catch (Exception e) when (e is SocketException or OperationCanceledException) { s.Dispose(); last = e; stop.ThrowIfCancellationRequested(); }
        }
        throw new HttpRequestException($"{c.DnsEndPoint.Host} ne repond pas", last);
    } };
}
