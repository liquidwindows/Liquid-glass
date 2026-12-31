using LiquidWindows.Core;
using LiquidWindows.Glass;
using LiquidWindows.Voice;
using Color4 = LiquidWindows.Ui.Ink;

namespace LiquidWindows.Ui;

/// L'assistant a l'ecran : des cercles gradues dans une seule plaque de verre, et le tableau de bord en grand.
sealed partial class BarUi {
    internal static readonly (string Id, string Name)[] OrbPlaces = [("bas", "En bas"), ("haut", "En haut"), ("centre", "Au centre")];
    double orbUntil, orbBig, orbHide; string orbHeard = "", orbSaid = ""; float orbLift, orbOut, orbW, orbH, orbTurn, orbLevel, orbWide; GlassShape orbShape; bool orbPress, orbSmall, boardOn; (string Text, float Size, List<string> Lines) orbText = ("", 0, []);
    /// Pour les essais : etat et force du son.
    public (VoiceState State, float Level)? TestOrb; public GlassShape Orb => orbShape; public string OrbSays => orbSaid;
    VoiceState OrbState => TestOrb?.State ?? voiceBox?.State ?? VoiceState.Off;
    void OrbStay(double s) { orbUntil = Math.Max(orbUntil, Stage.Now + s); if (!st.Live && KeepUp) { Prepare(); st.Stay = true; } st.Nudge(); }
    bool OrbAllowed => !suspended && !native.Peeking && !InCinema && Stage.Now >= orbHide;
    bool OrbLit => OrbAllowed && Stage.Now < orbUntil; bool OrbRest => OrbAllowed && settings.OrbAlways && VoiceOn && BarUp && panel is null && islandOut <= 0;
    bool OrbKeeps => OrbLit || orbOut > 0 && !orbSmall; bool OrbMoves => OrbLit || orbOut > 0 && !orbSmall || orbOut is > 0 and < 1;
    string OrbLine => orbSaid.Length > 0 ? orbSaid : orbHeard.Length > 0 ? orbHeard : OrbState switch { VoiceState.Thinking => V("Je réfléchis…", "Thinking…"), _ => V("Je t'écoute", "I'm listening") };

    void StepOrb(Scene scene, float dt) {
        bool lit = OrbLit, rest = !lit && OrbRest, big = lit && Stage.Now < orbBig; float k = st.AnimSeconds <= 0 ? 1 : dt / 0.3f; if (lit) orbSmall = false; else if (rest && orbOut <= 0.4f) orbSmall = true;
        orbOut = Math.Clamp(orbOut + (lit || rest && orbSmall ? k : -k * 1.5f), 0, 1); if (!OrbAllowed) orbOut = 0; if (orbOut <= 0) { orbShape = default; orbSmall = false; (orbW, orbH) = (0, 0); if (!lit) orbHeard = orbSaid = ""; if (boardOn) { boardOn = false; Watch(st.Shown); } return; }
        float level = TestOrb?.Level ?? (voiceBox is { } b ? b.Speaking ? b.VoiceLevel : b.MicLevel : 0); orbLevel += (level - orbLevel) * MathF.Min(1, dt * (level > orbLevel ? 22 : 7)); orbTurn = (orbTurn + dt * (OrbState == VoiceState.Thinking ? 1.6f : 0.35f)) % MathF.Tau;
        float z = settings.OrbSize * S, w, h; if (orbSmall) w = h = 46 * S; else if (big) (w, h) = (MathF.Min(620 * z, st.Win.Bounds.Width * 0.9f), MathF.Min(340 * z, st.Win.Bounds.Height * 0.7f));
        else { Wrap(OrbLine, 15 * z, 330 * z); h = MathF.Max(104 * z, (orbText.Lines.Count * 21 + 40) * z); float text = orbText.Lines.Count == 0 ? 0 : orbText.Lines.Max(l => paint.Measure(l, orbText.Size, true)); w = 104 * z + text + 34 * z; }
        float m = st.AnimSeconds <= 0 || orbW <= 0 ? 1 : MathF.Min(1, dt * 12); orbW += (w - orbW) * m; orbH += (h - orbH) * m; orbWide += ((big ? 1 : 0) - orbWide) * m;
        float e = 1 - MathF.Pow(1 - orbOut, 3), W = st.Win.Bounds.Width, H = st.Win.Bounds.Height, sw = orbW * Mix(0.55f, 1, e), sh = orbH * Mix(0.55f, 1, e), floor = (BarUp ? layout.Bar.Y : H) - 14 * S; bool isle = islandShape.W > 0;
        // La mascotte garde sa place : il se pose au-dessus d'elle.
        bool pet = !orbSmall && petHead.Width > 0 && petHead.Y > H * 0.6f && petHead.Right > (W - w) / 2 - 20 * S && petHead.X < (W + w) / 2 + 20 * S; orbLift += ((pet ? 62 * S : 0) - orbLift) * (orbOut < 0.2f ? 1 : MathF.Min(1, dt * 6)); if (panel is null) floor -= orbLift;
        float y = big || settings.OrbPlace == "centre" && !orbSmall ? (H - sh) / 2 : settings.OrbPlace == "haut" && !orbSmall ? 14 * S + (isle && islandShape.Y < H / 2 ? islandShape.Bottom : 0) - (1 - e) * (sh + 20 * S) : (isle && islandShape.Y > H / 2 ? islandShape.Y - 12 * S : panel is not null && !closing ? panelShape.Y - 12 * S : floor) - sh + (1 - e) * 40 * S;
        float x = orbSmall ? layout.Bar.X + 10 * S : (W - sw) / 2; orbShape = new(x, MathF.Max(8 * S, y), sw, sh, MathF.Min(sh / 2, 52 * z)); if (scene.Shapes.Count < 12) scene.Shapes.Add(orbShape); else orbShape = default;
    }
    void Wrap(string s, float size, float width) {
        if (orbText.Text == s && orbText.Size == size) return; var lines = new List<string>(); string now = ""; foreach (var w in s.Split(' ', StringSplitOptions.RemoveEmptyEntries)) { string n = now.Length == 0 ? w : now + " " + w; if (now.Length > 0 && paint.Measure(n, size, true) > width) { lines.Add(now); now = w; } else now = n; }
        if (now.Length > 0) lines.Add(now); if (lines.Count > 7) { lines = lines.Take(7).ToList(); lines[6] = lines[6].TrimEnd('.', ',') + "…"; } orbText = (s, size, lines);
    }

