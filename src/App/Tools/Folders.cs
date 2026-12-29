using System.Runtime.InteropServices;
using LiquidWindows.Core;

namespace LiquidWindows.Tools;

/// Dossiers Telechargements et Captures d'ecran. Seuls les noms, tailles et dates sont lus, hors du thread d'affichage.
sealed class Folders : IDisposable {
    [DllImport("shell32")] static extern int SHGetKnownFolderPath(in Guid id, uint f, nint token, out nint path);
    static string? Known(string id) { if (SHGetKnownFolderPath(new Guid(id), 0, 0, out var p) != 0) return null; try { return Marshal.PtrToStringUni(p); } finally { Marshal.FreeCoTaskMem(p); } }
    readonly string? down, shots; readonly Downloads downloads = new(); readonly System.Threading.Timer timer; int busy; volatile bool stop; double shotsAt = -99;
    /// `watch` : suivre les telechargements ; `captures` : lire les captures quand leur panneau est ouvert.
    public volatile bool Watch, Captures; public volatile IReadOnlyList<string> Shots = [];
    public sealed record State(int Active, string Name, long Bytes, int Finished, int Pending = 0); public volatile State Now = new(0, "", 0, 0); int finished;
    public Folders(string? downFolder = null, string? shotFolder = null) { down = downFolder ?? Known("374DE290-123F-4565-9164-39C4925E467B"); shots = shotFolder ?? Known("b7bede81-df94-4682-a7d8-57a52620b86f"); timer = new(_ => Tick(), null, 1500, 1500); }
    void Tick() {
        if (!Watch && Now.Active + Now.Pending > 0) Now = new(0, "", 0, finished); if (stop || !Watch && !Captures || Interlocked.Exchange(ref busy, 1) != 0) return;
        try {
            double now = Environment.TickCount64 / 1000.0;
            if (Watch && Directory.Exists(down)) { if (downloads.Step(new DirectoryInfo(down).EnumerateFiles().Where(f => Downloads.IsPartial(f.Name)).Select(f => (f.Name, Size(f), DateTime.UtcNow - f.LastWriteTimeUtc < TimeSpan.FromSeconds(20))), now)) finished++; Now = new(downloads.Active, downloads.Name, downloads.Bytes, finished, downloads.Pending); }
            if (Captures && now - shotsAt > 2 && Directory.Exists(shots)) { shotsAt = now; Shots = new DirectoryInfo(shots).EnumerateFiles().Where(f => f.Extension.ToLowerInvariant() is ".png" or ".jpg" or ".jpeg").OrderByDescending(f => f.LastWriteTimeUtc).Take(6).Select(f => f.FullName).ToList(); }
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        finally { busy = 0; }
    }
    /// Le dossier garde l'ancienne taille d'un fichier encore ouvert : on l'ouvre en partage pour lire la vraie.
    static long Size(FileInfo f) { try { using var s = new FileStream(f.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); return s.Length; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return f.Length; } }
    public void Dispose() { stop = true; timer.Dispose(); }
}
