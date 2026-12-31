using System.Collections.Concurrent;
using System.Diagnostics;
using LiquidWindows.Core;
using Vortice.Direct3D11;

namespace LiquidWindows.Glass;

/// Ce qu'il faut dessiner pour une image.
sealed class Scene {
    public readonly List<GlassShape> Shapes = new();
    public float Merge;
}

/// Boucle principale : apparition, rendu, reprise apres panne, repos complet une fois masquee.
sealed unsafe class Stage : IDisposable {
    public const float PanelSpace = 520, BarHeight = 76.8f, Gap = 12.8f, Margin = 32;
    public double AnimSeconds = 0.35;
    public readonly ID3D11Device Dev = Gpu.Create();
    public readonly GlassRenderer Glass;
    public GlassWindow Win { get; private set; } = null!; public ScreenCapture Cap { get; }
    public float Scale { get; private set; } public Rectangle Screen { get; private set; }
    /// Remplit la scene ; recoit l'avancement de l'apparition (0 a 1, deja adouci) et le temps ecoule.
    public Action<Scene, float, double> Build;
    /// Dessine icones et textes sur le verre ; le booleen demande des textes sombres.
    public Action<bool>? Paint;
    public Func<uint, nint, nint, nint?>? Message; public event Action? Hidden; public event Action? WindowChanged;
    /// Image de remplacement pour les essais, a la place de l'ecran.
    public ID3D11Texture2D? TestSource; public bool NoSource; public Action? BeforeFrame, AfterFrame;
    public bool UseCapture = true; public event Action? Second; double nextSecond;
    readonly ConcurrentQueue<Action> jobs = new(); readonly AutoResetEvent wake = new(false);
    readonly List<double> gaps = new(); readonly Scene scene = new();
    bool shown, live, token, quit, dark; double reveal, retryAt, showAt, last, tick, drawnAt; long drawn; long presented, capStart;
    Rectangle strip;
    public bool Wanted { get; private set; } public bool Fallback { get; private set; } public double Reveal => reveal;
    public bool DarkText => dark; /// `Shown` : la barre est la, ou en mouvement. `Live` : quelque chose est affiche.
    public bool Shown => shown; public bool Live => live;
    /// Garde la fenetre affichee quand la barre est descendue. `Busy` : quelque chose y bouge.
    public bool Stay; public Func<bool>? Busy;
    /// Barre toujours visible et rien n'y bouge : meme rythme economique que barre descendue. `RestDraw` : temps entre deux dessins si l'ecran ne change pas.
    public Func<bool>? Calm; public double RestDraw = 1, StayDraw = 1; /* `StayDraw` : la meme chose, barre descendue. */ public void Nudge() => drawnAt = 0;
    bool Resting => live && Busy?.Invoke() != true && (!Wanted && reveal <= 0 || Wanted && reveal >= 1 && Calm?.Invoke() == true);
    const uint RestMs = 60; const int UpMs = 30; // barre levee : le verre suit de plus pres ce qui bouge derriere
    public static volatile string Mark = "";
    public static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    public Stage() {
        Glass = new(Dev); Cap = new(Dev); Build = DemoScene; CreateWindow();
        Cap.Lost += why => { Console.Error.WriteLine($"capture perdue : {why}"); Fallback = true; retryAt = Now + 1; };
    }
    void CreateWindow() {
        Screen = new(0, 0, Native.GetSystemMetrics(0), Native.GetSystemMetrics(1)); Scale = Native.GetDpiForMonitor(Native.MonitorFromPoint(default, 1), 0, out uint dpi, out _) == 0 ? dpi / 96f : 1;
        int w = Screen.Width, h = Screen.Height - 1; // tout l'ecran pour y poser le lecteur, moins une ligne pour ne pas passer pour du plein ecran
        Win = new(Dev, new((Screen.Width - w) / 2, Screen.Height - h, w, h)) { Message = (m, a, b) => Message?.Invoke(m, a, b) };
        Glass.Look = GlassLook.Default with { Strength = 36 * Scale / 1.25f, Bezel = 28 * Scale / 1.25f, Blur = 2.5f * Scale / 1.25f, Unit = Scale };
        strip = Win.Bounds;
    }
    /// Apres un changement de resolution, d'echelle ou une sortie de veille.
    bool again;
    public void Rebuild() {
        if (nested) { again = true; return; } // la minuterie appartient a la fenetre
        bool was = shown; Cap.Stop(); shown = live = token = false; reveal = last = tick = 0; Win.Dispose(); CreateWindow(); WindowChanged?.Invoke();
        if (was && !Wanted) Hidden?.Invoke(); else if (was) wake.Set();
    }
    /// Visible dans les enregistrements. Le verre se filmerait alors lui-meme : il garde une image du fond, prise fenetre cachee des captures,
    /// et n'en reprend une que sur demande.
    public bool Record { get => record; set { if (record == value) return; record = Cap.Whole = value; if (live) Restart(); } }
    bool record; double refreshAt, grabAt; const double Settle = 0.08;
    /// Reprend une image du fond dans `delay` secondes. Sans effet quand le verre suit l'ecran en direct.
    public void Refresh(double delay = 0) { if (record && live) { refreshAt = Now + delay; wake.Set(); } }
    void Restart() { Cap.Stop(); Fallback = true; refreshAt = grabAt = 0; Win.Exclude(!record || UseCapture); retryAt = Now + Settle; }
    void StepRecord(bool have, double now) {
        if (!record || TestSource is not null) return; if (!UseCapture) { Win.Exclude(false); return; }
        if (have && !Cap.Held && !Cap.Waiting) { Cap.Hold(); Win.Exclude(false); grabAt = 0; }
        if (!Cap.Held) return;
        if (grabAt > 0 && now >= grabAt) { grabAt = 0; Cap.Resume(); } else if (refreshAt > 0 && now >= refreshAt && grabAt == 0) { refreshAt = 0; grabAt = now + Settle; Win.Exclude(true); }
    }
    /// Coupe ou reprend la capture de l'ecran sans rien masquer.
    public void SetCapture(bool on) { if (on == UseCapture) return; UseCapture = on; Restart(); }
    /// Tout masquer tout de suite (session verrouillee, ecran eteint).
    public void Cut() { Wanted = Stay = false; if (!live) return; bool was = shown; shown = false; reveal = 0; Sleep(); if (was) Hidden?.Invoke(); }
    void Sleep() { Win.Hide(); Cap.Stop(); Win.Exclude(true); refreshAt = grabAt = 0; live = token = false; last = tick = 0; }
    /// Barre pleine largeur `w`, dans les coordonnees de la fenetre.
    public GlassShape BarShape(float w) {
        float h = BarHeight * Scale; return new((Win.Bounds.Width - w) / 2, Win.Bounds.Height - h - Gap * Scale, w, h, h / 2);
    }
    /// La goutte monte puis s'etale.
    public GlassShape Rising(GlassShape bar, float e, float scale) {
        static float Smooth(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }
        float w = bar.H + (bar.W - bar.H) * Smooth(0.25f, 1, e), y = bar.Y + (1 - Smooth(0, 0.6f, e)) * (bar.H + Gap * scale + 4);
        return bar with { X = bar.X + (bar.W - w) / 2, W = w, Y = y };
    }
    void DemoScene(Scene s, float e, double dt) => s.Shapes.Add(Rising(BarShape(900), e, Scale));

