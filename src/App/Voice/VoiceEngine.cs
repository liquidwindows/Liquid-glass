using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics;
using LiquidWindows.Core;
using SherpaOnnx;

namespace LiquidWindows.Voice;

enum VoiceState { Off, Loading, Waiting, Listening, Thinking, Speaking, Broken }
/// Ce qui a ete entendu ; `Called` : son nom a ete dit ; sinon, il attendait la suite. `Mine` : ressemblance avec la voix apprise, -1 si aucune.
sealed record Heard(string Text, string Rest, bool Called, float Mine, bool Partial = false);

/// Ecoute, comprend et parle, sur son propre fil. Rien ne sort du PC, et le son du micro n'est jamais garde.
sealed class VoiceEngine : IDisposable {
    const int Rate = 16000, Step = 512; readonly VoicePack pack; readonly Action<Heard> heard; readonly Action changed; readonly BlockingCollection<object> work = new(); readonly Thread thread; SoundTap? mic; volatile bool stop;
    volatile VoiceState state = VoiceState.Off; public VoiceState State => state; public string Trouble { get; private set; } = ""; public string MicTrouble => mic?.Trouble ?? ""; public bool MicDenied => mic?.Denied ?? false;
    /// Force du micro et de sa voix, de 0 a 1, pour l'animation.
    public volatile float MicLevel; public volatile bool Speaking; volatile float[] envelope = []; long spokeAt;
    public float VoiceLevel { get { var e = envelope; int i = (int)((Environment.TickCount64 - Interlocked.Read(ref spokeAt)) / 20); return Speaking && i >= 0 && i < e.Length ? e[i] : 0; } }
    public volatile WakeWord Wake = new("Jarvis"); public volatile int Voice = 9; public volatile float Pace = 1.08f, Loud = 0.9f; public volatile float[]? Print; public volatile bool Training, OnlyMine;
    volatile bool asleep; long openUntil; /// Il attend la suite sans qu'on redise son nom.
    public void Expect(double seconds) => Interlocked.Exchange(ref openUntil, Environment.TickCount64 + (long)(seconds * 1000)); public bool Open => Environment.TickCount64 < Interlocked.Read(ref openUntil);
    public void Close() => Interlocked.Exchange(ref openUntil, 0);
    sealed record Speech(string Text, string Lang, int Turn); sealed record Sound(float[] X); int turn;
    public VoiceEngine(VoicePack p, Action<Heard> onHeard, Action onChanged, bool withoutMic = false) { (pack, heard, changed, noMic) = (p, onHeard, onChanged, withoutMic); thread = new Thread(Loop) { IsBackground = true, Name = "assistant", Priority = ThreadPriority.BelowNormal }; thread.Start(); }
    void Go(VoiceState s) { if (state == s) return; state = s; changed(); }
    /// Micro coupe : il peut encore parler, plus ecouter.
    public bool Deaf { get => asleep; set { lock (micGate) { if (asleep == value) return; asleep = value; if (value) { mic?.Dispose(); mic = null; MicLevel = 0; if (!work.IsAddingCompleted) work.Add(new Forget()); } else OpenMic(); } changed(); } }
    readonly object micGate = new(); sealed record Forget; void OpenMic() { lock (micGate) OpenMicNow(); } void OpenMicNow() { if (noMic || asleep || mic is not null || stop) return; mic = new(false, Rate, 1, x => { if (work.Count < 600) work.Add(new Sound(x)); }); }
    readonly bool noMic; /// Pour les essais : du son donne a la main, sans micro.
    public void Feed(float[] x) => work.Add(new Sound(x)); public int Late => work.Count; public Action<float[], int>? TestPlay;
    public void Say(string text, string lang) { if (text.Length > 0) work.Add(new Speech(text, lang, turn)); }
    public void Hush() { Interlocked.Increment(ref turn); player?.Stop(); Speaking = false; }

