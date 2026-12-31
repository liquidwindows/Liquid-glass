using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Vortice.MediaFoundation;

namespace LiquidWindows.Tools;

/// Une image compressee. `Key` : une video peut commencer ici.
readonly record struct Shot(byte[] Data, long At, long Long, bool Key);

/// Compresse en H.264, sur la carte graphique si possible. Un seul compresseur reste ouvert tout du long : en rouvrir un toutes les dix secondes laissait 80 Mo a chaque fois.
sealed unsafe class VideoEncoder : IDisposable {
    readonly BlockingCollection<IMFSample> todo = new(12); readonly IMFTransform mft; readonly IMFActivate from; readonly Thread thread; readonly Action<Shot> give; readonly bool async; readonly int size; volatile bool stop; public readonly bool Hard; public volatile string Trouble = ""; IMFMediaType? type;
    public VideoEncoder(int w, int h, int fps, bool hard, Action<Shot> onShot) {
        (Hard, give, size) = (hard, onShot, w * h * 3 / 2); RegisterTypeInfo i = new() { GuidMajorType = MediaTypeGuids.Video, GuidSubtype = VideoFormatGuids.NV12 }, o = new() { GuidMajorType = MediaTypeGuids.Video, GuidSubtype = VideoFormatGuids.H264 };
        using (var all = MediaFactory.MFTEnumEx(TransformCategoryGuids.VideoEncoder, (uint)((hard ? EnumFlag.EnumFlagHardware : EnumFlag.EnumFlagSyncmft) | EnumFlag.EnumFlagSortandfilter), i, o)) { var first = all.FirstOrDefault() ?? throw new InvalidOperationException("aucun compresseur video"); Marshal.AddRef(first.NativePointer); from = new(first.NativePointer); }
        mft = from.ActivateObject<IMFTransform>(); try {
            using (var a = mft.Attributes) { async = a.GetUInt32(TransformAttributeKeys.TransformAsync, out uint on).Success && on != 0; if (async) a.Set(TransformAttributeKeys.TransformAsyncUnlock, 1u).CheckError(); a.Set(LowLatency, 1u); }
            Gop((uint)fps);
            using var t = Video(w, h, fps); t.Set(MediaTypeAttributeKeys.Subtype, VideoFormatGuids.H264); t.Set(MediaTypeAttributeKeys.AvgBitrate, (uint)(fps > 30 ? 14_000_000 : 9_000_000)); t.Set(MediaTypeAttributeKeys.Mpeg2Profile, 100u); t.Set(MediaTypeAttributeKeys.MaxKeyframeSpacing, (uint)fps); mft.SetOutputType(0, t, 0);
            using var n = Video(w, h, fps); n.Set(MediaTypeAttributeKeys.Subtype, VideoFormatGuids.NV12); mft.SetInputType(0, n, 0); mft.ProcessMessage(TMessageType.MessageNotifyBeginStreaming, 0); mft.ProcessMessage(TMessageType.MessageNotifyStartOfStream, 0);
        } catch { mft.Dispose(); from.Dispose(); throw; }
        thread = new Thread(Run) { IsBackground = true, Name = "video", Priority = ThreadPriority.AboveNormal }; thread.SetApartmentState(ApartmentState.MTA); thread.Start();
    }
    /// Une image complete par seconde : un clip peut alors commencer presque n'importe ou. Certains pilotes n'ecoutent que cette demande-ci.
    void Gop(uint n) {
        Guid api = new("901db4c7-31ce-41a2-85dc-8fa0bf41b8da"), size = new("95f31b26-95a4-41aa-9303-246a7fc6eef1"); if (Marshal.QueryInterface(mft.NativePointer, in api, out nint p) < 0) return; byte* v = stackalloc byte[24]; new Span<byte>(v, 24).Clear(); *(ushort*)v = 19; *(uint*)(v + 8) = n;
        try { int r = ((delegate* unmanaged[Stdcall]<nint, Guid*, byte*, int>)(*(nint**)p)[9])(p, &size, v); if (r < 0) Console.Error.WriteLine($"images completes : {r:X}"); } finally { Marshal.Release(p); }
    }
    static readonly Guid LowLatency = new("9c27891a-ed7a-40e1-88e8-b22727a024ee");
    static IMFMediaType Video(int w, int h, int fps) { var t = MediaFactory.MFCreateMediaType(); t.Set(MediaTypeAttributeKeys.MajorType, MediaTypeGuids.Video); MediaFactory.MFSetAttributeSize(t, MediaTypeAttributeKeys.FrameSize, (uint)w, (uint)h).CheckError(); MediaFactory.MFSetAttributeRatio(t, MediaTypeAttributeKeys.FrameRate, (uint)fps, 1).CheckError(); MediaFactory.MFSetAttributeRatio(t, MediaTypeAttributeKeys.PixelAspectRatio, 1, 1).CheckError(); t.Set(MediaTypeAttributeKeys.InterlaceMode, 2u); t.Set(MediaTypeAttributeKeys.VideoNominalRange, 2u); t.Set(MediaTypeAttributeKeys.YuvMatrix, 1u); t.Set(MediaTypeAttributeKeys.VideoPrimaries, 2u); t.Set(MediaTypeAttributeKeys.TransferFunction, 5u); return t; }
    /// `fill` ecrit l'image a l'adresse donnee. Faux si le compresseur est en retard : l'image est sautee.
    public bool Add(long at, long length, Func<nint, bool> fill) {
        if (stop || Trouble.Length > 0 || todo.Count >= 10) return false; using var b = MediaFactory.MFCreateMemoryBuffer(size); b.Lock(out nint p, out _, out _); bool ok; try { ok = fill(p); } finally { b.Unlock(); } if (!ok) return false; b.CurrentLength = size;
        var s = MediaFactory.MFCreateSample(); s.AddBuffer(b); s.SampleTime = at; s.SampleDuration = length; if (todo.TryAdd(s)) return true; s.Dispose(); return false;
    }
    /// Description de la video, pour l'ecrire telle quelle dans un fichier.
    public IMFMediaType Type() => type ?? throw new InvalidOperationException("rien n'est encore enregistre");
    void Run() {
        try {
            if (async) { using var g = mft.QueryInterface<IMFMediaEventGenerator>(); while (!stop) { using var e = g.GetEvent(0); switch (e.EventType) { case MediaEventTypes.TransformNeedInput: { IMFSample? s = null; while (!stop && !todo.TryTake(out s, 100)) { } if (s is null) return; using (s) mft.ProcessInput(0, s, 0); break; } case MediaEventTypes.TransformHaveOutput: Take(); break; case MediaEventTypes.Error: throw new InvalidOperationException("le compresseur s'est arrete"); } } }
            else while (!stop) { if (!todo.TryTake(out var s, 100)) continue; using (s) mft.ProcessInput(0, s, 0); while (Take()) { } }
        } catch (Exception e) { if (!stop) { Console.Error.WriteLine($"compresseur video : {e.Message}"); Trouble = e.Message; } }
    }
    bool Take() {
        var info = mft.GetOutputStreamInfo(0); bool own = (info.Flags & 0x300) == 0; IMFSample? mine = null; if (own) { mine = MediaFactory.MFCreateSample(); using var b = MediaFactory.MFCreateMemoryBuffer(Math.Max(info.Size, 1 << 20)); mine.AddBuffer(b); }
        var o = new OutputDataBuffer { StreamID = 0, Sample = mine }; var r = mft.ProcessOutput(ProcessOutputFlags.None, 1, ref o, out _); o.Events?.Dispose(); if (r == ResultCode.TransformNeedMoreInput) { mine?.Dispose(); return false; }
        if (r == ResultCode.TransformStreamChange) { mine?.Dispose(); using var t = mft.GetOutputAvailableType(0, 0); mft.SetOutputType(0, t, 0); return true; } r.CheckError(); if (o.Sample is not { } s) return false;
        using (s) { type ??= mft.GetOutputCurrentType(0); using var b = s.ConvertToContiguousBuffer(); b.Lock(out nint p, out _, out int n); byte[] d; try { d = new ReadOnlySpan<byte>((void*)p, n).ToArray(); } finally { b.Unlock(); } give(new(d, s.SampleTime, s.SampleDuration, s.GetUInt32(SampleAttributeKeys.CleanPoint, out uint k).Success && k != 0)); } return true;
    }
    public void Dispose() {
        stop = true; try { mft.ProcessMessage(TMessageType.MessageCommandFlush, 0); mft.ProcessMessage(TMessageType.MessageNotifyEndStreaming, 0); } catch (Exception e) { Console.Error.WriteLine($"compresseur video : {e.Message}"); }
        // Un compresseur asynchrone attend un evenement : l'arreter le reveille.
        if (async) try { from.ShutdownObject(); } catch (Exception) { } if (!thread.Join(2000)) return; while (todo.TryTake(out var s)) s.Dispose(); type?.Dispose(); mft.Dispose(); from.Dispose();
    }

