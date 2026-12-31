using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using LiquidWindows.Glass;
using LiquidWindows.Voice;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Media.Core;
using Windows.Media.Editing;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;
using Windows.Storage.Streams;
using WinRT;

namespace LiquidWindows.Tools;

/// Garde en memoire les dernieres secondes de l'ecran et du son. Rien n'est ecrit sur le disque tant qu'un clip n'est pas demande.
sealed class Replay : IDisposable {
    const int Rate = 48000; readonly int fps, keep; readonly bool withMic; readonly Action<string> failed; volatile bool stop; readonly Thread pump; readonly object gate = new();
    readonly List<Piece> pieces = new(); Piece? now; ID3D11Device? dev; ID3D11DeviceContext? ctx; IDirect3DDevice? rt; readonly ConcurrentBag<byte[]> free = new(); int made, w, h, ow, oh; readonly Queue<float> pc = new(), voice = new(); public int Dropped;
    public bool Alive => !stop; public double Held { get { lock (gate) return pieces.Sum(p => p.Length) + (now?.Length ?? 0); } }
    public Replay(int seconds, int rate, bool mic, Action<string> onFail) { (keep, fps, withMic, failed) = (seconds, rate, mic, onFail); pump = new Thread(Run) { IsBackground = true, Name = "clips", Priority = ThreadPriority.AboveNormal }; pump.SetApartmentState(ApartmentState.MTA); pump.Start(); }

