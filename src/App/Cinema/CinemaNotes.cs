using LiquidWindows.Core;
using LiquidWindows.Glass;
using LiquidWindows.Shell;
using LiquidWindows.Ui;
using Vortice.Direct2D1;
using Ink = LiquidWindows.Ui.Ink;

namespace LiquidWindows.Cine;

/// Ecran de veille : l'heure quand rien ne joue, et la bulle des notifications qui s'ouvre d'un clic. Une seule bulle, la liste est a plat dedans.
sealed partial class CinemaScreen {
    const float NoteHead = 52, NoteOpen = 470; readonly record struct NoteLine(AwayGroup Group, AwayItem? Item, float Height, string Text, string Side);
    AwayView notes = AwayView.Empty; bool noteOpen, notePress, noteFirst = true, noteText, wasEditing; bool arrow; uint shield; double noteAt = -9; float noteIn, noteOut, noteScroll, noteWidth, restIn; List<NoteLine> noteLines = []; readonly Dictionary<string, ID2D1Bitmap?> noteIcons = new(StringComparer.OrdinalIgnoreCase);
    /// La bulle peut servir : la souris bouge sans fermer l'ecran.
    bool Reach => Saver && c.Notes.On && all.Notices;
    public bool NotesOpen => noteOpen; public int NotesCount => notes.Count; public bool AtRest => restIn > 0.5f; public IReadOnlyList<string> NoteTexts => noteLines.Select(l => l.Text).ToList();
    bool NotesShown => noteOut > 0.01f; float NoteK => D * c.Notes.Size;
    /// Rien ne bouge vraiment : inutile de dessiner a pleine vitesse.
    bool Resting => restIn >= 1 && noteIn is 0 or 1 && noteOut is 0 or 1 && now - lastMove > 3 && fade >= 1 && !stop && !Bench && !Instant;
    /// La bulle ne se deplace que si elle sert.
    bool Movable(Block b) => b.On && (b != c.Notes || c.Saver && all.Notices);
    public void Arrange() => Post(StartEdit);

