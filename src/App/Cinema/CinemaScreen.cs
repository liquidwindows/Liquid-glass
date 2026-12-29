using System.Collections.Concurrent;
using LiquidWindows.Core;
using LiquidWindows.Glass;
using LiquidWindows.SystemState;
using LiquidWindows.Ui;
using Vortice.Direct2D1;
using Vortice.Direct3D11;
using Ink = LiquidWindows.Ui.Ink;

namespace LiquidWindows.Cine;

/// Ce que l'ecran demande a la barre, qui tourne sur un autre thread.
sealed class CinemaLinks {
    public required Func<Track?> Track; public required MediaWatcher Media; public required Lyrics Lyrics; public required BassListener Sound;
    /// Un reglage a change ; molette : volume du lecteur, puis son texte.
    public Action Changed = () => { }; public Action<float> Volume = _ => { }; public Action Closed = () => { }; public Action<string> Share = _ => { }; public float? TestBass;
    /// Notifications arrivees pendant l'absence ; ouvrir l'appli de l'une d'elles.
    public Func<AwayView> Away = () => AwayView.Empty; public Action<string, IReadOnlyList<uint>> OpenNote = (_, _) => { };
}

/// Lecteur en plein ecran : son propre thread et sa propre carte graphique logique, pour ne jamais gener la barre.
sealed partial class CinemaScreen {
    readonly Settings all; readonly Cinema c; readonly CinemaLinks link; readonly Rectangle bounds; readonly bool hidden; readonly ConcurrentQueue<Action> jobs = new(); volatile bool stop; volatile string toast = ""; double toastUntil;
    CinemaWindow win = null!; Painter paint = null!; GlassRenderer glass = null!; ID3D11Device dev = null!; float W, H, U, D; double now, lastMove, last; float fade, idle; public bool Alive { get; private set; } = true; public long Frames { get; private set; }
    /// Apres chaque image, pour les essais.
    public Action<ID3D11Device, ID3D11Texture2D>? AfterFrame; public nint Handle => win?.Handle ?? 0; public bool InFront => win?.Front == true; public string Toast => toast; public bool Instant; /// Pour mesurer : aucune pause, mais chaque image attend la fin du travail de la carte graphique.
    public volatile bool Bench;
    public CinemaScreen(Settings s, CinemaLinks links, Rectangle screen, bool test = false, bool saver = false) { Saver = saver; all = s; c = s.Cinema; link = links; bounds = screen; hidden = test; new Thread(Run) { IsBackground = true, Name = "cinema" }.Start(); }
    /// Ouvert tout seul : se ferme au premier geste.
    public bool Saver { get; }
    public void Post(Action a) => jobs.Enqueue(a); public void Close() => stop = true; public void Focus() => Post(() => win.Show());
    public void Say(string text, double seconds = 1.4) { toast = text; Post(() => toastUntil = Stage.Now + seconds); }
    void Run() {
        try {
            using (dev = Gpu.Create()) using (win = new(dev, bounds, hidden, Saver)) using (paint = new(dev)) using (glass = new(dev)) {
                W = bounds.Width; H = bounds.Height; U = MathF.Min(W / 1920, H / 1080); D = MathF.Max(1, U * 1.15f); win.Message = OnMessage;
                var d = Gpu.Desc((int)W, (int)H, BindFlags.RenderTarget | BindFlags.ShaderResource);
                using var under = dev.CreateTexture2D(d); using var over = dev.CreateTexture2D(d); using var mid = dev.CreateTexture2D(d); using var midDraw = paint.Surface(mid, true); using var overView = dev.CreateRenderTargetView(over);
                using var underDraw = paint.Surface(under, true); using var overRead = paint.Surface(over, false); using var final = paint.Surface(win.Buffer, true);
                glass.Look = GlassLook.Default with { Strength = 30 * D, Bezel = 22 * D, Blur = 5 * D, Unit = D, Contrast = 0.9f, Shadow = 0.25f }; silentAt = Stage.Now; lastMove = silentAt - (Saver ? 3 : 0); idle = 0; bool shown = false; var shapes = new List<GlassShape>();
                while (true) {
                    while (Native.PeekMessageW(out var m, 0, 0, 0, 1)) { Native.TranslateMessage(ref m); Native.DispatchMessageW(ref m); }
                    while (jobs.TryDequeue(out var j)) j(); if (Bench) { using var q = dev.CreateQuery(QueryType.Event); dev.ImmediateContext.End(q); dev.ImmediateContext.Flush(); while (!dev.ImmediateContext.IsDataAvailable(q)) Thread.SpinWait(50); } else if (shown && !win.WaitFrame()) { if (stop) break; continue; }
                    now = Stage.Now; float dt = last == 0 ? 1 / 60f : (float)Math.Min(0.05, now - last); last = now;
                    fade = Math.Clamp(fade + (stop ? -dt : dt) / (Instant ? 0.001f : 0.32f), 0, 1); if (stop && fade <= 0) break;
                    Step(dt); shapes.Clear(); AddFrames(shapes); int frames = shapes.Count; void Lens(ID3D11Texture2D from) => glass.Render(from, overView, new((int)W, (int)H), System.Runtime.InteropServices.CollectionsMarshal.AsSpan(shapes), 0);
                    paint.Use(underDraw); paint.Begin(); PaintBack(); PaintDust(); PaintUnder(); paint.End();
                    if (frames > 0) Lens(under); shapes.Clear(); AddMenu(shapes); bool front = shapes.Count > 0;
                    paint.Use(front ? midDraw : final); paint.Begin(); paint.Copy(underDraw); if (frames > 0) paint.Copy(overRead); PaintContent(); paint.End();
                    // Le menu est un verre pose sur tout le reste : paroles et textes se deforment et se floutent dessous.
                    if (front) { Lens(mid); paint.Use(final); paint.Begin(); paint.Copy(midDraw); paint.Copy(overRead); } else paint.Begin(); PaintTop(); paint.End(); AfterFrame?.Invoke(dev, win.Buffer); win.Present(); Frames++;
                    float e = fade * fade * (3 - 2 * fade); win.Fade(e); if (!shown) { shown = true; win.Show(); }
                    // Une autre fenetre est passee devant : inutile de dessiner a pleine vitesse.
                    if (!win.Front) Thread.Sleep(80); else if (Resting) Thread.Sleep(40);
                }
                FreeCovers(); paint.Release();
            }
        } catch (Exception e) { Console.Error.WriteLine($"plein ecran : {e}"); }
        finally { Native.SetThreadExecutionState(0x80000000); Alive = false; link.Closed(); }
    }