    // --- Dessin --------------------------------------------------------------------------------------
    Color4 OrbTint(bool dark, float a) { var c = Themes.Hue(settings.OrbHue); c = dark ? c.To(new(0, 0, 0), 0.45f) : c.To(new(1, 1, 1), 0.35f); return new(c.R, c.G, c.B, a); }
    static PointF On(PointF c, float r, float a) => new(c.X + MathF.Cos(a) * r, c.Y + MathF.Sin(a) * r);
    readonly PointF[] arc = new PointF[49];
    void Arc(PointF c, float r, float from, float sweep, float width, Color4 color) { int n = Math.Clamp((int)(MathF.Abs(sweep) * 8), 2, 48); for (int i = 0; i <= n; i++) arc[i] = On(c, r, from + sweep * i / n); paint.Path(arc.AsSpan(0, n + 1), width, color); }
    void Ticks(PointF c, float r, int n, float len, float turn, float width, Color4 color, int bold = 0) { for (int i = 0; i < n; i++) { float a = turn + MathF.Tau * i / n, l = bold > 0 && i % bold == 0 ? len * 1.9f : len; paint.Line(On(c, r, a), On(c, r - l, a), width, color); } }
    /// Coeur : un anneau qui respire avec la voix, deux couronnes qui tournent en sens inverse et des graduations.
    void Core(PointF c, float r, bool dark, Color4 ink, float a) {
        var s = OrbState; float v = orbLevel; Color4 tint = OrbTint(dark, a), soft = ink with { A = a * 0.35f }; paint.Glow(c, r * (0.9f + v * 0.35f), r * (0.9f + v * 0.35f), tint with { A = a * (0.16f + 0.3f * v) });
        Ticks(c, r, 48, r * 0.07f, orbTurn * 0.25f, MathF.Max(1, r * 0.018f), soft, 12); Arc(c, r * 0.82f, orbTurn, 1.9f, r * 0.045f, tint); Arc(c, r * 0.82f, orbTurn + MathF.PI, 1.1f, r * 0.045f, tint with { A = a * 0.55f }); Arc(c, r * 0.71f, -orbTurn * 1.7f, 2.6f, r * 0.02f, ink with { A = a * 0.6f });
        // L'onde de la voix, en etoile douce autour du coeur.
        const int N = 40; float inner = r * 0.42f; for (int i = 0; i < N; i++) { float t = MathF.Tau * i / N, w = 0.5f + 0.5f * MathF.Sin(i * 2.4f + orbTurn * 9) * MathF.Cos(i * 0.9f - orbTurn * 5), l = r * (0.02f + 0.2f * v * w); paint.Line(On(c, inner, t), On(c, inner + l, t), MathF.Max(1, r * 0.028f), tint with { A = a * (0.55f + 0.45f * v) }); }
        float dot = r * (0.15f + 0.1f * v) * (s == VoiceState.Thinking ? 0.85f + 0.15f * MathF.Sin(orbTurn * 8) : 1); paint.Fill(new(c.X - dot, c.Y - dot, 2 * dot, 2 * dot), dot, ink with { A = a * 0.95f });
    }
    void Gauge(PointF c, float r, float v, string glyph, string text, string name, bool dark, Color4 ink, float a, float z) {
        const float From = 2.36f, Sweep = 4.71f; v = Math.Clamp(v, 0, 1); Ticks(c, r * 1.16f, 36, r * 0.06f, 0, MathF.Max(1, z), ink with { A = a * 0.22f }); Arc(c, r, From, Sweep, 4 * z, ink with { A = a * 0.18f }); if (v > 0.01f) Arc(c, r, From, Sweep * v, 4 * z, v > 0.9f && name.Length > 0 && name[0] is 'P' or 'M' or 'C' && v > 0.9f ? new(0.95f, 0.4f, 0.32f, a) : OrbTint(dark, a));
        paint.Text(text, new(c.X - r, c.Y - 13 * z, 2 * r, 24 * z), 16 * z, ink with { A = a }, Align.Center, true); paint.Text(glyph, new(c.X - r, c.Y + r * 0.62f, 2 * r, 18 * z), 13 * z, ink with { A = a * 0.8f }, Align.Center, glyph: true); paint.Text(name, new(c.X - r * 1.5f, c.Y + r * 1.2f, 3 * r, 18 * z), 11.5f * z, ink with { A = a * 0.75f }, Align.Center);
    }
    void PaintOrb(bool dark, Color4 ink) {
        if (orbShape.W <= 0) return; var r = Rect(orbShape); float a = Math.Clamp((orbOut - 0.35f) / 0.5f, 0, 1), z = settings.OrbSize * S; Backdrop(orbShape, dark, orbSmall ? 0.7f : 1.1f); if (a <= 0) return;
        if (orbSmall) { var p = new PointF(r.X + r.Width / 2, r.Y + r.Height / 2); bool mute = settings.VoiceMute; Ticks(p, r.Width * 0.4f, 24, 2.5f * S, 0, S, ink with { A = a * 0.4f }); Arc(p, r.Width * 0.3f, 0, MathF.Tau, 2 * S, mute ? ink with { A = a * 0.3f } : OrbTint(dark, a)); paint.Text(mute ? "\uEC54" : "\uE720", r, 13 * S, ink with { A = a }, Align.Center, glyph: true); return; }
        paint.Clip(r); if (orbWide > 0.5f) Board(r, dark, ink, a * (orbWide - 0.5f) * 2, z); else Line_(r, dark, ink, a * (1 - orbWide * 2), z); paint.Unclip();
    }
    void Line_(RectangleF r, bool dark, Color4 ink, float a, float z) {
        var c = new PointF(r.X + 52 * z, r.Y + r.Height / 2); Core(c, 40 * z, dark, ink, a); Wrap(OrbLine, 15 * z, 330 * z); float line = 21 * z, y = r.Y + (r.Height - orbText.Lines.Count * line) / 2; bool said = orbSaid.Length > 0;
        foreach (var l in orbText.Lines) { paint.Text(l, new(r.X + 106 * z, y, MathF.Max(1, r.Right - r.X - 116 * z), line), 15 * z, ink with { A = a * (said || orbHeard.Length == 0 ? 1 : 0.75f) }, Align.Left, true); y += line; }
    }
    /// Tableau de bord : l'heure au centre, l'etat du PC autour.
    void Board(RectangleF r, bool dark, Color4 ink, float a, float z) {
        var c = new PointF(r.X + r.Width / 2, r.Y + r.Height * 0.43f); float R = MathF.Min(r.Height * 0.36f, r.Width * 0.2f); var tint = OrbTint(dark, a); var now = DateTime.Now;
        Ticks(c, R, 60, R * 0.045f, -MathF.PI / 2, MathF.Max(1, z), ink with { A = a * 0.35f }, 5); Arc(c, R * 0.88f, -MathF.PI / 2, MathF.Tau * Math.Max(0.004f, (now.Second + now.Millisecond / 1000f) / 60), 3.5f * z, tint); Arc(c, R * 0.79f, orbTurn, 1.7f, 2 * z, ink with { A = a * 0.5f }); Arc(c, R * 0.79f, orbTurn + MathF.PI, 1.7f, 2 * z, ink with { A = a * 0.5f }); paint.Glow(c, R * (0.8f + orbLevel * 0.3f), R * (0.8f + orbLevel * 0.3f), tint with { A = a * (0.12f + 0.25f * orbLevel) });
        paint.Text(now.ToString("HH:mm"), new(c.X - R, c.Y - 24 * z, 2 * R, 40 * z), 32 * z, ink with { A = a }, Align.Center, true); paint.Text(now.ToString("ddd d MMM", L.Culture), new(c.X - R, c.Y + 16 * z, 2 * R, 20 * z), 12.5f * z, ink with { A = a * 0.8f }, Align.Center);
        if (settings.OrbGauges) {
            float g = 36 * z, x1 = r.X + r.Width * 0.13f, x2 = r.Right - r.Width * 0.13f, y1 = r.Y + r.Height * 0.21f, y2 = r.Y + r.Height * 0.61f; var s = sys.Now; bool bat = hasBattery || s.HasBattery;
            Gauge(new(x1, y1), g, widgets.Cpu / 100f, "\uE950", $"{widgets.Cpu}", V("Processeur", "CPU"), dark, ink, a, z); Gauge(new(x1, y2), g, widgets.Memory / 100f, "\uE964", $"{widgets.Memory}", V("Mémoire", "Memory"), dark, ink, a, z); Gauge(new(x2, y1), g, s.Muted ? 0 : s.Volume, "\uE767", $"{MathF.Round(s.Volume * 100)}", V("Son", "Sound"), dark, ink, a, z);
            if (bat) Gauge(new(x2, y2), g, batteryLevel / 100f, "\uE83F", $"{batteryLevel}", V("Batterie", "Battery"), dark, ink, a, z);
        }
        var line = OrbLine; float size = 13.5f * z; if (paint.Measure(line, size, true) > r.Width * 0.82f) size *= 0.85f; paint.Text(line, new(r.X + r.Width * 0.08f, r.Bottom - 44 * z, r.Width * 0.84f, 26 * z), size, ink with { A = a }, Align.Center, true);
    }
    // --- Souris : un clic le fait ecouter, ou se taire s'il parle ; clic droit, ses reglages -------------------
    bool OrbDown(PointF p) { if (orbShape.W <= 0 || !Rect(orbShape).Contains(p)) return false; orbPress = true; Native.SetCapture(st.Win.Handle); return true; }
    bool OrbUp(PointF p) { if (!orbPress) return false; orbPress = false; Native.ReleaseCapture(); if (!Rect(orbShape).Contains(p)) return true; if (settings.VoiceMute) { settings.VoiceMute = false; dirtySettings = true; Tell(V("Je t'écoute de nouveau", "I'm listening again")); } else if (OrbState == VoiceState.Speaking || Stage.Now < orbBig) { voiceBox?.Hush(); voiceBox?.Close(); orbUntil = orbBig = 0; } else CallVoice(); return true; }
    bool OrbRight(PointF p) { if (orbShape.W <= 0 || !Rect(orbShape).Contains(p)) return false; orbUntil = 0; OpenVoice(); return true; }
    List<Row> OrbRows() {
        void See() { orbSaid = V("Voilà à quoi je ressemble.", "This is how I look."); OrbStay(4); }
        return [new() { Header = true, Text = V("Apparence", "Appearance") }, new() { Cells = OrbPlaces.Select(p => new Cell(L.T(p.Name), () => { settings.OrbPlace = p.Id; SaveVoice(); See(); panel?.Update(); }, settings.OrbPlace == p.Id)).ToList() },
            new() { Glyph = "\uE740", Text = L.T("Taille") }, Bar("", 0.7f, 1.8f, 0.05f, () => settings.OrbSize, v => { settings.OrbSize = v; See(); }), new() { Glyph = "\uE790", Text = V("Couleur", "Color") }, Bar("", 0, 1, 0.01f, () => settings.OrbHue, v => { settings.OrbHue = v; See(); }, () => ""),
            VToggle(V("Bouton au-dessus de la barre", "Button above the bar"), "\uE720", () => settings.OrbAlways, v => settings.OrbAlways = v), VToggle(V("Jauges du tableau de bord", "Dashboard gauges"), "\uE9D9", () => settings.OrbGauges, v => settings.OrbGauges = v), new() { Glyph = "\uE9D9", Text = V("Voir le tableau de bord", "Show the dashboard"), Click = () => { ClosePanel(); Do(new("tableau")); } }];
    }
}