    public void Post(Action a) { jobs.Enqueue(a); wake.Set(); }
    public void Show() => Wanted = true;
    public void Hide() => Wanted = false;
    public void Quit() => quit = true;
    bool measuring;
    public void ResetStats() { measuring = true; gaps.Clear(); presented = 0; capStart = Cap.Frames; last = 0; }
    public string Stats() {
        var g = gaps.OrderBy(x => x).ToArray(); double low = g.Length == 0 ? 0 : g.Skip(g.Length * 99 / 100).Average();
        return FormattableString.Invariant($"{presented} {g.Sum():F4} {low:F5} {Cap.Frames - capStart}");
    }
    public void Run() {
        nint h = wake.SafeWaitHandle.DangerousGetHandle();
        while (!quit) {
            while (Native.PeekMessageW(out var m, 0, 0, 0, 1)) { Native.TranslateMessage(ref m); Native.DispatchMessageW(ref m); }
            Jobs(); if (quit) break; Seconds();
            if (!Wanted && !live && !Stay) { Native.MsgWaitForMultipleObjects(1, &h, false, Second is null ? 0xFFFFFFFF : 1000, 0x4FF); continue; }
            Mark = "avant"; if (live) BeforeFrame?.Invoke(); Mark = "image"; Frame(); Mark = "messages";
            if (Resting) Native.MsgWaitForMultipleObjects(1, &h, false, Wanted ? UpMs : RestMs, 0x4FF);
        }
        Win.Hide(); Cap.Stop();
    }
    void Jobs() { Mark = "taches"; while (jobs.TryDequeue(out var j)) j(); }
    void Seconds() { if (Now >= nextSecond) { nextSecond = Now + 1; Mark = "seconde"; Second?.Invoke(); } }
    [System.Runtime.InteropServices.DllImport("user32")] static extern nint SetTimer(nint h, nint id, uint ms, nint p);
    [System.Runtime.InteropServices.DllImport("user32")] static extern bool KillTimer(nint h, nint id);
    public const nint NestedTimer = 77; bool nested, ticking;
    /// Pendant une action de Windows qui a sa propre boucle (glisser un fichier), une minuterie continue de dessiner et de donner signe de vie au gardien.
    public T Nested<T>(Func<T> f) { if (nested) return f(); nint h = Win.Handle; nested = true; SetTimer(h, NestedTimer, 10, 0); try { return f(); } finally { KillTimer(h, NestedTimer); nested = false; if (again) { again = false; Post(Rebuild); } } }
    public void Tick() { if (!nested || ticking || quit) return; ticking = true; try { Jobs(); Seconds(); if (!Wanted && !live && !Stay) return; if (live) BeforeFrame?.Invoke(); Frame(); } finally { ticking = false; } }
    void Frame() {
        if (live && Win.Visible && !token && !Win.WaitFrame()) return; token = live && Win.Visible;
        double now = Now;
        bool rest = Resting; Cap.SlowMs = Wanted ? UpMs : (int)RestMs; Cap.Slow = rest;
        if (!live) { live = true; showAt = now; Fallback = !UseCapture; if (UseCapture) Cap.Start(strip); }
        if (Wanted && !shown) { if (Cap.Held) Refresh(); shown = true; reveal = 0; }
        if (UseCapture && Fallback && !Cap.Running && now >= retryAt) Cap.Start(strip);
        ID3D11Texture2D? tex = TestSource; bool have = TestSource is not null && !NoSource || UseCapture && Cap.TryGetLatest(out tex);
        if (have) Fallback = false; StepRecord(have, now);
        // Pas d'animation avant une image fraiche ; au-dela de 0,5 s, on passe au fond uni.
        if (!have && !Fallback) {
            if (now - showAt < 0.5) { if (Wanted || Stay) { Thread.Sleep(2); return; } }
            else Fallback = true;
        }
        // Au repos, on ne redessine que si l'ecran a change derriere, et une fois par seconde.
        if (rest && Cap.Frames == drawn && now - drawnAt < (Wanted ? RestDraw : StayDraw)) { Win.SetClickThrough(TestPointer is not null || !PointerOnGlass()); return; }
        double dt = tick == 0 ? 1 / 60.0 : Math.Min(now - tick, 0.05); tick = now;
        reveal = AnimSeconds <= 0 ? (Wanted ? 1 : 0) : Math.Clamp(reveal + (Wanted ? dt : -dt) / AnimSeconds, 0, 1);
        if (!Wanted && reveal <= 0) { bool was = shown; shown = false; if (!Stay) Sleep(); if (was) Hidden?.Invoke(); if (!live) return; }
        scene.Shapes.Clear(); scene.Merge = 0;
        Build(scene, (float)(1 - Math.Pow(1 - reveal, 3)), dt);
        var used = Used(); Win.SetClip(used); Cap.Region = Rectangle.Inflate(used, (int)Margin, (int)Margin);
        // Le bas de l'ecran reste a jour pour que la barre remonte sur une image fraiche, meme si rien ne bouge.
        if (!shown) { int low = (int)(150 * Scale); Cap.Region = Rectangle.Union(Cap.Region, new(0, Win.Bounds.Height - low, Win.Bounds.Width, low)); }
        Win.SetClickThrough(TestPointer is not null || !PointerOnGlass());
        Mark = "verre"; Glass.Render(have ? tex : null, Win.Target, Win.Bounds.Size, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(scene.Shapes), scene.Merge);
        if (!have) dark = false; else if (Glass.Luminance > 0.6f) dark = true; else if (Glass.Luminance < 0.5f) dark = false;
        if (Glass.Colors.Text >= 0) dark = Glass.Colors.Text == 1; float aim = dark ? 1 : 0; Glass.Theme = AnimSeconds <= 0 || reveal < 0.2 && !Stay ? aim : Math.Clamp(Glass.Theme + MathF.Sign(aim - Glass.Theme) * (float)dt * 7, 0, 1);
        Mark = "dessin"; Paint?.Invoke(dark);
        Mark = "present"; AfterFrame?.Invoke(); Win.Present(); token = false; drawn = Cap.Frames; drawnAt = now;
        if (!Win.Visible) Win.Show();
        double t = Now; if (last != 0 && measuring) gaps.Add(t - last); last = t; presented++;
    }
    Rectangle Used() {
        if (scene.Shapes.Count == 0) return default;
        var r = Rectangle.FromLTRB((int)scene.Shapes.Min(s => s.X) - 20, (int)scene.Shapes.Min(s => s.Y) - 20, (int)scene.Shapes.Max(s => s.Right) + 20, (int)scene.Shapes.Max(s => s.Bottom) + 24);
        return Rectangle.Intersect(r, new(Point.Empty, Win.Bounds.Size));
    }
    /// Souris fictive : la fenetre laisse alors passer tous les vrais clics.
    public PointF? TestPointer;
    public PointF Pointer() { if (TestPointer is { } t) return t; if (Native.GetCursorPos(out var p)) cursor = p; return new(cursor.X - Win.Bounds.X, cursor.Y - Win.Bounds.Y); }
    Point cursor; // refusee sur l'ecran de verrouillage : on garde la derniere
    public bool PointerOnGlass() { var p = Pointer(); foreach (var s in scene.Shapes) if (!s.Through && s.Contains(p.X, p.Y)) return true; return false; }
    public void Dispose() { Cap.Dispose(); Glass.Dispose(); Win.Dispose(); Dev.Dispose(); }
}