    /// Ecrit un MP4 : les images telles quelles, le son en AAC. `sound` : 48 kHz, deux voies, 16 bits.
    public static void Write(string path, IMFMediaType video, IReadOnlyList<Shot> shots, IReadOnlyList<(byte[] Data, long At)> sound) {
        const int Rate = 48000; using var w = MediaFactory.MFCreateSinkWriterFromURL(path, null, null); long t0 = shots[0].At; int v = w.AddStream(video); w.SetInputMediaType(v, video, null); int a = -1;
        if (sound.Count > 0) { IMFMediaType Audio(Guid sub, uint bytes) { var t = MediaFactory.MFCreateMediaType(); t.Set(MediaTypeAttributeKeys.MajorType, MediaTypeGuids.Audio); t.Set(MediaTypeAttributeKeys.Subtype, sub); t.Set(MediaTypeAttributeKeys.AudioSamplesPerSecond, (uint)Rate); t.Set(MediaTypeAttributeKeys.AudioNumChannels, 2u); t.Set(MediaTypeAttributeKeys.AudioBitsPerSample, 16u); t.Set(MediaTypeAttributeKeys.AudioAvgBytesPerSecond, bytes); return t; } using var aac = Audio(AudioFormatGuids.Aac, 24000); a = w.AddStream(aac); using var pcm = Audio(AudioFormatGuids.Pcm, Rate * 4); pcm.Set(MediaTypeAttributeKeys.AudioBlockAlignment, 4u); w.SetInputMediaType(a, pcm, null); }
        w.BeginWriting(); void Put(int stream, byte[] d, long at, long length, bool key) { using var b = MediaFactory.MFCreateMemoryBuffer(d.Length); b.Lock(out nint p, out _, out _); Marshal.Copy(d, 0, p, d.Length); b.Unlock(); b.CurrentLength = d.Length; using var s = MediaFactory.MFCreateSample(); s.AddBuffer(b); s.SampleTime = at; s.SampleDuration = length; if (key) s.Set(SampleAttributeKeys.CleanPoint, 1u); w.WriteSample(stream, s); }
        int j = 0; for (int i = 0; i < shots.Count; i++) { var s = shots[i]; Put(v, s.Data, s.At - t0, i + 1 < shots.Count ? shots[i + 1].At - s.At : s.Long, s.Key); for (; j < sound.Count && sound[j].At <= s.At; j++) Put(a, sound[j].Data, sound[j].At - t0, sound[j].Data.Length / 4 * 10_000_000L / Rate, false); } w.Finalize();
    }
}
