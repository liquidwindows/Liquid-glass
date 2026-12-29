using LiquidWindows.Core;
using LiquidWindows.Glass;
using LiquidWindows.Ui;
using Ink = LiquidWindows.Ui.Ink;

namespace LiquidWindows.Cine;

/// Souris, clavier et deplacement des elements.
sealed partial class CinemaScreen {
    enum Grab { None, Seek, Slider, Block } Grab drag; PointF mouse = new(-1, -1), grabAt; float seek; Block? held; bool editing; double clickAt; bool moved;
    public bool Editing => editing; public (string Page, bool On) Menu => (page, menu); public float LyricsShown => lyricIn;
    void Touch() { link.Changed(); }
    // --- Ecran de veille ------------------------------------------------------
    /// Volume, morceau et lecture : 0xAD a 0xB3.
    static bool SoundKey(int k) => k is >= 0xAD and <= 0xB3;
    /// Pour les essais : derniere action, place de la souris et touche de son.
    public Func<(uint Tick, int X, int Y, bool Media)>? TestInput; SaverWatch? watch; KeyWatch? keys; double soundAt = -9, silentAt, frontAt;
    void StepSaver() {
        if (!Saver || stop) return; if (Playing) silentAt = now; else if (now - silentAt > 20 && !c.SaverAlone) { stop = true; return; } // plus de musique : l'ecran peut s'eteindre
        uint tick; int x, y; bool media; if (TestInput is { } t) (tick, x, y, media) = t(); else if (hidden) return;
        else { for (int k = 0xAD; k <= 0xB3; k++) if (Native.GetAsyncKeyState(k) != 0) soundAt = now; media = now - soundAt < 0.6; tick = Native.LastInput(); Native.GetCursorPos(out var p); (x, y) = (p.X, p.Y); }
        if (now - frontAt > 1) { frontAt = now; win.Take(); }
        if (Reach) { if (keys is null) keys = new(tick); else if (keys.Wakes(tick, now, media || !hidden && Native.GetForegroundWindow() == win.Handle)) stop = true; return; } // avec le clavier, les touches arrivent par OnMessage
        if (watch is null) watch = new(tick, x, y); else if (watch.Wakes(tick, x, y, media)) stop = true;
    }
    nint? OnMessage(uint m, nint w, nint l) {
        var p = new PointF((short)(l & 0xFFFF), (short)(l >> 16 & 0xFFFF));
        // Ecran de veille : un clic, la molette ou une touche le ferme. Les mouvements sont suivis par StepSaver.
        if (Reach && NoteMessage(m, w, p) is { } done) return done;
        if (Saver) switch (m) { case 0x20: Native.SetCursor(0); return 1; case 0x200: return 0; case 0x201 or 0x202 or 0x204 or 0x205 or 0x207 or 0x208 or 0x20A: stop = true; return 0; case 0x100 or 0x104: if (!SoundKey((int)w)) stop = true; return SoundKey((int)w) ? null : 0; }
        switch (m) {
            case 0x20: Native.SetCursor(idle < 0.05f && c.HideIdle && !menu ? 0 : Native.LoadCursorW(0, editing && drag == Grab.Block ? 32646 : 32512)); return 1;
            case 0x200: if (MathF.Abs(p.X - mouse.X) + MathF.Abs(p.Y - mouse.Y) > 1) lastMove = now; mouse = p; Move(p); return 0;
            case 0x201: lastMove = now; mouse = p; Native.SetCapture(win.Handle); Down(p); return 0;
            case 0x202: Up(p); if (drag == Grab.None) Native.ReleaseCapture(); return 0;
            case 0x205: lastMove = now; if (!menu) OpenMenu("menu"); else menu = false; return 0;
            case 0x20A: lastMove = now; Wheel((short)(w >> 16) / 120f); return 0;
            case 0x215: if (l != win.Handle) { drag = Grab.None; held = null; } return 0;
            case 0x100: Key((int)w); return 0;
            case 0x10: stop = true; return 0;
            case 0x7E: stop = true; return 0; // resolution changee : la taille n'est plus la bonne
            case 0x14: return 1;
        }
        return null;
    }
    void Key(int k) {
        lastMove = now; switch (k) { case 27: if (editing) EndEdit(); else if (menu) menu = false; else stop = true; break; case 32: link.Media.Toggle(); break; case 37: link.Media.Previous(); break; case 39: link.Media.Next(); break; case 38: link.Volume(0.04f); break; case 40: link.Volume(-0.04f); break; case 0x7A: stop = true; break; }
    }
    Block? BlockAt(PointF p) { Block? best = null; float area = float.MaxValue; foreach (var b in c.All) if (Movable(b) && Box(b) is var r && r.Contains(p) && r.Width * r.Height < area) { best = b; area = r.Width * r.Height; } return best; }
    void Down(PointF p) {
        moved = false; if (menu && MenuBox.Contains(p)) { MenuDown(p); return; } if (editing) { if (!DoneBox.Contains(p) && BlockAt(p) is { } b) { held = b; drag = Grab.Block; grabAt = new(p.X - b.X * W, p.Y - b.Y * H); } return; }
        if (idle > 0.3f && c.Controls.On && track is { CanSeek: true, Duration: > 0 } && RectangleF.Inflate(SeekBar, 4, 4).Contains(p)) { drag = Grab.Seek; Move(p); }
    }
    void Move(PointF p) {
        switch (drag) {
            case Grab.Seek: var s = SeekBar; seek = Math.Clamp((p.X - s.X) / s.Width, 0, 1); break;
            case Grab.Slider: MenuDrag(p); break;
            case Grab.Block when held is { } b: (b.X, b.Y) = c.Snap(b, (p.X - grabAt.X) / W, (p.Y - grabAt.Y) / H); if (!moved) { moved = true; if (b != c.Notes) c.Layout = "perso"; } break;
        }
    }
    void Up(PointF p) {
        var was = drag; drag = Grab.None; if (was == Grab.Seek) { if (track is { } t) link.Media.Seek(seek * t.Duration); return; } if (was == Grab.Slider) { Touch(); return; } if (was == Grab.Block) { held = null; if (moved) Touch(); return; }
        if (menu && MenuBox.Contains(p)) { MenuUp(p); return; } if (editing) { if (DoneBox.Contains(p)) EndEdit(); return; }
        if (idle > 0.3f) {
            if (Corner(1).Contains(p)) { stop = true; return; } if (Corner(0).Contains(p)) { if (menu) menu = false; else OpenMenu("menu"); return; }
            if (c.Controls.On && track is { } t) for (int i = 0; i < 5; i++) if (Button(i).Contains(p)) { switch (i) { case 0 when t.CanShuffle: link.Media.Shuffle(!t.Shuffle); break; case 1: link.Media.Previous(); break; case 2: link.Media.Toggle(); break; case 3: link.Media.Next(); break; case 4 when t.CanRepeat: link.Media.SetRepeat((t.Repeat + 2) % 3); break; } return; }
        }
        if (menu) { menu = false; return; }
        if (c.SeekLine && track is { CanSeek: true } && sheet is { } sh) foreach (var (box, i) in lineBoxes) if (box.Contains(p) && i != line) { link.Media.Seek(Math.Max(0, sh[i].At - all.LyricShift)); return; }
        if (c.Cover.On && CoverBox.Contains(p)) { link.Media.Toggle(); return; } if (now - clickAt < 0.4) stop = true; clickAt = now;
    }
    void Wheel(float n) {
        if (menu && MenuBox.Contains(mouse)) { menuScroll -= n * 60; return; }
        if (editing) { if (BlockAt(mouse) is { } b) { b.Size = Math.Clamp(MathF.Round((b.Size + n * 0.05f) * 20) / 20, Block.Min, Block.Max); if (b != c.Notes) c.Layout = "perso"; Touch(); } return; } link.Volume(n * 0.04f);
    }
    void StartEdit() { editing = true; menu = false; } void EndEdit() { editing = false; held = null; drag = Grab.None; Touch(); }
    string NameOf(Block b) => L.T(ReferenceEquals(b, c.Cover) ? "Pochette" : ReferenceEquals(b, c.Info) ? "Titre et artiste" : ReferenceEquals(b, c.Lyrics) ? "Paroles" : ReferenceEquals(b, c.Controls) ? "Commandes" : ReferenceEquals(b, c.Bars) ? "Égaliseur" : ReferenceEquals(b, c.Notes) ? "Notifications" : "Horloge");
    void PaintEdit() {
        var over = held ?? BlockAt(mouse); if (held is { } h) { if (h.X == 0.5f) paint.Fill(new(W / 2 - 1, 0, 2, H), 0, C(Accent, 0.8f)); if (h.Y == 0.5f) paint.Fill(new(0, H / 2 - 1, W, 2), 0, C(Accent, 0.8f)); }
        foreach (var b in c.All) if (Movable(b)) {
            var r = Box(b); bool on = ReferenceEquals(b, over); paint.Fill(r, 14 * D, White(on ? 0.12f : 0.04f)); paint.Outline(r, 14 * D, (on ? 2.5f : 1.5f) * D, White(on ? 0.95f : 0.45f)); var tag = new RectangleF(r.X, r.Y > 30 * D ? r.Y - 28 * D : r.Y + 6 * D, 190 * D, 24 * D); string s = on ? $"{NameOf(b)}  {L.Percent(b.Size * 100)}" : NameOf(b); tag.Width = paint.Measure(s, 13 * D, true) + 18 * D; paint.Fill(tag, 12 * D, new(0, 0, 0, 0.6f)); paint.Text(s, tag, 13 * D, White(1), Align.Center, true);
        }
        paint.Text(L.T("Terminé"), DoneBox, 16 * D, White(1), Align.Center, true); string hint = L.T("Glisse pour déplacer, molette pour la taille"); var hr = Around(new(W / 2, DoneBox.Bottom + 24 * D), paint.Measure(hint, 13.5f * D) + 28 * D, 28 * D); paint.Fill(hr, 14 * D, new(0, 0, 0, 0.5f)); paint.Text(hint, hr, 13.5f * D, White(0.95f), Align.Center);
    }
}
