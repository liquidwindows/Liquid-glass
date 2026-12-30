using LiquidWindows.Core;
using LiquidWindows.Glass;
using LiquidWindows.Ui;
using Ink = LiquidWindows.Ui.Ink;

namespace LiquidWindows.Cine;

/// Menu de personnalisation, a droite de l'ecran : chaque changement se voit tout de suite derriere.
sealed partial class CinemaScreen {
    bool menu; string page = "menu"; float menuIn, menuScroll; int slider = -1; List<Row> rows = []; double rowsAt;
    public const float MenuWidth = 380; public static readonly string[] Pages = ["menu", "place", "elements", "pochette", "fond", "textes", "paroles", "effets", "veille", "partage"];
    RectangleF MenuBox { get { float w = MenuWidth * D, m = 16 * D, e = menuIn * menuIn * (3 - 2 * menuIn), h = MathF.Min(H - 2 * m, rows.Sum(r => r.Height) * D + 24 * D); return new(W - (w + m) * e, m, w, h); } }
    void OpenMenu(string id) { page = id; menu = true; menuScroll = 0; slider = -1; rows = Build(id); rowsAt = now; }
    void StepMenu(float dt) {
        menuIn = Math.Clamp(menuIn + (menu ? dt : -dt) / (Instant ? 0.001f : 0.24f), 0, 1); if (menu && drag != Grab.Slider && now - rowsAt > 0.2) { rowsAt = now; rows = Build(page); } menuScroll = Math.Clamp(menuScroll, 0, MathF.Max(0, rows.Sum(r => r.Height) - (MenuBox.Height / D - 24)));
    }
    IEnumerable<(int I, Row Row, RectangleF R)> RowBoxes() { var m = MenuBox; float y = m.Y + (12 - menuScroll) * D; for (int i = 0; i < rows.Count; i++) { yield return (i, rows[i], new(m.X + 10 * D, y, m.Width - 20 * D, rows[i].Height * D)); y += rows[i].Height * D; } }
    RectangleF MenuTrack(RectangleF r) => new(r.X + 46 * D, r.Y, r.Width - 108 * D, r.Height);
    int RowAt(PointF p) { var m = MenuBox; if (!RectangleF.Inflate(m, 0, -10 * D).Contains(p)) return -1; foreach (var (i, _, r) in RowBoxes()) if (r.Contains(p)) return i; return -1; }
    void MenuDown(PointF p) { int i = RowAt(p); if (i < 0 || rows[i].Get is null) return; slider = i; drag = Grab.Slider; MenuDrag(p); }
    void MenuDrag(PointF p) { if (slider < 0 || slider >= rows.Count) return; var t = MenuTrack(RowBoxes().First(x => x.I == slider).R); rows[slider].Set?.Invoke(Math.Clamp((p.X - t.X) / t.Width, 0, 1)); }
    void MenuUp(PointF p) { int i = RowAt(p); if (i < 0 || rows[i].Get is not null) return; rows[i].Click?.Invoke(); if (menu) rows = Build(page); }
    public PointF RowPoint(string text, float fx = 0.5f, int plus = 0) { int k = rows.FindIndex(r => r.Text == text); if (k < 0) return default; var r = RowBoxes().First(x => x.I == k + plus).R; if (rows[k + plus].Get is not null) r = MenuTrack(r); return new(r.X + r.Width * fx, r.Y + r.Height / 2); }
    public void Show(string id) { OpenMenu(id); menuIn = 1; } public IReadOnlyList<Row> Rows => rows;
    /// Textes coupes, avec les memes mesures que PaintMenu.
    public IEnumerable<string> TooLong() { float w = (MenuWidth - 20) * D; foreach (var r in rows) { if (r.Get is not null) continue; float d = r.Detail is null ? 0 : paint.Measure(r.Detail, 12.5f * D) + 12 * D; if (paint.Measure(r.Text, (r.Header ? 19 : 14) * D, r.Header || r.Selected) > w - (r.Header && page == "menu" ? 12 : 46) * D - d - 8 * D) yield return page + " : " + r.Text; } }
    void PaintMenu() {
        if (menuIn < 0.01f) return; var m = MenuBox; paint.Fill(m, 28 * D, new(0.03f, 0.04f, 0.06f, 0.42f)); paint.Clip(RectangleF.Inflate(m, -4 * D, -10 * D)); int over = drag == Grab.None ? RowAt(mouse) : slider;
        foreach (var (i, row, r) in RowBoxes()) {
            if (r.Bottom < m.Top || r.Top > m.Bottom) continue; if (i == over && (row.Click is not null || row.Get is not null)) paint.Fill(r, 12 * D, White(0.12f)); var left = new RectangleF(r.X, r.Y, 42 * D, r.Height); if (row.Glyph is { Length: > 0 }) paint.Text(row.Glyph, left, 16 * D, White(1), Align.Center, glyph: true);
            if (row.Get is { } get) { var t = MenuTrack(r); float h = 6 * D, v = Math.Clamp(get(), 0, 1), y = r.Y + (r.Height - h) / 2, k = 16 * D; paint.Fill(new(t.X, y, t.Width, h), h / 2, White(0.25f)); paint.Fill(new(t.X, y, t.Width * v, h), h / 2, White(1)); paint.Fill(new(t.X + t.Width * v - k / 2, r.Y + (r.Height - k) / 2, k, k), k / 2, White(1)); paint.Text(row.Value?.Invoke() ?? "", new(t.Right + 8 * D, r.Y, 50 * D, r.Height), 12.5f * D, White(0.82f), Align.Center); continue; }
            float tx = (row.Header && page == "menu" ? 12 : 46) * D, dw = row.Detail is null ? 0 : paint.Measure(row.Detail, 12.5f * D) + 12 * D; paint.Text(row.Text, new(r.X + tx, r.Y, r.Width - tx - dw - 8 * D, r.Height), (row.Header ? 19 : 14) * D, White(1), Align.Left, row.Header || row.Selected); if (row.Detail is not null) paint.Text(row.Detail, new(r.Right - dw - 8 * D, r.Y, dw, r.Height), 12.5f * D, White(0.82f), Align.Right);
        }
        paint.Unclip();
    }