    /// File d'attente ou celui qui demande est servi des que quelque chose arrive : l'image et le son se demandent sur le meme fil, il ne faut jamais l'y faire attendre.
    sealed class Line<T>(int max) where T : struct {
        readonly Queue<T?> q = new(); Action<T?>? wants; bool over; public bool Add(T x) { Action<T?>? go; lock (q) { if (over || q.Count >= max) return false; go = wants; wants = null; if (go is null) q.Enqueue(x); } go?.Invoke(x); return true; }
        public void End() { Action<T?>? go; lock (q) { over = true; go = wants; wants = null; } go?.Invoke(null); }
        public void Ask(Action<T?> f) { T? x = null; lock (q) { if (q.Count > 0) x = q.Dequeue(); else if (!over) { wants = f; return; } } f(x); }
        public List<T> Rest() { lock (q) { var l = q.Where(x => x is not null).Select(x => x!.Value).ToList(); q.Clear(); return l; } }
    }
    /// Dix secondes d'image et de son, compressees par la carte graphique dans la memoire.
    sealed class Piece {
        public readonly InMemoryRandomAccessStream Out = new(); public readonly Line<(byte[] B, TimeSpan At)> Images = new(24); public readonly Line<(byte[] B, TimeSpan At)> Sounds = new(900); public Task Done = Task.CompletedTask; public double Length; public bool Failed; readonly Action<byte[]> back;
        public Piece(int ow, int oh, int fps, Action<byte[]> give) {
            back = give; var v = VideoEncodingProperties.CreateUncompressed(MediaEncodingSubtypes.Nv12, (uint)ow, (uint)oh); v.FrameRate.Numerator = (uint)fps; v.FrameRate.Denominator = 1; var vs = new VideoStreamDescriptor(v); var au = new AudioStreamDescriptor(AudioEncodingProperties.CreatePcm(Rate, 2, 16));
            var src = new MediaStreamSource(vs, au) { BufferTime = TimeSpan.Zero }; src.Starting += (_, a) => a.Request.SetActualStartPosition(TimeSpan.Zero);
            src.SampleRequested += (_, a) => {
                var q = a.Request; var d = q.GetDeferral();
                if (q.StreamDescriptor is VideoStreamDescriptor) Images.Ask(x => { try { if (x is { } f) { var m = MediaStreamSample.CreateFromBuffer(System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.AsBuffer(f.B), f.At); m.Duration = TimeSpan.FromSeconds(1.0 / fps); m.Processed += (_, _) => back(f.B); q.Sample = m; } } catch (Exception e) { Console.Error.WriteLine($"clip : {e.Message}"); } finally { d.Complete(); } });
                else Sounds.Ask(x => { try { if (x is { } b) { var m = MediaStreamSample.CreateFromBuffer(System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.AsBuffer(b.B), b.At); m.Duration = TimeSpan.FromSeconds(b.B.Length / 4.0 / Rate); q.Sample = m; } } catch (Exception e) { Console.Error.WriteLine($"clip : {e.Message}"); } finally { d.Complete(); } });
            };
            var to = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p); to.Video.Width = (uint)ow; to.Video.Height = (uint)oh; to.Video.FrameRate.Numerator = (uint)fps; to.Video.FrameRate.Denominator = 1; to.Video.Bitrate = (uint)(fps > 30 ? 14_000_000 : 9_000_000); to.Audio = AudioEncodingProperties.CreateAac(Rate, 2, 192000);
            Done = Task.Run(async () => { var p = await new MediaTranscoder { HardwareAccelerationEnabled = true, AlwaysReencode = true }.PrepareMediaStreamSourceTranscodeAsync(src, Out, to); if (!p.CanTranscode) throw new InvalidOperationException($"encodage impossible : {p.FailureReason}"); await p.TranscodeAsync(); });
            Done.ContinueWith(t => { Failed = true; Console.Error.WriteLine($"clip : {t.Exception?.InnerException?.Message}"); Drain(); }, TaskContinuationOptions.OnlyOnFaulted);
        }
        public void End() { Images.End(); Sounds.End(); }
        public void Drain() { foreach (var x in Images.Rest()) back(x.B); }
        public void Drop() => Done.ContinueWith(_ => { Drain(); Out.Dispose(); });
    }
    byte[] Block() { if (free.TryTake(out var b)) return b; made++; return new byte[ow * oh * 3 / 2]; }
    /// La carte graphique met l'image a la bonne taille et dans les couleurs de la video ; elle est relue un tour plus tard, pour ne pas l'attendre.
    sealed unsafe class Converter : IDisposable {
        readonly ID3D11DeviceContext ctx; readonly ID3D11VideoDevice vd; readonly ID3D11VideoContext vc; readonly ID3D11VideoProcessorEnumerator en; readonly ID3D11VideoProcessor vp; readonly ID3D11Texture2D to; readonly ID3D11Texture2D[] read; readonly ID3D11VideoProcessorOutputView ov; readonly ID3D11VideoProcessorInputView iv; readonly int w, h; int n;
        public Converter(ID3D11Device d, ID3D11DeviceContext c, ID3D11Texture2D from, int iw, int ih, int ow, int oh, int fps) {
            (ctx, w, h) = (c, ow, oh); vd = d.QueryInterface<ID3D11VideoDevice>(); vc = c.QueryInterface<ID3D11VideoContext>(); var r = new Rational((uint)fps, 1); en = vd.CreateVideoProcessorEnumerator(new VideoProcessorContentDescription { InputFrameFormat = VideoFrameFormat.Progressive, InputFrameRate = r, InputWidth = (uint)iw, InputHeight = (uint)ih, OutputFrameRate = r, OutputWidth = (uint)ow, OutputHeight = (uint)oh, Usage = VideoUsage.PlaybackNormal }); vp = vd.CreateVideoProcessor(en, 0);
            to = d.CreateTexture2D(new Texture2DDescription(Format.NV12, (uint)ow, (uint)oh, 1, 1, BindFlags.RenderTarget)); read = Enumerable.Range(0, 2).Select(_ => d.CreateTexture2D(new Texture2DDescription(Format.NV12, (uint)ow, (uint)oh, 1, 1, BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read))).ToArray();
            ov = vd.CreateVideoProcessorOutputView(to, en, new VideoProcessorOutputViewDescription { ViewDimension = VideoProcessorOutputViewDimension.Texture2D }); iv = vd.CreateVideoProcessorInputView(from, en, new VideoProcessorInputViewDescription { ViewDimension = VideoProcessorInputViewDimension.Texture2D });
            using var c1 = vc.QueryInterfaceOrNull<ID3D11VideoContext1>(); if (c1 is not null) { c1.VideoProcessorSetStreamColorSpace1(vp, 0, ColorSpaceType.RgbFullG22NoneP709); c1.VideoProcessorSetOutputColorSpace1(vp, ColorSpaceType.YcbcrStudioG22LeftP709); }
        }
        public bool Turn(bool fresh, byte[] b) {
            if (fresh || n < 2) { vc.VideoProcessorBlt(vp, ov, 0, 1, [new VideoProcessorStream { Enable = true, InputSurface = iv }]).CheckError(); } ctx.CopyResource(read[n % 2], to); ctx.Flush(); n++; if (n < 2) return false;
            var m = ctx.Map(read[n % 2], 0, MapMode.Read); try { fixed (byte* o = b) { byte* i = (byte*)m.DataPointer; for (int y = 0; y < h * 3 / 2; y++) System.Buffer.MemoryCopy(i + (long)y * m.RowPitch, o + (long)y * w, w, w); } } finally { ctx.Unmap(read[n % 2], 0); } return true;
        }
        public void Dispose() { iv.Dispose(); ov.Dispose(); foreach (var r in read) r.Dispose(); to.Dispose(); vp.Dispose(); en.Dispose(); vc.Dispose(); vd.Dispose(); }
    }
    void Run() {
        Direct3D11CaptureFramePool? pool = null; GraphicsCaptureSession? session = null; SoundTap? tap = null, mic = null; ID3D11Texture2D? last = null; Converter? turn = null;
        try {
            D3D11.D3D11CreateDevice(null, DriverType.Hardware, DeviceCreationFlags.BgraSupport | DeviceCreationFlags.VideoSupport, [], out dev, out ctx).CheckError(); using (var m = dev!.QueryInterface<ID3D11Multithread>()) m.SetMultithreadProtected(true); using (var x = dev.QueryInterface<IDXGIDevice>()) { Marshal.ThrowExceptionForHR(Native.CreateDirect3D11DeviceFromDXGIDevice(x.NativePointer, out var insp)); rt = MarshalInterface<IDirect3DDevice>.FromAbi(insp); Marshal.Release(insp); }
            var item = ScreenCapture.PrimaryMonitor(); bool closed = false; item.Closed += (_, _) => closed = true; (w, h) = (item.Size.Width & ~1, item.Size.Height & ~1); float k = MathF.Min(1, 1080f / h); (ow, oh) = ((int)(w * k) & ~1, (int)(h * k) & ~1);
            pool = Direct3D11CaptureFramePool.CreateFreeThreaded(rt, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, item.Size); session = pool.CreateCaptureSession(item); session.IsBorderRequired = false; session.IsCursorCaptureEnabled = true; try { session.MinUpdateInterval = TimeSpan.FromMilliseconds(1000.0 / fps - 2); } catch (Exception) { } session.StartCapture();
            tap = new(true, Rate, 2, x => { lock (pc) { foreach (float v in x) pc.Enqueue(v); while (pc.Count > Rate) pc.Dequeue(); } }); void Mic() { if (!withMic || Mute == mic is null) return; if (Mute) { mic!.Dispose(); mic = null; lock (voice) voice.Clear(); return; } mic = new(false, Rate, 2, x => { lock (voice) { foreach (float v in x) voice.Enqueue(v); while (voice.Count > Rate) voice.Dequeue(); } }); }
            var clock = Stopwatch.StartNew(); long n = 0; int per = Rate / fps, inPiece = 0; timeBeginPeriod(1); last = dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)w, (uint)h, 1, 1, BindFlags.ShaderResource | BindFlags.RenderTarget)); turn = new(dev, ctx!, last, w, h, ow, oh, fps); bool any = false;
            while (!stop && !closed) {
                double due = (double)n / fps, wait = due - clock.Elapsed.TotalSeconds; if (wait > 0.001) { Thread.Sleep((int)(wait * 1000)); continue; } if (wait < -1) { n = (long)(clock.Elapsed.TotalSeconds * fps); } n++;
                Mic(); Direct3D11CaptureFrame? f = null; while (pool.TryGetNextFrame() is { } g) { f?.Dispose(); f = g; }
                if (f is not null) using (f) { if (f.ContentSize.Width < w || f.ContentSize.Height < h || f.ContentSize.Width > w + 1 || f.ContentSize.Height > h + 1) throw new InvalidOperationException("l'ecran a change de taille"); var t = Marshalled(f.Surface); using (t) ctx!.CopySubresourceRegion(last, 0, 0, 0, 0, t, 0, new Vortice.Mathematics.Box(0, 0, 0, w, h, 1)); any = true; }
                if (!any) continue; // rien a montrer tant que la premiere image n'est pas la
                Piece? old = null; lock (gate) {
                    if (now is null || inPiece >= fps * 10 || cut || now.Failed) { cut = false; if (now is not null) { old = now; if (!now.Failed) pieces.Add(now); else if (pieces.Count > 0 && pieces[^1].Done.IsCompletedSuccessfully) fails = 1; else if (++fails > 2) throw new InvalidOperationException("la carte graphique ne compresse pas la video"); } now = new(ow, oh, fps, free.Add); inPiece = 0; double sum = pieces.Sum(p => p.Length); while (pieces.Count > 0 && sum - pieces[0].Length > keep) { sum -= pieces[0].Length; pieces[0].Drop(); pieces.RemoveAt(0); } }
                }
                if (old is not null) { old.End(); turned.Set(); }
                var at = TimeSpan.FromSeconds((double)inPiece / fps); if (made - free.Count < 40) { var b = Block(); if (!turn.Turn(f is not null, b) || !now.Images.Add((b, at))) { free.Add(b); Dropped++; } } else Dropped++;
                now.Sounds.Add((Mix(per), at)); inPiece++; now.Length = (double)inPiece / fps;
            }
            if (closed && !stop) throw new InvalidOperationException("l'ecran a ete debranche");
        } catch (Exception e) { Console.Error.WriteLine($"clips : {e.Message}"); if (!stop) { stop = true; failed(e.Message); } }
        finally { timeEndPeriod(1); tap?.Dispose(); mic?.Dispose(); session?.Dispose(); pool?.Dispose(); lock (gate) { now?.End(); now?.Drop(); foreach (var p in pieces) p.Drop(); pieces.Clear(); now = null; } turned.Set(); turn?.Dispose(); last?.Dispose(); ctx?.Dispose(); dev?.Dispose(); }
    }
    static ID3D11Texture2D Marshalled(IDirect3DSurface s) { var a = s.As<IAccess>(); var id = typeof(ID3D11Texture2D).GUID; return new ID3D11Texture2D(a.GetInterface(in id)); }
    [ComImport, Guid("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAccess { nint GetInterface(in Guid iid); }
    [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms); [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint ms);
    byte[] Mix(int frames) {
        var b = new byte[frames * 4]; var o = MemoryMarshal.Cast<byte, short>(b.AsSpan()); lock (pc) lock (voice) { while (pc.Count > Rate / 3) pc.Dequeue(); while (voice.Count > Rate / 3) voice.Dequeue(); if (pc.Count % 2 == 1) pc.Dequeue(); if (voice.Count % 2 == 1) voice.Dequeue(); for (int i = 0; i < o.Length; i++) { float v = (pc.TryDequeue(out var x) ? x : 0) + (voice.TryDequeue(out var y) ? y : 0); o[i] = (short)(Math.Clamp(v, -1, 1) * 32767); } } return b;
    }
    /// Micro coupe : la voix n'entre plus dans les clips.
    public volatile bool Mute;
    /// Morceaux d'un clip interrompu par un arret du PC : ils montrent l'ecran, on les efface au demarrage.
    public static void Sweep() { try { foreach (var d in Directory.GetDirectories(Path.GetTempPath(), "LiquidWindows-clip-*")) Directory.Delete(d, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    volatile bool cut; int fails; readonly AutoResetEvent turned = new(false); readonly SemaphoreSlim one = new(1);
    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Liquid Windows");
    /// Enregistre les dernieres secondes et rend le chemin de la video.
    public async Task<string> Save(double seconds, string? folder = null) {
        await one.WaitAsync(); string tmp = Path.Combine(Path.GetTempPath(), "LiquidWindows-clip-" + Guid.NewGuid().ToString("N"));
        try {
            turned.Reset(); lock (gate) { if (stop || now is null) throw new InvalidOperationException("rien n'est encore enregistre"); cut = true; } await Task.Run(() => turned.WaitOne(3000)); List<Piece> use; lock (gate) use = pieces.Where(p => p.Length > 0.1).ToList();
            var pick = new List<Piece>(); double sum = 0; for (int i = use.Count - 1; i >= 0 && sum < seconds; i--) { bool good; try { await use[i].Done.WaitAsync(TimeSpan.FromSeconds(15)); good = !use[i].Failed; } catch (Exception e) { Console.Error.WriteLine($"morceau de clip : {e.Message}"); good = false; } if (good) { pick.Insert(0, use[i]); sum += use[i].Length; } else if (pick.Count > 0) break; } if (pick.Count == 0) throw new InvalidOperationException("rien n'est encore enregistre");
            Directory.CreateDirectory(tmp); var c = new MediaComposition(); double skip = Math.Max(0, sum - seconds);
            for (int i = 0; i < pick.Count; i++) { var p = pick[i]; string f = Path.Combine(tmp, i + ".mp4"); using (var from = p.Out.CloneStream()) { from.Seek(0); using var s = from.AsStreamForRead(); using var o = File.Create(f); await s.CopyToAsync(o); } var clip = await MediaClip.CreateFromFileAsync(await StorageFile.GetFileFromPathAsync(f)); if (i == 0 && skip > 0.05 && skip < clip.OriginalDuration.TotalSeconds - 0.1) clip.TrimTimeFromStart = TimeSpan.FromSeconds(skip); c.Clips.Add(clip); }
            string dir = folder ?? Folder; Directory.CreateDirectory(dir); string name = $"Clip {DateTime.Now:yyyy-MM-dd HH-mm-ss}.mp4"; var made = await (await StorageFolder.GetFolderFromPathAsync(dir)).CreateFileAsync(name, CreationCollisionOption.GenerateUniqueName);
            var to = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p); to.Video.Width = (uint)ow; to.Video.Height = (uint)oh; to.Video.FrameRate.Numerator = (uint)fps; to.Video.FrameRate.Denominator = 1; to.Video.Bitrate = (uint)(fps > 30 ? 14_000_000 : 9_000_000); TranscodeFailureReason why; try { why = await c.RenderToFileAsync(made, MediaTrimmingPreference.Precise, to); } catch { try { await made.DeleteAsync(); } catch (Exception) { } throw; }
            if (why != TranscodeFailureReason.None) { await made.DeleteAsync(); throw new InvalidOperationException($"video refusee : {why}"); } return made.Path;
        } finally { one.Release(); try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    }
    public void Dispose() { stop = true; if (Thread.CurrentThread != pump) pump.Join(3000); if (one.Wait(6000)) one.Release(); }
}