    // --- Musique ------------------------------------------------------------------
    Track? track; double seenAt; int coverId = -2; ID2D1Bitmap? cover, oldCover, back, oldBack; float mix = 1, light = 0.3f, oldLight = 0.3f; Rgb a = new(1, 1, 1), b = new(1, 1, 1), a0, b0; float madeBlur = -1; byte[]? source; int sourcePx;
    float beat, spin, spinSpeed, lyricIn; LyricSheet? sheet; LyricFlow? flow; string flowKey = ""; float scroll; int line; double time; bool keeping;
    void FreeCovers() { cover?.Dispose(); oldCover?.Dispose(); back?.Dispose(); oldBack?.Dispose(); cover = oldCover = back = oldBack = null; foreach (var i in noteIcons.Values) i?.Dispose(); noteIcons.Clear(); }
    bool Playing => track is { Playing: true };
    static string Family(string id) => id switch { "elegante" => "Georgia", "machine" => "Cascadia Mono", "manuscrite" => "Segoe Print", "epaisse" => "Arial Black", _ => Painter.TextFont };
    void MakeBack() {
        madeBlur = c.BackBlur; if (source is null) return; int n = Math.Min(sourcePx, c.BackBlur < 0.03f ? 640 : 256); var px = Cinema.Shrink(source, sourcePx, n); (px, light) = Cinema.Blur(px, n, c.BackBlur < 0.03f ? 0 : Math.Max(1, (int)(c.BackBlur * c.BackBlur * n * 0.16f))); back?.Dispose(); back = paint.Bitmap(px, n);
    }
    void SwapCover(Track t) {
        coverId = t.CoverId; oldCover?.Dispose(); oldBack?.Dispose(); (oldCover, oldBack, oldLight) = (cover, back, light); cover = back = null; a0 = a; b0 = b; (source, sourcePx) = t.Big is not null ? (t.Big, t.BigPx) : (t.Cover, Track.CoverPx);
        if (source is not null) { cover = paint.Bitmap(source, sourcePx); (a, b) = Palette.Two(source); MakeBack(); } else { a = new(0.45f, 0.55f, 0.75f); b = new(0.6f, 0.45f, 0.7f); light = 0.1f; } mix = Instant ? 1 : 0;
    }
    void Step(float dt) {
        if (link.Track() is { } t) { track = t; seenAt = now; } else if (now - seenAt > 2) track = null;
        if (track is { } k && k.CoverId != coverId) { if (k.Big is not null || k.Cover is not null || now - seenAt > 0.5 || coverId == -2) SwapCover(k); } if (MathF.Abs(madeBlur - c.BackBlur) > 0.001f && drag != Grab.Slider) MakeBack();
        mix = MathF.Min(1, mix + dt / 0.8f); float hit = link.TestBass ?? (Playing ? link.Sound.Level : 0); beat = hit > beat ? beat + (hit - beat) * 0.6f : MathF.Max(0, beat - dt * 2.6f);
        spinSpeed += ((c.Spin && Playing ? 1 : 0) - spinSpeed) * MathF.Min(1, dt * 1.6f); spin = c.Spin || spinSpeed > 0.01f ? (spin + dt * spinSpeed * 0.7f) % (2 * MathF.PI) : 0;
        bool still = Saver || c.HideIdle && now - lastMove > 3 && !menu && !editing && drag == Grab.None && track is not null; idle = Math.Clamp(idle + (still ? -dt : dt * 2.5f) / 0.5f, 0, 1);
        StepSaver(); StepLyrics(dt); StepBars(); StepRing(); if (c.Dust && !Instant) dust.Step(dt, beat); StepMenu(dt); StepNotes(dt); bool keep = c.KeepOn && Playing && win.Front; if (keep != keeping) { keeping = keep; Native.SetThreadExecutionState(keep ? 0x80000003u : 0x80000000u); }
    }
    void StepLyrics(float dt) {
        sheet = all.Lyrics && c.Lyrics.On && track is { } t ? link.Lyrics.For(t) : null; float to = sheet is { Count: > 0 } || editing ? 1 : 0; lyricIn += (to - lyricIn) * (Instant ? 1 : MathF.Min(1, dt * 5)); if (sheet is not { Count: > 0 }) { flow = null; flowKey = ""; return; }
        float size = 38 * U * c.Lyrics.Size, width = LyricBox.Width; string key = $"{track!.Title}\n{track.Artist}\n{size:F1} {width:F0} {c.Font} {c.Grow} {c.GrowPower:F2} {sheet.Count}"; bool fresh = key != flowKey;
        if (fresh) { flowKey = key; paint.Family = Family(c.Font); flow = new(sheet, size, width, w => paint.Measure(w, size, true), Bigger); paint.Family = Painter.TextFont; }
        time = track.Now + all.LyricShift; line = sheet.IndexAt(time); int show = line; while (show > 0 && sheet[show].Words.Count == 0) show--; float want = flow!.Middle(show); scroll = fresh || Instant ? want : scroll + (want - scroll) * MathF.Min(1, dt * 7);
    }
    float Bigger => c.Grow ? 0.08f + 0.34f * c.GrowPower : 0;
    readonly float[] bars = new float[28];
    public void Loud(float v) => link.TestBass = v;
    /// Niveau du son, des graves (0) aux aigus (1).
    float Sound(float at) { float p = Math.Clamp(at, 0, 1) * (Equalizer.Bands - 1); int k = Math.Min(Equalizer.Bands - 2, (int)p); float L(int q) => link.TestBass is { } x ? x * (1 - 0.14f * q) : Playing ? link.Sound.Bands[q] : 0; return Mix(L(k), L(k + 1), p - k); }
    // Egaliseur autour de la pochette : une moitie, l'autre est son reflet. Les graves, plus hauts, sont en haut : le titre est souvent dessous.
    readonly float[] ring = new float[45]; readonly Dust dust = new();
    void StepRing() { if (!c.Ring || !c.Cover.On) return; for (int i = 0; i < ring.Length; i++) { float v = Sound((i + 0.5f) / ring.Length) * (0.66f + 0.34f * MathF.Sin(i * 2.3f + (float)(now * 6 % 62.83)) * MathF.Cos(i * 0.9f - (float)(now * 3.1 % 62.83))); ring[i] += (v - ring[i]) * (v > ring[i] ? 0.5f : 0.18f); } }
    void PaintRing(RectangleF r, float radius) {
        if (!c.Ring) return; var mid = new PointF(r.X + r.Width / 2, r.Y + r.Height / 2); int half = ring.Length; float gap = r.Width * 0.024f + 5 * U, width = MathF.Max(2, r.Width * 0.013f), most = MathF.Min(r.Width * 0.17f * c.RingPower, MathF.Max(r.Width * 0.06f, r.Y - gap - 8 * U)); // sans sortir en haut de l'ecran
        for (int i = 0; i < 2 * half; i++) {
            int k = i < half ? i : 2 * half - 1 - i; var q = RingPath.At(r.Width + 2 * gap, r.Height + 2 * gap, radius + gap, (i + 0.5f) / (2 * half)); float v = MathF.Min(1, ring[k]), len = 0.1f + most * v; var from = new PointF(mid.X + q.X, mid.Y + q.Y);
            paint.Line(from, new(from.X + q.Nx * len, from.Y + q.Ny * len), width, C(Accent.To(Accent2, k / (float)(half - 1)).To(new(1, 1, 1), 0.42f), 0.5f + 0.5f * MathF.Min(1, v * 1.6f)));
        }
    }
    void PaintDust() {
        if (!c.Dust || restIn >= 1) return; int n = Dust.Count(c.DustAmount); for (int i = 0; i < n; i++) { var p = dust[i]; float s = (2.4f + 7.5f * p.Size) * U * (1 + 0.5f * beat), o = p.Glow * (0.5f + 0.4f * beat); var col = (i % 2 == 0 ? Accent : Accent2).To(new(1, 1, 1), 0.45f); var at = new PointF(p.X * W, p.Y * H); paint.Fill(Around(at, s * 3.2f, s * 3.2f), s * 1.6f, C(col, o * 0.16f)); paint.Fill(Around(at, s, s), s / 2, C(col, o)); }
    }
    void StepBars() {
        if (!c.Bars.On) return; int n = bars.Length; for (int i = 0; i < n; i++) {
            float v = Sound(MathF.Abs(i - (n - 1) / 2f) / (n / 2f)) * (0.72f + 0.28f * MathF.Sin(i * 1.7f + (float)(now * 5 % 62.83))); bars[i] += (v - bars[i]) * 0.4f;
        }
    }
    static float Mix(float a, float b, float t) => a + (b - a) * t;

