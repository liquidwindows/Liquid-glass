using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using LiquidWindows.Core;

namespace LiquidWindows;

/// Cherche les nouvelles versions, les telecharge, verifie leur signature et les essaie avant de les proposer.
sealed class Updater : IDisposable {
    static readonly TimeSpan Every = TimeSpan.FromHours(6);
    static string Root => Environment.GetEnvironmentVariable("LIQUID_UPDATES") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiquidWindows", "maj");
    static string Here => AppContext.BaseDirectory.TrimEnd('\\');
    readonly CancellationTokenSource stop = new(); readonly Channel? channel = Channel.Load(Here); readonly Func<bool> enabled;
    /// Version prete a etre installee.
    public volatile Release? Ready; volatile string state = "", part = ""; public string Status => L.T(state, part);
    public string Version => channel?.Version ?? "1.1.0"; public bool Configured => channel is { Manifest.Length: > 0, PublicKey.Length: > 0 } c && Release.SafeUrl(c.Manifest);
    public Updater(Func<bool> on) { enabled = on; state = Configured ? "" : "Pas encore reliées"; if (Configured) _ = Loop(); }
    async Task Loop() {
        try {
            await Task.Delay(TimeSpan.FromSeconds(Environment.GetEnvironmentVariable("LIQUID_UPDATES") is null ? 30 : 1), stop.Token);
            while (true) { if (enabled()) await Check(); await Task.Delay(Every, stop.Token); }
        } catch (OperationCanceledException) { }
    }
    int busy;
    public async Task Check() {
        if (!Configured || Ready is not null || Interlocked.Exchange(ref busy, 1) == 1) return;
        try {
            state = "Recherche…"; using var slow = CancellationTokenSource.CreateLinkedTokenSource(stop.Token); slow.CancelAfter(TimeSpan.FromMinutes(30)); using var http = new HttpClient(Net.Handler()) { Timeout = TimeSpan.FromMinutes(20) }; http.DefaultRequestHeaders.UserAgent.ParseAdd("LiquidWindows");
            var r = Release.Parse(await http.GetStringAsync(channel!.Manifest, stop.Token));
            if (r is null || !r.IsAuthentic(channel.PublicKey) || !Release.SafeUrl(r.Url)) throw new InvalidDataException("annonce refusee : signature incorrecte");
            if (!r.IsNewerThan(Version)) { state = "À jour"; return; }
            part = r.Version; state = "Téléchargement de la {0}…"; string dir = Path.Combine(Root, r.Version), zip = dir + ".zip";
            if (Directory.Exists(Root)) Directory.Delete(Root, true); Directory.CreateDirectory(Root);
            await using (var from = await http.GetStreamAsync(r.Url, slow.Token)) await using (var to = File.Create(zip)) await from.CopyToAsync(to, slow.Token);
            string hash; await using (var f = File.OpenRead(zip)) hash = Convert.ToHexString(await SHA256.HashDataAsync(f, stop.Token));
            if (!hash.Equals(r.Sha256, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("fichier telecharge incorrect");
            ZipFile.ExtractToDirectory(zip, dir); File.Delete(zip);
            if (Channel.Load(dir)?.Version != r.Version) throw new InvalidDataException("numero de version incoherent");
            // La nouvelle version doit savoir dessiner le verre sur ce PC avant de remplacer l'actuelle.
            using var p = Process.Start(new ProcessStartInfo(Path.Combine(dir, "LiquidWindows.exe"), "--self-test") { UseShellExecute = false, CreateNoWindow = true })!;
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop.Token); limit.CancelAfter(TimeSpan.FromSeconds(60));
            try { await p.WaitForExitAsync(limit.Token); } catch (OperationCanceledException) { p.Kill(); throw new InvalidDataException("la nouvelle version ne repond pas"); }
            if (p.ExitCode != 0) throw new InvalidDataException("la nouvelle version ne marche pas sur ce PC");
            Ready = r; part = r.Version; state = "Version {0} prête";
        } catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        catch (Exception e) { Console.Error.WriteLine($"mise a jour : {e.Message}"); state = "Échec, nouvel essai plus tard"; }
        finally { busy = 0; }
    }
    /// Lance l'installation ; l'appli doit ensuite se fermer.
    public bool Install() {
        if (Ready is not { } r) return false;
        try {
            var i = new ProcessStartInfo(Path.Combine(Root, r.Version, "LiquidWindows.exe")) { UseShellExecute = false }; foreach (var a in new[] { "--install", Environment.ProcessId.ToString(), Here }.Concat(Environment.GetCommandLineArgs().Skip(1).Where(a => a == "--keep-taskbar"))) i.ArgumentList.Add(a);
            Process.Start(i)!.Dispose(); return true;
        } catch (Exception e) { Console.Error.WriteLine($"installation : {e.Message}"); Ready = null; state = "Installation impossible"; return false; }
    }
    /// Execute par la nouvelle version, depuis son dossier provisoire.
    public static int RunInstall(string[] a) {
        string to = a[2]; int code = 0; try { using var app = Process.GetProcessById(int.Parse(a[1])); app.WaitForExit(15000); } catch (ArgumentException) { }
        for (int n = 0; ; n++) {
            // Le gardien garde ses fichiers ouverts un court instant apres la fermeture.
            try { FileSwap.Apply(Here, to); break; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { if (n >= 20) { Console.Error.WriteLine(e.Message); code = 1; break; } Thread.Sleep(500); }
        }
        Process.Start(new ProcessStartInfo(Path.Combine(to, "LiquidWindows.exe"), string.Join(' ', a.Skip(3))) { UseShellExecute = false, WorkingDirectory = to })!.Dispose(); return code;
    }
    /// Efface les restes de la mise a jour precedente.
    public static void CleanUp() => Task.Run(() => { for (int n = 0; n < 10; n++) try { FileSwap.Clean(Here); return; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Thread.Sleep(1000); } });
    public void Dispose() => stop.Cancel();
}