    OfflineRecognizer? ear; VoiceActivityDetector? vad; OfflineTts? mouth; SpeakerEmbeddingExtractor? prints; System.Media.SoundPlayer? player; double mouthAt; readonly Dictionary<string, float[]> said = new(); long deafUntil;
    readonly float[] ring = new float[Rate * 14]; long total; readonly List<float> rest = new(); double triedAt; bool caught; long startedAt = -1;
    void Load() {
        Go(VoiceState.Loading); var c = new OfflineRecognizerConfig(); c.ModelConfig.Transducer.Encoder = pack.Asr("encoder.int8.onnx"); c.ModelConfig.Transducer.Decoder = pack.Asr("decoder.int8.onnx"); c.ModelConfig.Transducer.Joiner = pack.Asr("joiner.int8.onnx"); c.ModelConfig.Tokens = pack.Asr("tokens.txt"); c.ModelConfig.ModelType = "nemo_transducer"; c.ModelConfig.NumThreads = Math.Clamp(Environment.ProcessorCount / 3, 1, 4); ear = Real(new OfflineRecognizer(c));
        var v = new VadModelConfig(); v.SileroVad.Model = pack.Vad; v.SileroVad.Threshold = 0.45f; v.SileroVad.MinSilenceDuration = 0.5f; v.SileroVad.MinSpeechDuration = 0.2f; v.SileroVad.MaxSpeechDuration = 10; v.SileroVad.WindowSize = Step; v.SampleRate = Rate; vad = Real(new VoiceActivityDetector(v, 20));
        prints = Real(new SpeakerEmbeddingExtractor(new SpeakerEmbeddingExtractorConfig { Model = pack.Print, NumThreads = 1, Provider = "cpu" }));
    }
    void Loop() {
        try { Load(); OpenMic(); } catch (Exception e) { ear?.Dispose(); vad?.Dispose(); prints?.Dispose(); Trouble = e.Message; Console.Error.WriteLine($"assistant : {e.Message}"); Go(VoiceState.Broken); return; }
        Go(VoiceState.Waiting);
        while (!stop) {
            if (!work.TryTake(out var o, 500)) { Idle(); continue; }
            try { switch (o) { case Sound s: Hear(s.X); break; case Speech p: Speak(p); break; case Forget: Drop(); break; } } catch (Exception e) { Console.Error.WriteLine($"assistant : {e.Message}"); Go(VoiceState.Waiting); }
        }
        player?.Stop(); player?.Dispose(); ear?.Dispose(); vad?.Dispose(); mouth?.Dispose(); prints?.Dispose();
    }
    /// La voix prend de la memoire : elle s'en va apres quelques minutes de silence.
    void Idle() { if (mouth is not null && Stage() - mouthAt > 240) { mouth.Dispose(); mouth = null; said.Clear(); } if (state == VoiceState.Listening && !Open) Go(VoiceState.Waiting); if (state == VoiceState.Waiting && Open) Go(VoiceState.Listening); }
    static double Stage() => Environment.TickCount64 / 1000.0;
    /// Oublie la phrase en cours : ni micro coupe, ni session verrouillee ne doivent la laisser finir plus tard.
    void Drop() { vad!.Reset(); vad.Clear(); rest.Clear(); total = 0; startedAt = -1; caught = false; }
    /// sherpa-onnx rend un objet vide, sans erreur, quand un fichier manque.
    static T Real<T>(T o) where T : class { var f = o.GetType().GetFields(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).FirstOrDefault(x => x.FieldType == typeof(System.Runtime.InteropServices.HandleRef)); if (f?.GetValue(o) is System.Runtime.InteropServices.HandleRef { Handle: 0 }) throw new InvalidDataException("un modele ne se charge pas : " + typeof(T).Name); return o; }
    void Hear(float[] x) {
        // Il ne s'ecoute pas parler.
        if (asleep || Speaking || Environment.TickCount64 < Interlocked.Read(ref deafUntil)) { if (startedAt >= 0 || rest.Count > 0) Drop(); MicLevel = 0; return; }
        rest.AddRange(x); int at = 0; for (; at + Step <= rest.Count; at += Step) {
            var w = rest.GetRange(at, Step).ToArray(); float e = 0; foreach (float v in w) e += v * v; float level = MathF.Min(1, MathF.Sqrt(e / Step) * 9); MicLevel = level > MicLevel ? level : MicLevel * 0.86f + level * 0.14f;
            foreach (float v in w) ring[total++ % ring.Length] = v; vad!.AcceptWaveform(w);
            if (vad.IsSpeechDetected()) { if (startedAt < 0) { startedAt = Math.Max(0, total - Step * 14); triedAt = 0; caught = false; } Peek(); } else if (vad.IsEmpty() && startedAt >= 0 && total - startedAt > Rate) { startedAt = -1; caught = false; }
            while (!vad.IsEmpty()) { var s = vad.Front(); vad.Pop(); End(s); }
        }
        rest.RemoveRange(0, at); Idle();
    }
    float[] Cut(long from, long to) { from = Math.Max(from, Math.Max(0, to - ring.Length)); var y = new float[to - from]; for (long i = from; i < to; i++) y[i - from] = ring[i % ring.Length]; return y; }
    string Read(float[] x) { using var s = ear!.CreateStream(); s.AcceptWaveform(Rate, x); ear.Decode(s); return s.Result.Text.Trim(); }
    /// Pendant qu'on parle : son nom des qu'il est dit, puis les mots au fur et a mesure. Une longue conversation qui ne s'adresse pas a lui n'est plus lue.
    void Peek() {
        double long_ = (total - startedAt) / (double)Rate; bool on = caught || Open || Training; if (long_ < 0.75 || long_ - triedAt < (on ? 0.7 : 0.6) || !on && long_ > 3.2 || work.Count > 40) return; triedAt = long_;
        string t = Read(Cut(startedAt, total)); if (t.Length == 0) return; bool called = Wake.Hears(t, out var r); if (!on && !called) return; caught = true; Go(VoiceState.Listening); heard(new(t, called ? r : Words.Plain(t), true, -1, true));
    }
    void End(SpeechSegment seg) {
        long to = Math.Min(total, seg.Start + seg.Samples.Length + Rate / 8), from = Math.Max(0, startedAt >= 0 ? Math.Min(startedAt, seg.Start - Rate / 4) : seg.Start - Rate / 4); bool on = caught || Open || Training; startedAt = -1; caught = false; double secs = (to - from) / (double)Rate; if (!on && secs > 6 || secs < 0.25) return;
        if (on) Go(VoiceState.Thinking); var x = Cut(from, to); string t = Read(x); if (t.Length == 0) { Go(Open ? VoiceState.Listening : VoiceState.Waiting); return; }
        bool called = Wake.Hears(t, out var r); if (!called && !on) return; float mine = Print is { } p && prints is not null ? Same(p, Embed(x)) : -1; if (Training) lastPrint = Embed(x);
        if (OnlyMine && !Training && mine is >= 0 and < Likeness) { Go(VoiceState.Waiting); return; }
        Go(VoiceState.Thinking); heard(new(t, called ? r : Words.Plain(t), called, mine)); if (state == VoiceState.Thinking && work.Count == 0) Go(Open ? VoiceState.Listening : VoiceState.Waiting);
    }
    /// En dessous, ce n'est sans doute pas la personne qui s'est entrainee.
    public const float Likeness = 0.42f; public volatile float[]? lastPrint;
    float[] Embed(float[] x) { using var s = prints!.CreateStream(); s.AcceptWaveform(Rate, x); s.InputFinished(); return Unit(prints.Compute(s)); }
    public static float[] Unit(float[] v) { float q = 0; foreach (float a in v) q += a * a; q = MathF.Sqrt(q) + 1e-9f; return v.Select(a => a / q).ToArray(); }
    public static float Same(float[] a, float[] b) { if (a.Length != b.Length) return -1; float s = 0; for (int i = 0; i < a.Length; i++) s += a[i] * b[i]; return Math.Clamp(s, 0, 1); }