    // --- Places ---------------------------------------------------------------------
    PointF At(Block b) => new((b.X + c.Shift(b, false) * (1 - lyricIn)) * W, b.Y * H);
    static RectangleF Around(PointF p, float w, float h) => new(p.X - w / 2, p.Y - h / 2, w, h);
    RectangleF CoverBox => Around(At(c.Cover), 460 * U * c.Cover.Size, 460 * U * c.Cover.Size);
    int InfoRows => (c.Title ? 1 : 0) + (c.Artist ? 1 : 0) + (c.Album ? 1 : 0);
    RectangleF InfoBox => Around(At(c.Info), 660 * U * c.Info.Size, 150 * U * c.Info.Size);
    RectangleF LyricBox => Around(At(c.Lyrics), MathF.Min(W * 0.98f, 860 * U * c.Lyrics.Size * c.LyricWidth), MathF.Min(H * 0.98f, (c.Lines * 1.3f * 1.62f + 0.6f) * 38 * U * c.Lyrics.Size));
    RectangleF ControlBox => Around(At(c.Controls), 620 * U * c.Controls.Size, 112 * U * c.Controls.Size);
    RectangleF BarsBox => Around(At(c.Bars), 420 * U * c.Bars.Size, 90 * U * c.Bars.Size);
    RectangleF ClockBox => Around(At(c.Clock), 230 * U * c.Clock.Size, 92 * U * c.Clock.Size);
    public RectangleF Box(Block b) => ReferenceEquals(b, c.Cover) ? CoverBox : ReferenceEquals(b, c.Info) ? InfoBox : ReferenceEquals(b, c.Lyrics) ? LyricBox : ReferenceEquals(b, c.Controls) ? ControlBox : ReferenceEquals(b, c.Bars) ? BarsBox : ReferenceEquals(b, c.Notes) ? NoteRest : ClockBox;
    RectangleF SeekBar { get { var r = ControlBox; float k = U * c.Controls.Size; return new(r.X + 62 * k, r.Y + 6 * k, r.Width - 124 * k, 22 * k); } }
    /// Aleatoire, precedent, lecture, suivant, repetition.
    public RectangleF Button(int i) { var r = ControlBox; float k = U * c.Controls.Size, s = 66 * k; return new(r.X + r.Width / 2 + (i - 2) * 88 * k - s / 2, r.Bottom - s - 4 * k, s, s); }
    /// Reglages, puis fermer.
    public RectangleF Corner(int i) { float s = 46 * D; return new(W - (2 - i) * (s + 12 * D) - 10 * D, 20 * D, s, s); }
    public RectangleF DoneBox => Around(new(W / 2, 46 * D), 210 * D, 46 * D);

