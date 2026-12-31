using System.Diagnostics;
using System.Runtime.InteropServices;
using LiquidWindows.Glass;
using LiquidWindows.Voice;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.MediaFoundation;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using WinRT;

namespace LiquidWindows.Tools;

/// Garde en memoire les dernieres secondes de l'ecran et du son. Rien n'est ecrit sur le disque tant qu'un clip n'est pas demande.
sealed class Replay : IDisposable {
    const int Rate = 48000; readonly int fps, keep; readonly bool withMic; readonly Action<string> failed; volatile bool stop; readonly Thread pump; readonly object gate = new();
    readonly Queue<Shot> shots = new(); readonly Queue<(byte[] Data, long At)> sounds = new(); VideoEncoder? enc; ID3D11Device? dev; ID3D11DeviceContext? ctx; IDirect3DDevice? rt; int w, h, ow, oh; long newest; readonly Queue<float> pc = new(), voice = new(); public int Dropped;
    public bool Alive => !stop; public double Held { get { lock (gate) return shots.Count > 0 ? (newest - shots.Peek().At) / 1e7 : 0; } }
    public Replay(int seconds, int rate, bool mic, Action<string> onFail) { (keep, fps, withMic, failed) = (seconds, rate, mic, onFail); pump = new Thread(Run) { IsBackground = true, Name = "clips", Priority = ThreadPriority.AboveNormal }; pump.SetApartmentState(ApartmentState.MTA); pump.Start(); }