    // --- Pages --------------------------------------------------------------------------
    static readonly (string Id, string Name, string Glyph)[] LayoutNames = [("cote", "Paroles à côté", "\uE8A1"), ("centre", "Tout au centre", "\uE8E3"), ("paroles", "Paroles en grand", "\uED1E"), ("pochette", "Pochette en grand", "\uE91B")],
        ShapeNames = [("arrondie", "Coins arrondis", "\uE739"), ("carree", "Carrée", "\uE71A"), ("ronde", "Ronde", "\uE93C")], BackNames = [("pochette", "Pochette floue", "\uE7B3"), ("degrade", "Dégradé de couleurs", "\uE790"), ("couleur", "Couleur unie", "\uE771"), ("noir", "Noir", "\uE708")],
        FontNames = [("moderne", "Moderne", "\uE8D2"), ("elegante", "Élégante", "\uE8D2"), ("machine", "Machine à écrire", "\uE8D2"), ("manuscrite", "Manuscrite", "\uE8D2"), ("epaisse", "Épaisse", "\uE8D2")];
    static string Name((string Id, string Name, string Glyph)[] all, string id) => all.FirstOrDefault(x => x.Id == id).Name is { } n ? L.T(n) : L.T("Perso");
    Row Head(string t) => page == "menu" ? new() { Header = true, Text = t } : new() { Header = true, Text = t, Glyph = "\uE72B", Click = () => OpenMenu("menu") };
    Row Yes(string t, string g, Func<bool> get, Action<bool> set) => new() { Text = L.T(t), Glyph = g, Detail = get() ? L.T("Oui") : L.T("Non"), Click = () => { set(!get()); Touch(); } };
    Row Go(string t, string g, string id, string? detail = null) => new() { Text = L.T(t), Glyph = g, Detail = detail, Click = () => OpenMenu(id) };
    Row Pick((string Id, string Name, string Glyph) k, bool now, Action a) => new() { Text = L.T(k.Name), Glyph = k.Glyph, Selected = now, Detail = now ? L.T("Choisi") : null, Click = () => { a(); Touch(); } };
    Row Label(string t, string g) => new() { Text = L.T(t), Glyph = g };
    static Row Slide(float min, float max, Func<float> get, Action<float> set, Func<string>? text = null, float step = 0.05f) => new() { Glyph = "", Get = () => (get() - min) / (max - min), Set = v => set(MathF.Round((min + v * (max - min)) / step) * step), Value = text ?? (() => L.Percent(get() * 100)) };
    Row AlignRow(Block b) => new() { Text = L.T("Alignement"), Glyph = b.Align == 0 ? "\uE8E4" : b.Align == 2 ? "\uE8E2" : "\uE8E3", Detail = L.T(b.Align == 0 ? "Gauche" : b.Align == 2 ? "Droite" : "Centre"), Click = () => { b.Align = (b.Align + 1) % 3; Touch(); } };
    Action<float> SizeOf(Block b) => v => { b.Size = v; c.Layout = "perso"; };
    public List<Row> Build(string id) {
        page = id; switch (id) {
            case "place": return [Head(L.T("Disposition")), .. LayoutNames.Select(k => Pick(k, c.Layout == k.Id, () => c.Apply(k.Id))), new() { Text = L.T("Inverser gauche et droite"), Glyph = "\uE8AB", Click = () => { c.Mirror(); Touch(); } }, new() { Text = L.T("Déplacer les éléments"), Glyph = "\uE7C2", Click = StartEdit }, Yes("Tout au centre sans paroles", "\uE8E3", () => c.CenterAlone, v => c.CenterAlone = v)];
            case "elements": return [Head(L.T("Éléments affichés")), Yes("Pochette", "\uE91B", () => c.Cover.On, v => c.Cover.On = v), Yes("Titre", "\uE8D2", () => c.Info.On && c.Title, v => { c.Title = v; c.Info.On |= v; }), Yes("Artiste", "\uE77B", () => c.Info.On && c.Artist, v => { c.Artist = v; c.Info.On |= v; }), Yes("Album", "\uE93C", () => c.Info.On && c.Album, v => { c.Album = v; c.Info.On |= v; }),
                Yes("Paroles", "\uED1E", () => all.Lyrics && c.Lyrics.On, SetLyrics), Yes("Commandes", "\uE768", () => c.Controls.On, v => c.Controls.On = v), Yes("Égaliseur", "\uE9E9", () => c.Bars.On, v => c.Bars.On = v), Yes("Horloge", "\uE823", () => c.Clock.On, v => c.Clock.On = v), Yes("Cadres en verre", "\uE8A7", () => c.Frames, v => c.Frames = v)];
            case "pochette": return [Head(L.T("Pochette")), .. ShapeNames.Select(k => Pick(k, c.Shape == k.Id, () => c.Shape = k.Id)), Label("Taille", "\uE740"), Slide(Block.Min, 2, () => c.Cover.Size, SizeOf(c.Cover)), Yes("Tourne avec la musique", "\uE895", () => c.Spin, v => c.Spin = v), Yes("Lueur derrière", "\uE706", () => c.Halo, v => c.Halo = v), .. c.Halo ? new[] { Slide(0.2f, 2, () => c.HaloPower, v => c.HaloPower = v) } : [], Yes("Égaliseur autour", "\uE9E9", () => c.Ring, v => c.Ring = v), .. c.Ring ? new[] { Slide(0.3f, 1.5f, () => c.RingPower, v => c.RingPower = v) } : []];
            case "fond":
                List<Row> f = [Head(L.T("Fond")), .. BackNames.Select(k => Pick(k, c.Back == k.Id, () => c.Back = k.Id))]; if (c.Back == "pochette") f.AddRange([Label("Flou", "\uE7B3"), Slide(0, 1, () => c.BackBlur, v => c.BackBlur = v)]); if (c.Back != "noir") f.AddRange([Label("Luminosité", "\uE706"), Slide(0.1f, 1, () => c.BackLight, v => c.BackLight = v)]);
                if (c.Back is "pochette" or "degrade") f.Add(Yes("Bouge lentement", "\uE945", () => c.BackMove, v => c.BackMove = v)); f.Add(Yes("Bat avec les basses", "\uE95E", () => c.BackBeat, v => c.BackBeat = v)); f.Add(Yes("Particules", "\uE753", () => c.Dust, v => c.Dust = v)); if (c.Dust) f.Add(Slide(0.2f, 2, () => c.DustAmount, v => c.DustAmount = v)); return f;
            case "textes": return [Head(L.T("Textes")), .. FontNames.Select(k => Pick(k, c.Font == k.Id, () => c.Font = k.Id)), new() { Text = L.T("Couleur"), Glyph = "\uE790", Detail = L.T(c.TextColor == "blanc" ? "Blanc" : "De la pochette"), Click = () => { c.TextColor = c.TextColor == "blanc" ? "pochette" : "blanc"; Touch(); } }, Label("Taille du titre", "\uE8E9"), Slide(Block.Min, 2, () => c.Info.Size, SizeOf(c.Info)), AlignRow(c.Info)];
            case "paroles":
                List<Row> p = [Head(L.T("Paroles")), Yes("Afficher les paroles", "\uED1E", () => all.Lyrics && c.Lyrics.On, SetLyrics), new() { Text = L.T("Titre, artiste, durée envoyés à LRCLIB"), Glyph = "\uE946" }]; if (!all.Lyrics || !c.Lyrics.On) return p;
                p.AddRange([Label("Taille", "\uE8E9"), Slide(Block.Min, 2, () => c.Lyrics.Size, SizeOf(c.Lyrics)), Label("Largeur", "\uE76F"), Slide(0.5f, 1.5f, () => c.LyricWidth, v => c.LyricWidth = v), Label("Phrases affichées", "\uE8FD"), Slide(1, 9, () => c.Lines, v => c.Lines = (int)v, () => c.Lines.ToString(), 1), AlignRow(c.Lyrics), Yes("Le mot chanté grossit", "\uE8E8", () => c.Grow, v => c.Grow = v)]);
                if (c.Grow) p.Add(Slide(0.1f, 1, () => c.GrowPower, v => c.GrowPower = v)); p.AddRange([Yes("Clic sur une phrase : y aller", "\uE8B0", () => c.SeekLine, v => c.SeekLine = v), Label("Décalage", "\uE916"), Slide(-1.5f, 1.5f, () => all.LyricShift, v => all.LyricShift = v, () => $"{all.LyricShift:+0.00;-0.00;0} s"),
                    new() { Text = L.T(sheet is null ? "Ce morceau : pas de paroles" : sheet.Exact ? "Ce morceau : chaque mot est minuté" : "Ce morceau : mots estimés"), Glyph = "\uE8D6" }]); return p;
            case "effets": return [Head(L.T("Commandes et écran")), Yes("Cacher sans souris", "\uE7B3", () => c.HideIdle, v => c.HideIdle = v), Label("Taille des commandes", "\uE740"), Slide(Block.Min, 2, () => c.Controls.Size, SizeOf(c.Controls)), Yes("Garder l'écran allumé", "\uE7F4", () => c.KeepOn, v => c.KeepOn = v), Go("Écran de veille", "\uE708", "veille", c.Saver ? L.T("Oui") : L.T("Non"))];
            case "veille":
                List<Row> v0 = [Head(L.T("Écran de veille")), Yes("S'ouvrir tout seul", "\uE708", () => c.Saver, v => c.Saver = v)]; if (!c.Saver) return v0;
                v0.AddRange([Label("S'ouvre sans toucher au PC", "\uE916"), Slide(1, 30, () => c.SaverMinutes, v => c.SaverMinutes = (int)v, () => $"{c.SaverMinutes} min", 1), Yes("Aussi sans musique", "\uE823", () => c.SaverAlone, v => c.SaverAlone = v), Yes("Bulle des notifications", "\uEA8F", () => c.Notes.On, v => c.Notes.On = v)]); if (!c.Notes.On) return v0;
                if (!all.Notices) { v0.Add(new() { Text = L.T("Lire les notifications de Windows"), Glyph = "\uE7BA", Detail = L.T("Activer"), Click = () => { all.Notices = true; Touch(); } }); return v0; }
                v0.Add(Yes("Montrer les messages", "\uE8BD", () => all.ShowSaverText, v => all.ShowSaverText = v)); if (all.Record && all.ShowSaverText) v0.Add(new() { Text = L.T("Visible aussi dans les partages d'écran"), Glyph = "\uE7BA" }); v0.AddRange([Label("Taille de la bulle", "\uE740"), Slide(0.6f, 2, () => c.Notes.Size, v => c.Notes.Size = v), new() { Text = L.T("Placer la bulle"), Glyph = "\uE7C2", Click = StartEdit }]); return v0;
            case "partage":
                Row Ask(string t, string g, string what) => new() { Text = L.T(t), Glyph = g, Click = () => link.Share(what) };
                List<Row> q = [Head(L.T("Partager ce style")), Ask("Copier le code", "\uE8C8", "code"), Ask("Créer un fichier", "\uE72D", "fichier"), Ask("Coller un code", "\uE77F", "coller")]; if (Style.CanUndo(all, true)) q.Add(Ask("Revenir à mon style d'avant", "\uE7A7", "retour")); q.Add(new() { Text = L.T("Rien de personnel n'est dedans"), Glyph = "\uE72E" }); return q;
            default: page = "menu"; return [Head(L.T("Personnaliser")), Go("Disposition", "\uE8A1", "place", Name(LayoutNames, c.Layout)), new() { Text = L.T("Déplacer les éléments"), Glyph = "\uE7C2", Click = StartEdit }, Go("Éléments affichés", "\uE8FD", "elements"), Go("Pochette", "\uE91B", "pochette", Name(ShapeNames, c.Shape)), Go("Fond", "\uE7B3", "fond", Name(BackNames, c.Back)), Go("Textes", "\uE8D2", "textes", Name(FontNames, c.Font)),
                Go("Paroles", "\uED1E", "paroles", all.Lyrics && c.Lyrics.On ? L.T("Oui") : L.T("Non")), Go("Commandes et écran", "\uE713", "effets"), Go("Partager ce style", "\uE72D", "partage"), new() { Text = L.T(sure > now ? "Sûr ? Clique encore" : "Tout remettre d'origine"), Glyph = "\uE7A7", Click = ResetAll }, new() { Text = L.T("Fermer le plein écran"), Detail = L.T("Échap"), Glyph = "\uE711", Click = () => stop = true }];
        }
    }
    double sure;
    void ResetAll() { if (sure < now) { sure = now + 3; return; } sure = 0; var d = new Cinema(); foreach (var p in typeof(Cinema).GetProperties()) if (p.CanWrite && p.PropertyType != typeof(Block)) p.SetValue(c, p.GetValue(d)); for (int i = 0; i < c.All.Length; i++) c.All[i].Take(d.All[i]); Touch(); }
    /// Meme choix que dans la barre : rien n'est envoye a LRCLIB tant que les paroles sont eteintes.
    void SetLyrics(bool on) { if (on) all.Lyrics = true; c.Lyrics.On = on; }
}