    // --- Dessin ------------------------------------------------------------------------
    static Ink C(Rgb c, float a) => new(c.R, c.G, c.B, a);
    Ink White(float k) => new(1, 1, 1, k); Rgb Accent => a0.To(a, mix); Rgb Accent2 => b0.To(b, mix);
    void PaintBack() {
        paint.Clear(new Ink(0, 0, 0, 1)); float t = (float)(now % 100000), pulse = c.BackBeat ? beat : 0; bool move = c.BackMove && !Instant; var r = new RectangleF(0, 0, W, H);
        switch (c.Back) {
            case "pochette":
                float z = (c.BackMove ? 1.14f + 0.05f * MathF.Sin(t * 0.11f) : 1.02f) + 0.018f * pulse; var m = move ? new PointF(W * 0.03f * MathF.Sin(t * 0.083f), H * 0.03f * MathF.Cos(t * 0.067f)) : default;
                if (oldBack is not null && mix < 1) paint.Fill(oldBack, r, z, m, 1); if (back is not null) paint.Fill(back, r, z, m, oldBack is null ? 1 : mix); else if (mix >= 1) paint.Fill(r, 0, C(new Rgb(0.1f, 0.11f, 0.15f), 1));
                paint.Fill(r, 0, new(0, 0, 0, Math.Clamp(Mix(c.Dim(oldLight), c.Dim(light), mix) - 0.07f * pulse, 0, 1))); break;
            case "degrade":
                float g = c.BackLight * (1 + 0.25f * pulse); paint.Fill(r, 0, C(Accent2, 0.16f * c.BackLight)); float w = move ? t : 0; void Spot(Rgb q, float px, float py, float s, float k) => paint.Glow(new(px * W, py * H), s * W, s * W * 0.8f, C(q, Math.Clamp(k * g, 0, 1)));
                Spot(Accent, 0.22f + 0.1f * MathF.Sin(w * 0.13f), 0.28f + 0.12f * MathF.Cos(w * 0.1f), 0.62f, 0.75f); Spot(Accent2, 0.8f + 0.1f * MathF.Cos(w * 0.09f), 0.72f + 0.1f * MathF.Sin(w * 0.12f), 0.66f, 0.7f); Spot(Accent.To(Accent2, 0.5f), 0.55f + 0.16f * MathF.Sin(w * 0.07f), 0.1f, 0.42f, 0.4f); break;
            case "couleur": paint.Fill(r, 0, C(Accent, Math.Clamp(0.55f * c.BackLight + 0.06f * pulse, 0, 1))); break;
        }
        PaintRest();
    }
    float RadiusOf(RectangleF r) => c.Shape switch { "ronde" => r.Width / 2, "carree" => 0, _ => r.Width * 0.06f };
    /// Sous le verre : cadres, lueur et pochette.
    void PaintUnder() {
        if (restIn > 0.5f || !c.Cover.On || track is null && !editing) return; var r = CoverBox; float s = 1 + (c.BackBeat ? 0.012f * beat : 0); r = Around(new(r.X + r.Width / 2, r.Y + r.Height / 2), r.Width * s, r.Height * s); float rad = RadiusOf(r); var mid = new PointF(r.X + r.Width / 2, r.Y + r.Height / 2);
        if (c.Halo) { float k = r.Width * (0.86f + 0.1f * beat); paint.Glow(mid, k, k, C(Accent, Math.Clamp((0.42f + 0.4f * beat) * c.HaloPower, 0, 1))); }
        for (int i = 6; i > 0; i--) { float e = i * 4 * U; paint.Fill(new(r.X - e, r.Y - e + 8 * U, r.Width + 2 * e, r.Height + 2 * e), rad + e, new(0, 0, 0, 0.055f)); }
        PaintRing(r, rad);
        if (oldCover is not null && mix < 1) paint.Cover(oldCover, r, rad, 1, 1, spin); if (cover is not null) paint.Cover(cover, r, rad, oldCover is null ? 1 : mix, 1, spin);
        else if (mix >= 1 || oldCover is null) { paint.Fill(r, rad, new(1, 1, 1, 0.1f)); paint.Text("\uE8D6", r, r.Width * 0.34f, White(0.7f), Align.Center, glyph: true); }
        if (c.Shape == "ronde" && c.Spin) { float h = r.Width * 0.16f; paint.Fill(Around(mid, h, h), h / 2, new(0.04f, 0.05f, 0.07f, 0.85f)); paint.Fill(Around(mid, h * 0.3f, h * 0.3f), h * 0.15f, White(0.85f)); }
    }
    void AddMenu(List<GlassShape> s) {
        if (menuIn > 0.01f) { var m = MenuBox; s.Add(new(m.X, m.Y, m.Width, m.Height, 28 * D)); }
        if (editing) s.Add(Shape(DoneBox, 23 * D)); else if (toastUntil > now) s.Add(Shape(DoneBox, 23 * D));
        if (NotesShown) s.Add(Shape(NoteBox, 26 * NoteK));
    }
    void AddFrames(List<GlassShape> s) {
        if (c.Frames && restIn <= 0.5f) { if (c.Lyrics.On && sheet is not null && lyricIn > 0.5f) s.Add(Shape(RectangleF.Inflate(LyricBox, 26 * U, 4 * U), 34 * U)); if (c.Info.On && InfoRows > 0) s.Add(Shape(RectangleF.Inflate(InfoBox, 6 * U, 6 * U), 30 * U)); if (c.Controls.On && idle > 0.5f) s.Add(Shape(RectangleF.Inflate(ControlBox, 14 * U, 10 * U), 34 * U)); if (c.Clock.On) s.Add(Shape(ClockBox, 28 * U)); if (c.Bars.On) s.Add(Shape(RectangleF.Inflate(BarsBox, 18 * U, 12 * U), 28 * U)); }
    }
    static GlassShape Shape(RectangleF r, float radius) => new(r.X, r.Y, r.Width, r.Height, MathF.Min(radius, r.Height / 2));
    Rgb TextRgb => c.TextColor == "pochette" ? Accent.To(new(1, 1, 1), 0.45f) : new(1, 1, 1);
    static Align Side(int i) => i == 0 ? Align.Left : i == 2 ? Align.Right : Align.Center;
    void PaintContent() {
        if (restIn > 0.5f) { PaintRestClock(); return; }
        paint.Family = Family(c.Font); PaintInfo(); PaintLyrics(); PaintClock(); paint.Family = Painter.TextFont; PaintBars(); PaintControls();
        if (track is null && !editing) { paint.Text("\uE8D6", new(0, H * 0.36f, W, 90 * U), 64 * U, White(0.5f), Align.Center, glyph: true); paint.Text(L.T("Lance une musique, elle apparaîtra ici"), new(0, H * 0.47f, W, 60 * U), 26 * U, White(0.85f), Align.Center); }
    }
    void PaintTop() {
        PaintNotes(); if (editing) PaintEdit(); PaintMenu();
        if (!editing && toastUntil > now) paint.Text(toast, DoneBox, 15 * D, White(1), Align.Center, true);
        float o = idle; if (o > 0.01f) for (int i = 0; i < 2; i++) { var r = Corner(i); if (menuIn > 0.5f && MenuBox.IntersectsWith(r)) continue; bool on = r.Contains(mouse); paint.Fill(r, r.Height / 2, White((on ? 0.26f : 0.13f) * o)); paint.Text(i == 0 ? "\uE713" : "\uE711", r, 17 * D, White(o), Align.Center, glyph: true); }
    }
    void PaintInfo() {
        if (!c.Info.On || track is not { } t || InfoRows == 0) return; var r = InfoBox; float k = U * c.Info.Size, h = (c.Title ? 62 : 0) + (c.Artist ? 40 : 0) + (c.Album ? 32 : 0), y = r.Y + (r.Height - h * k) / 2; var al = Side(c.Info.Align); var q = TextRgb;
        void One(string s, float height, float size, float o, bool bold) { if (s.Length == 0) return; var box = new RectangleF(r.X, y, r.Width, height * k); float w = paint.Measure(s, size * k, bold); if (w > box.Width) size *= MathF.Max(0.62f, box.Width / w); paint.Text(s, box, size * k, C(q, o), al, bold); y += height * k; }
        if (c.Title) One(t.Title, 62, 44, 1, true); if (c.Artist) One(t.Artist, 40, 26, 0.86f, false); if (c.Album) One(t.Album, 32, 20, 0.62f, false);
    }
    void PaintClock() { if (!c.Clock.On) return; var r = ClockBox; float k = U * c.Clock.Size; var d = DateTime.Now; paint.Text(d.ToShortTimeString(), r with { Height = 56 * k }, 42 * k, C(TextRgb, 1), Align.Center, true); paint.Text(L.Day(d, true), r with { Y = r.Y + 54 * k, Height = 28 * k }, 17 * k, C(TextRgb, 0.75f), Align.Center); }
    void PaintBars() {
        if (!c.Bars.On) return; var r = BarsBox; int n = bars.Length; float step = r.Width / n, w = step * 0.56f; for (int i = 0; i < n; i++) { float h = MathF.Max(w, r.Height * MathF.Min(1, bars[i])); paint.Fill(new(r.X + i * step + (step - w) / 2, r.Y + (r.Height - h) / 2, w, h), w / 2, C(Accent.To(Accent2, i / (float)(n - 1)), 0.95f)); }
    }
    void PaintControls() {
        if (!c.Controls.On || track is not { } t || idle < 0.01f) return; var r = ControlBox; float k = U * c.Controls.Size, o = idle; var s = SeekBar;
        if (t.Duration > 0) {
            double at = drag == Grab.Seek ? seek * t.Duration : t.Now; float p = (float)Math.Clamp(at / t.Duration, 0, 1), h = (s.Contains(mouse) || drag == Grab.Seek ? 8 : 5) * k, y = s.Y + (s.Height - h) / 2;
            paint.Fill(new(s.X, y, s.Width, h), h / 2, White(0.25f * o)); paint.Fill(new(s.X, y, MathF.Max(h, s.Width * p), h), h / 2, C(Accent.To(new(1, 1, 1), 0.35f), o)); if (h > 6 * k) paint.Fill(Around(new(s.X + s.Width * p, y + h / 2), 16 * k, 16 * k), 8 * k, White(o));
            paint.Text(Timeline.Text(at), new(r.X, s.Y, 56 * k, s.Height), 14 * k, White(0.8f * o), Align.Left); paint.Text(Timeline.Text(t.Duration), new(r.Right - 56 * k, s.Y, 56 * k, s.Height), 14 * k, White(0.8f * o), Align.Right);
        }
        (string G, bool Can, bool On)[] g = [("\uE8B1", t.CanShuffle, t.Shuffle), ("\uF8AC", t.CanPrev, true), (t.Playing ? "\uF8AE" : "\uF5B0", true, true), ("\uF8AD", t.CanNext, true), (t.Repeat == 1 ? "\uE8ED" : "\uE8EE", t.CanRepeat, t.Repeat != 0)];
        for (int i = 0; i < 5; i++) { var q = Button(i); bool on = q.Contains(mouse) && g[i].Can; if (i == 2) paint.Fill(q, q.Width / 2, White((on ? 0.3f : 0.18f) * o)); else if (on) paint.Fill(q, q.Width / 2, White(0.13f * o)); paint.Text(g[i].G, q, (i == 2 ? 28 : i is 1 or 3 ? 23 : 18) * k, White(o * (!g[i].Can ? 0.25f : g[i].On ? 1 : 0.55f)), Align.Center, glyph: true); }
    }
    readonly List<(RectangleF Box, int Line)> lineBoxes = new();
    void PaintLyrics() {
        lineBoxes.Clear(); if (!c.Lyrics.On || flow is not { } f || sheet is not { } sh || lyricIn < 0.02f) return; var box = LyricBox; var q = TextRgb; float mid = box.Y + box.Height / 2, reach = (c.Lines + 1) / 2f; paint.Clip(RectangleF.Inflate(box, f.Size, 0));
        int near = Math.Max(0, line); for (int i = Math.Max(0, near - 10); i < Math.Min(sh.Count, near + 11); i++) {
            float y = mid + f.Top[i] - scroll; if (y > box.Bottom || y + f.Height[i] < box.Top) continue; var l = sh[i]; bool here = i == line; float d = MathF.Abs(i - line); if (d >= reach + 0.01f) continue;
            float o = (here ? 1 : Math.Clamp(0.5f - 0.09f * (d - 1), 0.12f, 0.5f)) * lyricIn * Math.Clamp(MathF.Min(y + f.Height[i] - box.Top, box.Bottom - y) / f.Size, 0, 1); var area = new RectangleF(box.X, y, box.Width, f.Height[i]); bool over = !here && c.SeekLine && !menu && !editing && area.Contains(mouse) && track is { CanSeek: true }; if (over) o = MathF.Max(o, 0.8f * lyricIn);
            lineBoxes.Add((area, i)); if (l.Words.Count == 0) { if (here) paint.Text("♪", area, f.Size, C(q, o), Side(c.Lyrics.Align), true); continue; }
            for (int r = 0; r < f.Rows[i].Length; r++) {
                var row = f.Rows[i][r]; float all = 0; Span<float> g = row.Count <= 64 ? stackalloc float[row.Count] : new float[row.Count];
                for (int k = 0; k < row.Count; k++) { g[k] = here && c.Grow ? l.Grow(row.First + k, time) * Bigger : 0; all += f.Words[i][row.First + k] * (1 + g[k]) + (k > 0 ? f.Space : 0); }
                float x = c.Lyrics.Align == 0 ? box.X : c.Lyrics.Align == 2 ? box.Right - all : box.X + (box.Width - all) / 2, cy = y + (r + 0.5f) * f.Size * 1.3f;
                for (int k = 0; k < row.Count; k++) { int w = row.First + k; float ww = f.Words[i][w] * (1 + g[k]), v = here && c.Grow ? o * (0.5f + 0.5f * l.Sung(w, time)) : o; paint.Word(l.Words[w].Text, new(x + ww / 2, cy), f.Words[i][w], f.Size, 1 + g[k], C(q, v)); x += ww + f.Space; }
            }
        }
        paint.Unclip();
    }
}