    void StepNotes(float dt) {
        if (noteFirst) { noteFirst = false; restIn = Saver && c.SaverAlone && !Playing ? 1 : 0; }
        bool rest = Saver && c.SaverAlone && !Playing && (restIn > 0.5f || now - silentAt > 2); restIn = Math.Clamp(restIn + (rest ? dt : -dt) / (Instant ? 0.001f : 0.7f), 0, 1);
        if (arrow && now - lastMove >= 3) { arrow = false; Native.SetCursor(0); } // Windows ne redemande rien quand la souris ne bouge plus
        uint hide = Saver && c.SaverText && !all.Record && Environment.GetEnvironmentVariable("GLASS_NO_EXCLUDE") is null ? 0x11u : 0; if (hide != shield) { shield = hide; Native.SetWindowDisplayAffinity(win.Handle, hide); } // messages lisibles : absents des captures, comme la barre
        if (!Reach && !editing && !NotesShown) return; bool text = c.SaverText && !all.Record; var v = editing ? Sample : Reach ? link.Away() : AwayView.Empty;
        if (v.Count > 0 && (!ReferenceEquals(v, notes) || text != noteText || editing != wasEditing)) { notes = v; noteText = text; wasEditing = editing; noteLines = Lines(v, text); foreach (var g in v.Groups) NoteIcon(g.App); }
        bool show = v.Count > 0 && (editing && Movable(c.Notes) || Reach); if (!show || editing) noteOpen = false; float Go(float a, bool to, float s) => Math.Clamp(a + (to ? dt : -dt) / (Instant ? 0.001f : s), 0, 1);
        noteOut = Go(noteOut, show, 0.35f); noteIn = Go(noteIn, noteOpen, 0.42f); if (!noteOpen && noteIn <= 0) noteScroll = 0; noteWidth = paint.Measure(NoteTitle, 15 * NoteK, true) + 92 * NoteK; noteScroll = Math.Clamp(noteScroll, 0, MathF.Max(0, NoteAll - NoteRoom));
    }
    static AwayView Sample { get; } = new([new("", "", [], 3)], 3);
    string NoteTitle => NoticeLine.Count(notes.Count);
    static List<NoteLine> Lines(AwayView v, bool text) {
        var l = new List<NoteLine>(); foreach (var g in v.Groups) { l.Add(new(g, null, 42, NoticeLine.App(g.Name), text || g.Items.Count == 0 ? "" : NoticeLine.New(g.Total))); if (text) foreach (var i in g.Items) l.Add(new(g, i, 32, NoticeLine.Of(i.Note), i.At.ToShortTimeString())); } return l;
    }
    void NoteIcon(string app) {
        if (app.Length == 0 || !noteIcons.TryAdd(app, null)) return; const int px = 96;
        var t = new Thread(() => { try { if (ShellItems.Icon(@"shell:AppsFolder\" + app, px) is { } d) Post(() => { if (noteIcons.TryGetValue(app, out var old) && old is null) noteIcons[app] = paint.Bitmap(d, px); }); } catch (Exception e) { Console.Error.WriteLine($"icone : {e.Message}"); } }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start();
    }

    // --- Places -----------------------------------------------------------------------
    bool NoteUp => c.Notes.Y >= 0.5f; float NoteAll => (noteLines.Sum(l => l.Height) + 14) * NoteK;
    /// Bulle fermee, a sa place.
    RectangleF NoteRest { get { float k = NoteK, w = MathF.Max(noteWidth, 210 * k), h = NoteHead * k, m = 8 * D; return new(Math.Clamp(c.Notes.X * W - w / 2, m, MathF.Max(m, W - w - m)), Math.Clamp(c.Notes.Y * H - h / 2, m, MathF.Max(m, H - h - m)), w, h); } }
    /// Place pour la liste : l'heure garde le quart de l'ecran, en face. Trop pres du milieu, la bulle deborde aussi de l'autre cote.
    float NoteRoom { get { var r = NoteRest; float side = NoteUp ? r.Y - H * 0.25f : H * 0.75f - r.Bottom; return MathF.Max(60 * NoteK, MathF.Max(side, MathF.Min(H * 0.5f, H * 0.75f - 8 * D - r.Height))); } }
    static float Soft(float t) => 1 - MathF.Pow(1 - t, 3);
    public RectangleF NoteBox {
        get {
            var r = NoteRest; float e = Soft(noteIn), w = Mix(r.Width, MathF.Min(W - 16 * D, MathF.Max(r.Width, NoteOpen * NoteK)), e), more = MathF.Min(NoteAll, NoteRoom) * e, slide = (1 - Soft(noteOut)) * (NoteUp ? H - r.Y + 4 * D : -(r.Bottom + 4 * D));
            return new(Math.Clamp(r.X + r.Width / 2 - w / 2, 8 * D, MathF.Max(8 * D, W - w - 8 * D)), (NoteUp ? MathF.Max(MathF.Min(r.Y, H * 0.25f), r.Y - more) : MathF.Min(r.Y, MathF.Max(8 * D, H * 0.75f - r.Height - more))) + slide, w, r.Height + more);
        }
    }
    IEnumerable<(NoteLine Line, RectangleF R)> NoteRows() { var b = NoteBox; float k = NoteK, y = b.Y + NoteHead * k - noteScroll; foreach (var l in noteLines) { yield return (l, new(b.X + 10 * k, y, b.Width - 20 * k, l.Height * k)); y += l.Height * k; } }
    public PointF NotePoint(int i) { var r = NoteRows().ElementAt(i).R; return new(r.X + r.Width / 2, r.Y + r.Height / 2); }

    // --- Souris et clavier ---------------------------------------------------------------
    nint? NoteMessage(uint m, nint w, PointF p) {
        switch (m) {
            case 0x20: arrow = now - lastMove < 3; Native.SetCursor(arrow ? Native.LoadCursorW(0, 32512) : 0); return 1;
            case 0x200: if (mouse.X >= 0 && MathF.Abs(p.X - mouse.X) + MathF.Abs(p.Y - mouse.Y) > 0.5f) { lastMove = now; keys?.Mouse(now); } mouse = p; return 0;
            case 0x201: lastMove = now; keys?.Mouse(now); mouse = p; notePress = true; return 0;
            case 0x202: keys?.Mouse(now); mouse = p; if (notePress) { notePress = false; NoteClick(p); } return 0;
            case 0x204 or 0x205 or 0x207 or 0x208: lastMove = now; keys?.Mouse(now); return 0;
            case 0x20A: lastMove = now; keys?.Mouse(now); if (noteOpen) noteScroll -= (short)(w >> 16) / 120f * 72 * NoteK; return 0;
            case 0x100 or 0x104: if (SoundKey((int)w)) return null; if ((int)w == 27 && noteOpen) noteOpen = false; else stop = true; return 0;
        }
        return null;
    }
    void NoteClick(PointF p) {
        if (stop) return; // deja en train de se fermer
        if (!NotesShown || !NoteBox.Contains(p)) { if (noteOpen) noteOpen = false; else stop = true; return; }
        if (!noteOpen) { noteOpen = true; noteAt = now; return; } if (!Instant && now - noteAt < 0.5) return; // double-clic sur la bulle
        if (p.Y < NoteBox.Y + NoteHead * NoteK) { noteOpen = false; return; }
        foreach (var (l, r) in NoteRows()) if (r.Contains(p)) { link.OpenNote(l.Group.App, l.Group.Ids.ToList()); stop = true; return; }
    }

    // --- Dessin ------------------------------------------------------------------------------
    static readonly Rgb Night = new(0.071f, 0.086f, 0.227f), Deep = new(0.122f, 0.149f, 0.376f), Blue = new(0.169f, 0.294f, 1), Coral = new(1, 0.29f, 0.212f);
    /// Grands ronds unis qui glissent tres lentement : le verre a quelque chose a deformer, et rien ne reste fixe sur l'ecran.
    void PaintRest() {
        if (restIn <= 0) return; var r = new RectangleF(0, 0, W, H); if (c.Back == "noir") { paint.Fill(r, 0, new(0, 0, 0, restIn)); return; }
        float t = c.BackMove && !Instant ? (float)(now % 100000) : 0; paint.Fill(r, 0, C(Night, restIn)); void Disc(Rgb q, float x, float y, float s, float a) { float d = 2 * s * H; paint.Fill(Around(new((x + 0.03f * MathF.Sin(t * 0.021f + a)) * W, (y + 0.04f * MathF.Cos(t * 0.017f + a)) * H), d, d), d / 2, C(q, restIn)); }
        Disc(Deep, 0.82f, 0.22f, 0.3f, 1); Disc(Blue, 0.22f, 0.86f, 0.4f, 0); Disc(Coral, 0.77f, 0.88f, 0.23f, 2);
    }
    void PaintRestClock() {
        float e = Soft(noteIn) * (NotesShown ? 1 : 0), size = Mix(190, 92, e) * MathF.Min(W, H) / 1080, u = MathF.Min(W, H) / 1080, y = c.Notes.On && c.Notes.Y is > 0.2f and < 0.66f ? NoteUp ? 0.16f : 0.84f : 0.42f; y = Mix(y, NoteUp ? 0.12f : 0.88f, e) * H; float drift = c.BackMove && !Instant ? 8 * u * MathF.Sin((float)(now % 100000) * 0.019f) : 0; var d = DateTime.Now; float o = Math.Clamp(2 * restIn - 1, 0, 1);
        paint.Text(d.ToShortTimeString(), new(drift, y - size * 0.72f, W, size * 1.2f), size, White(o), Align.Center, true); paint.Text(L.Day(d), new(drift, y + size * 0.5f, W, 40 * u), Mix(28, 20, e) * u, White(0.86f * o), Align.Center);
    }
    void PaintNotes() {
        if (!NotesShown) return; var b = NoteBox; float k = NoteK, a = Soft(noteOut), e = Soft(noteIn), x = b.X + 18 * k; paint.Fill(b, MathF.Min(26 * k, b.Height / 2), new(0.03f, 0.04f, 0.06f, 0.5f * a)); var head = new RectangleF(b.X, b.Y, b.Width, NoteHead * k);
        paint.Text("\uEA8F", new(x, head.Y, 26 * k, head.Height), 18 * k, White(a), Align.Center, glyph: true); paint.Text(NoteTitle, new(x + 38 * k, head.Y, b.Width - 92 * k, head.Height), 15 * k, White(a), Align.Left, true); paint.Text(noteOpen == NoteUp ? "\uE70D" : "\uE70E", new(b.Right - 42 * k, head.Y, 26 * k, head.Height), 12 * k, White(0.8f * a), Align.Center, glyph: true);
        if (noteIn <= 0.01f) return; paint.Clip(new(b.X, head.Bottom, b.Width, MathF.Max(0, b.Bottom - head.Bottom - 6 * k)));
        foreach (var (l, r) in NoteRows()) {
            if (r.Bottom < head.Bottom || r.Top > b.Bottom) continue; bool over = noteOpen && now - lastMove < 3 && r.Contains(mouse) && mouse.Y > head.Bottom; if (over) paint.Fill(r, 10 * k, White(0.12f * e)); float side = l.Side.Length == 0 ? 0 : paint.Measure(l.Side, 12.5f * k) + 12 * k, i = 24 * k;
            if (l.Item is null) { if (noteIcons.TryGetValue(l.Group.App, out var icon) && icon is not null) paint.Image(icon, new(r.X + 8 * k, r.Y + (r.Height - i) / 2, i, i), e); else paint.Text("\uEA8F", new(r.X + 8 * k, r.Y, i, r.Height), 15 * k, White(e), Align.Center, glyph: true); }
            paint.Text(l.Text, new(r.X + 46 * k, r.Y, MathF.Max(1, r.Width - 56 * k - side), r.Height), 14 * k, White((l.Item is null ? 1 : 0.92f) * e), Align.Left, l.Item is null); if (side > 0) paint.Text(l.Side, new(r.Right - side - 8 * k, r.Y, side, r.Height), 12.5f * k, White(0.76f * e), Align.Right);
        }
        paint.Unclip();
    }
}