    /// La carte graphique met l'image a la bonne taille et dans les couleurs de la video ; elle est relue un tour plus tard, pour ne pas l'attendre.
    sealed unsafe class Converter : IDisposable {
        readonly ID3D11DeviceContext ctx; readonly ID3D11VideoDevice vd; readonly ID3D11VideoContext vc; readonly ID3D11VideoProcessorEnumerator en; readonly ID3D11VideoProcessor vp; readonly ID3D11Texture2D to; readonly ID3D11Texture2D[] read; readonly ID3D11VideoProcessorOutputView ov; readonly ID3D11VideoProcessorInputView iv; readonly int w, h; int n;
        public Converter(ID3D11Device d, ID3D11DeviceContext c, ID3D11Texture2D from, int iw, int ih, int ow, int oh, int fps) {
            (ctx, w, h) = (c, ow, oh); vd = d.QueryInterface<ID3D11VideoDevice>(); vc = c.QueryInterface<ID3D11VideoContext>(); var r = new Rational((uint)fps, 1); en = vd.CreateVideoProcessorEnumerator(new VideoProcessorContentDescription { InputFrameFormat = VideoFrameFormat.Progressive, InputFrameRate = r, InputWidth = (uint)iw, InputHeight = (uint)ih, OutputFrameRate = r, OutputWidth = (uint)ow, OutputHeight = (uint)oh, Usage = VideoUsage.PlaybackNormal }); vp = vd.CreateVideoProcessor(en, 0);
            to = d.CreateTexture2D(new Texture2DDescription(Format.NV12, (uint)ow, (uint)oh, 1, 1, BindFlags.RenderTarget)); read = Enumerable.Range(0, 2).Select(_ => d.CreateTexture2D(new Texture2DDescription(Format.NV12, (uint)ow, (uint)oh, 1, 1, BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read))).ToArray();
            ov = vd.CreateVideoProcessorOutputView(to, en, new VideoProcessorOutputViewDescription { ViewDimension = VideoProcessorOutputViewDimension.Texture2D }); iv = vd.CreateVideoProcessorInputView(from, en, new VideoProcessorInputViewDescription { ViewDimension = VideoProcessorInputViewDimension.Texture2D });
            using var c1 = vc.QueryInterfaceOrNull<ID3D11VideoContext1>(); if (c1 is not null) { c1.VideoProcessorSetStreamColorSpace1(vp, 0, ColorSpaceType.RgbFullG22NoneP709); c1.VideoProcessorSetOutputColorSpace1(vp, ColorSpaceType.YcbcrStudioG22LeftP709); }
        }
        public bool Turn(bool fresh, nint b) {
            if (fresh || n < 2) { vc.VideoProcessorBlt(vp, ov, 0, 1, [new VideoProcessorStream { Enable = true, InputSurface = iv }]).CheckError(); } ctx.CopyResource(read[n % 2], to); ctx.Flush(); n++; if (n < 2) return false;
            var m = ctx.Map(read[n % 2], 0, MapMode.Read); try { { byte* o = (byte*)b, i = (byte*)m.DataPointer; for (int y = 0; y < h * 3 / 2; y++) System.Buffer.MemoryCopy(i + (long)y * m.RowPitch, o + (long)y * w, w, w); } } finally { ctx.Unmap(read[n % 2], 0); } return true;
        }
        public void Dispose() { iv.Dispose(); ov.Dispose(); foreach (var r in read) r.Dispose(); to.Dispose(); vp.Dispose(); en.Dispose(); vc.Dispose(); vd.Dispose(); }
    }
    void Run() {
        Direct3D11CaptureFramePool? pool = null; GraphicsCaptureSession? session = null; SoundTap? tap = null, mic = null; ID3D11Texture2D? last = null; Converter? turn = null;
        bool started = false; try {
            MediaFactory.MFStartup(false).CheckError(); started = true; D3D11.D3D11CreateDevice(null, DriverType.Hardware, DeviceCreationFlags.BgraSupport | DeviceCreationFlags.VideoSupport, [], out dev, out ctx).CheckError(); using (var m = dev!.QueryInterface<ID3D11Multithread>()) m.SetMultithreadProtected(true); using (var x = dev.QueryInterface<IDXGIDevice>()) { Marshal.ThrowExceptionForHR(Native.CreateDirect3D11DeviceFromDXGIDevice(x.NativePointer, out var insp)); rt = MarshalInterface<IDirect3DDevice>.FromAbi(insp); Marshal.Release(insp); }
            var item = ScreenCapture.PrimaryMonitor(); bool closed = false; item.Closed += (_, _) => closed = true; (w, h) = (item.Size.Width & ~1, item.Size.Height & ~1); float k = MathF.Min(1, 1080f / h); (ow, oh) = ((int)(w * k) & ~1, (int)(h * k) & ~1);
            pool = Direct3D11CaptureFramePool.CreateFreeThreaded(rt, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, item.Size); session = pool.CreateCaptureSession(item); session.IsBorderRequired = false; session.IsCursorCaptureEnabled = true; try { session.MinUpdateInterval = TimeSpan.FromMilliseconds(1000.0 / fps - 2); } catch (Exception) { } session.StartCapture();
            tap = new(true, Rate, 2, x => { lock (pc) { foreach (float v in x) pc.Enqueue(v); while (pc.Count > Rate) pc.Dequeue(); } }); void Mic() { if (!withMic || Mute == mic is null) return; if (Mute) { mic!.Dispose(); mic = null; lock (voice) voice.Clear(); return; } mic = new(false, Rate, 2, x => { lock (voice) { foreach (float v in x) voice.Enqueue(v); while (voice.Count > Rate) voice.Dequeue(); } }); }
            var clock = Stopwatch.StartNew(); long n = 0; int per = Rate / fps; timeBeginPeriod(1); last = dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)w, (uint)h, 1, 1, BindFlags.ShaderResource | BindFlags.RenderTarget)); turn = new(dev, ctx!, last, w, h, ow, oh, fps); bool any = false;
            while (!stop && !closed) {
                double due = (double)n / fps, wait = due - clock.Elapsed.TotalSeconds; if (wait > 0.001) { Thread.Sleep((int)(wait * 1000)); continue; } if (wait < -1) { n = (long)(clock.Elapsed.TotalSeconds * fps); } n++;
                Mic(); Direct3D11CaptureFrame? f = null; while (pool.TryGetNextFrame() is { } g) { f?.Dispose(); f = g; }
                if (f is not null) using (f) { if (f.ContentSize.Width < w || f.ContentSize.Height < h || f.ContentSize.Width > w + 1 || f.ContentSize.Height > h + 1) throw new InvalidOperationException("l'ecran a change de taille"); var t = Marshalled(f.Surface); using (t) ctx!.CopySubresourceRegion(last, 0, 0, 0, 0, t, 0, new Vortice.Mathematics.Box(0, 0, 0, w, h, 1)); any = true; }
                if (!any) continue; // rien a montrer tant que la premiere image n'est pas la
                if (enc is { Trouble.Length: > 0 } || refused > fps * 4 || endless) { refused = 0; endless = false; if (enc is null) continue; bool hard = enc.Hard; enc.Dispose(); enc = null; lock (gate) { shots.Clear(); sounds.Clear(); } if (!hard) throw new InvalidOperationException("la video ne se compresse pas"); soft = true; }
                enc ??= Encoder(); long at = (n - 1) * 10_000_000L / fps; if (!enc.Add(at, 10_000_000L / fps, b => turn.Turn(f is not null, b))) { Dropped++; refused++; } else refused = 0;
                lock (gate) { sounds.Enqueue((Mix(per), at)); while (sounds.Count > 0 && (shots.Count > 0 ? sounds.Peek().At < shots.Peek().At : sounds.Count > fps * 4)) sounds.Dequeue(); while (sounds.Count > (keep + 14) * fps) sounds.Dequeue(); }
            }
            if (closed && !stop) throw new InvalidOperationException("l'ecran a ete debranche");
        } catch (Exception e) { Console.Error.WriteLine($"clips : {e.Message}"); if (!stop) { stop = true; failed(e.Message); } }
        finally { timeEndPeriod(1); tap?.Dispose(); mic?.Dispose(); session?.Dispose(); pool?.Dispose(); one.Wait(); try { enc?.Dispose(); lock (gate) { shots.Clear(); sounds.Clear(); enc = null; } } finally { one.Release(); } if (started) MediaFactory.MFShutdown(); turn?.Dispose(); last?.Dispose(); ctx?.Dispose(); dev?.Dispose(); }
    }
    static ID3D11Texture2D Marshalled(IDirect3DSurface s) { var a = s.As<IAccess>(); var id = typeof(ID3D11Texture2D).GUID; return new ID3D11Texture2D(a.GetInterface(in id)); }
    [ComImport, Guid("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAccess { nint GetInterface(in Guid iid); }
    [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms); [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint ms);
    byte[] Mix(int frames) {
        var b = new byte[frames * 4]; var o = MemoryMarshal.Cast<byte, short>(b.AsSpan()); lock (pc) lock (voice) { while (pc.Count > Rate / 3) pc.Dequeue(); while (voice.Count > Rate / 3) voice.Dequeue(); if (pc.Count % 2 == 1) pc.Dequeue(); if (voice.Count % 2 == 1) voice.Dequeue(); for (int i = 0; i < o.Length; i++) { float v = (pc.TryDequeue(out var x) ? x : 0) + (voice.TryDequeue(out var y) ? y : 0); o[i] = (short)(Math.Clamp(v, -1, 1) * 32767); } } return b;
    }
    /// Micro coupe : la voix n'entre plus dans les clips.
    public volatile bool Mute;
    /// Pour les essais : sans la carte graphique.
    public static bool TestSoft; volatile bool soft = TestSoft;
    /// Le compresseur ne repond plus, ou ne donne jamais d'image complete : on en change plutot que de grossir sans fin.
    int refused; volatile bool endless; readonly SemaphoreSlim one = new(1);
    VideoEncoder Encoder() { if (!soft) try { return new(ow, oh, fps, true, Keep); } catch (Exception e) { Console.Error.WriteLine($"compresseur de la carte graphique : {e.Message}"); soft = true; } return new(ow, oh, fps, false, Keep); }
    /// Ne garde que ce qu'il faut, en commencant toujours par une image complete.
    void Keep(Shot s) { lock (gate) { if (shots.Count == 0 && !s.Key) return; shots.Enqueue(s); newest = s.At + s.Long; long old = newest - (keep + 1) * 10_000_000L; if (shots.Peek().At < old && shots.Skip(1).FirstOrDefault(x => x.Key) is { Key: true } next && next.At <= old + 10_000_000L) while (shots.Peek().At < next.At) shots.Dequeue(); else if (shots.Peek().At < old - 100_000_000L) endless = true; } }
    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Liquid Windows");
    /// Enregistre les dernieres secondes et rend le chemin de la video.
    public async Task<string> Save(double seconds, string? folder = null) {
        await one.WaitAsync(); string? path = null;
        try {
            List<Shot> v; List<(byte[], long)> a; VideoEncoder e; lock (gate) { if (stop || enc is null || shots.Count < 2) throw new InvalidOperationException("rien n'est encore enregistre"); e = enc; v = shots.ToList(); long want = newest - (long)(seconds * 1e7); int k = Math.Max(0, v.FindLastIndex(x => x.Key && x.At <= want)); v.RemoveRange(0, k); long t0 = v[0].At, end = v[^1].At; a = sounds.Where(x => x.At >= t0 && x.At <= end).ToList(); }
            string dir = folder ?? Folder; Directory.CreateDirectory(dir); string name = $"Clip {DateTime.Now:yyyy-MM-dd HH-mm-ss}"; path = Path.Combine(dir, name + ".mp4"); for (int i = 2; File.Exists(path); i++) path = Path.Combine(dir, $"{name} ({i}).mp4"); string file = path; await Task.Run(() => VideoEncoder.Write(file, e.Type(), v, a)); return file;
        } catch { try { if (path is not null) File.Delete(path); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } throw; }
        finally { one.Release(); }
    }
    public void Dispose() { stop = true; if (Thread.CurrentThread != pump) pump.Join(8000); }
}