    // --- Parler ---------------------------------------------------------------------------------
    void Speak(Speech p) {
        if (p.Turn != turn) return; Go(VoiceState.Thinking);
        if (mouth is null) { var c = new OfflineTtsConfig(); ref var m = ref c.Model.Supertonic; m.DurationPredictor = pack.Tts("duration_predictor.int8.onnx"); m.TextEncoder = pack.Tts("text_encoder.int8.onnx"); m.VectorEstimator = pack.Tts("vector_estimator.int8.onnx"); m.Vocoder = pack.Tts("vocoder.int8.onnx"); m.TtsJson = pack.Tts("tts.json"); m.UnicodeIndexer = pack.Tts("unicode_indexer.bin"); m.VoiceStyle = pack.Tts("voice.bin"); c.Model.NumThreads = Math.Clamp(Environment.ProcessorCount / 3, 1, 4); mouth = Real(new OfflineTts(c)); }
        // Phrase par phrase : la premiere part pendant que la suivante se prepare.
        var parts = Split(p.Text); float[]? next = null; for (int i = 0; i < parts.Count && p.Turn == turn && !stop; i++) { var x = next ?? Make(parts[i], p.Lang); next = null; if (p.Turn != turn) break; var end = Play(x, mouth.SampleRate); if (i + 1 < parts.Count) next = Make(parts[i + 1], p.Lang); while (Environment.TickCount64 < end && p.Turn == turn && !stop) Thread.Sleep(15); }
        Speaking = false; mouthAt = Stage(); Interlocked.Exchange(ref deafUntil, Environment.TickCount64 + 280); while (work.TryTake(out var o)) if (o is not Sound) { work.Add(o); break; } Go(Open ? VoiceState.Listening : VoiceState.Waiting);
    }
    public static List<string> Split(string t) { var l = new List<string>(); int from = 0; for (int i = 0; i < t.Length; i++) if (t[i] is '.' or '!' or '?' or ':' && (i + 1 == t.Length || t[i + 1] == ' ') && i - from > 24 || i == t.Length - 1) { var s = t[from..(i + 1)].Trim(); if (s.Length > 0) l.Add(s); from = i + 1; } return l; }
    float[] Make(string text, string lang) {
        string key = $"{Voice}|{Pace}|{lang}|{text}"; if (said.TryGetValue(key, out var x)) return x; var g = new OfflineTtsGenerationConfig { Sid = Math.Clamp(Voice, 0, mouth!.NumSpeakers - 1), Speed = Pace, NumSteps = 6 }; g.Extra = new Hashtable { ["lang"] = lang }; using var a = new Disposer(mouth.GenerateWithConfig(text, g, null)); x = a.Of.Samples; if (said.Count > 40) said.Clear(); if (x.Length < 44100 * 8) said[key] = x; return x;
    }
    sealed class Disposer(OfflineTtsGeneratedAudio of) : IDisposable { public OfflineTtsGeneratedAudio Of => of; public void Dispose() => of.Dispose(); }
    long Play(float[] x, int rate) {
        int n = rate / 50; var e = new float[x.Length / n + 1]; for (int i = 0; i < e.Length; i++) { float s = 0; int c = 0; for (int k = i * n; k < Math.Min(x.Length, (i + 1) * n); k++) { s += x[k] * x[k]; c++; } e[i] = c > 0 ? MathF.Min(1, MathF.Sqrt(s / c) * 5.5f) : 0; }
        long now = Environment.TickCount64; envelope = e; Interlocked.Exchange(ref spokeAt, now + 60); Speaking = true; Go(VoiceState.Speaking); long end = now + x.Length * 1000L / rate + 60;
        if (TestPlay is { } t) { t(x, rate); return end; }
        var b = new MemoryStream(44 + x.Length * 2); using (var w = new BinaryWriter(b, System.Text.Encoding.ASCII, true)) { w.Write("RIFF"u8); w.Write(36 + x.Length * 2); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(x.Length * 2); foreach (float v in x) w.Write((short)(Math.Clamp(v * Loud, -1, 1) * 32767)); }
        b.Position = 0; player?.Dispose(); player = new(b); player.Play(); return end;
    }
    public void Dispose() { stop = true; Hush(); mic?.Dispose(); mic = null; if (Thread.CurrentThread != thread) thread.Join(4000); }
}
