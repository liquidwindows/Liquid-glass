using System.Diagnostics;
using System.Security.Cryptography;
using LiquidWindows.Core;

namespace LiquidWindows.Voice;

/// Pack vocal : telecharge une seule fois, a la demande, depuis le depot officiel de sherpa-onnx. Chaque fichier doit avoir l'empreinte prevue.
sealed class VoicePack {
    sealed record Part(string Url, long Size, string Hash, string Keep, bool Archive);
    const string From = "https://github.com/k2-fsa/sherpa-onnx/releases/download/", Ear = "sherpa-onnx-nemo-parakeet-tdt-0.6b-v3-int8", Mouth = "sherpa-onnx-supertonic-3-tts-int8-2026-05-11";
    static readonly Part[] Parts = [
        new("asr-models/silero_vad.onnx", 643854, "9e2449e1087496d8d4caba907f23e0bd3f78d91fa552479bb9c23ac09cbb1fd6", "silero_vad.onnx", false),
        new("speaker-recongition-models/wespeaker_en_voxceleb_CAM%2B%2B.onnx", 29281675, "00eddc01af58afef93d870df1138e41711619b4b7c1c505b48106ee003daa833", "voix.onnx", false),
        new($"tts-models/{Mouth}.tar.bz2", 128774318, "82fa96f91c4ef8abaae3a14a3f4153facf88bed821d1f7331cec2700f432c427", Mouth, true),
        new($"asr-models/{Ear}.tar.bz2", 488140948, "45894326b0394a80b928be7f80dad937e94275acd0ebbd8de356c95f4d539f9d", Ear, true)];
    public static readonly int Megabytes = (int)(Parts.Sum(p => p.Size) / 1000000);
    public readonly string Folder; CancellationTokenSource? stop; volatile string state = ""; volatile float part;
    public VoicePack(string folder) => Folder = folder;
    public string Vad => Path.Combine(Folder, "silero_vad.onnx"); public string Print => Path.Combine(Folder, "voix.onnx"); public string Asr(string f) => Path.Combine(Folder, Ear, f); public string Tts(string f) => Path.Combine(Folder, Mouth, f);
    static readonly string[] Ears = ["encoder.int8.onnx", "encoder.int8.weights", "decoder.int8.onnx", "joiner.int8.onnx", "tokens.txt"], Mouths = ["duration_predictor.int8.onnx", "text_encoder.int8.onnx", "vector_estimator.int8.onnx", "vocoder.int8.onnx", "tts.json", "unicode_indexer.bin", "voice.bin"];
    public bool Ready => File.Exists(Path.Combine(Folder, "pret")) && File.Exists(Vad) && File.Exists(Print) && Ears.All(f => File.Exists(Asr(f))) && Mouths.All(f => File.Exists(Tts(f)));
    public bool Busy => stop is not null; public float Progress => part; public string State => state;
    public void Cancel() => stop?.Cancel();
    public void Remove() { if (Busy) return; try { if (Directory.Exists(Folder)) Directory.Delete(Folder, true); state = ""; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { state = "Le pack est encore utilisé"; } }
    /// `done` : vrai si tout est pret.
    public async Task Install(Action<bool> done) {
        if (Busy) return; var cts = stop = new(); bool ok = false; part = 0; state = "Téléchargement du pack vocal…"; string tmp = Path.Combine(Folder, "tmp");
        try {
            await Task.Run(async () => {
                Directory.CreateDirectory(tmp); if (new DriveInfo(Path.GetPathRoot(Path.GetFullPath(Folder))!).AvailableFreeSpace < 2_500_000_000) throw new InvalidDataException("Il faut 2,5 Go libres");
                using var http = new HttpClient(Net.Handler()) { Timeout = Timeout.InfiniteTimeSpan }; http.DefaultRequestHeaders.UserAgent.ParseAdd("LiquidWindows"); long all = Parts.Sum(p => p.Size), had = 0;
                foreach (var p in Parts) {
                    string file = Path.Combine(tmp, p.Hash); if (!File.Exists(file) || new FileInfo(file).Length != p.Size) await Fetch(http, p, file, had, all, cts.Token);
                    string hash; await using (var f = File.OpenRead(file)) hash = Convert.ToHexString(await SHA256.HashDataAsync(f, cts.Token)); if (!hash.Equals(p.Hash, StringComparison.OrdinalIgnoreCase)) { File.Delete(file); throw new InvalidDataException("Un fichier reçu n'est pas le bon : rien n'a été installé"); } had += p.Size;
                }
                state = "Installation…"; part = 1;
                foreach (var p in Parts) { string file = Path.Combine(tmp, p.Hash); if (!p.Archive) { File.Copy(file, Path.Combine(Folder, p.Keep), true); continue; }
                    using var tar = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "tar.exe"), ["-xjf", file, "-C", Folder]) { CreateNoWindow = true, UseShellExecute = false }) ?? throw new InvalidDataException("tar"); try { await tar.WaitForExitAsync(cts.Token); } catch (OperationCanceledException) { tar.Kill(); throw; } if (tar.ExitCode != 0) throw new InvalidDataException("Le pack ne s'ouvre pas"); }
                File.WriteAllText(Path.Combine(Folder, "pret"), "1"); Directory.Delete(tmp, true);
            }); ok = Ready; state = ok ? "" : "Le pack est incomplet";
        } catch (OperationCanceledException) { state = cts.IsCancellationRequested ? "Annulé" : "Pas de connexion"; }
        catch (InvalidDataException e) { state = e.Message; }
        catch (Exception e) { Console.Error.WriteLine($"pack vocal : {e.Message}"); state = "Pas de connexion"; }
        finally { stop = null; cts.Dispose(); done(ok); }
    }
    /// Reprend la ou le telechargement s'etait arrete.
    async Task Fetch(HttpClient http, Part p, string file, long had, long all, CancellationToken end) {
        long at = File.Exists(file) && new FileInfo(file).Length < p.Size ? new FileInfo(file).Length : 0; using var ask = new HttpRequestMessage(HttpMethod.Get, From + p.Url); if (at > 0) ask.Headers.Range = new(at, null);
        using var r = await http.SendAsync(ask, HttpCompletionOption.ResponseHeadersRead, end); r.EnsureSuccessStatusCode(); if (r.StatusCode != System.Net.HttpStatusCode.PartialContent) at = 0;
        await using var from = await r.Content.ReadAsStreamAsync(end); await using var to = new FileStream(file, at > 0 ? FileMode.Append : FileMode.Create); var b = new byte[1 << 17];
        while (true) { using var patience = CancellationTokenSource.CreateLinkedTokenSource(end); patience.CancelAfter(30000); int n; try { n = await from.ReadAsync(b, patience.Token); } catch (OperationCanceledException) when (!end.IsCancellationRequested) { throw new IOException("connexion interrompue"); } if (n == 0) break; at += n; if (at > p.Size) throw new InvalidDataException("Un fichier reçu n'est pas le bon : rien n'a été installé"); await to.WriteAsync(b.AsMemory(0, n), end); part = (float)(had + at) / all; }
        if (at != p.Size) throw new IOException("fichier incomplet");
    }
}
