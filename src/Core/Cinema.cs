namespace LiquidWindows.Core;

/// Un element de l'ecran musique : centre (de 0 a 1 dans l'ecran), taille, alignement du texte (0 gauche, 1 centre, 2 droite).
public sealed class Block {
    public bool On { get; set; } = true; public float X { get; set; } = 0.5f; public float Y { get; set; } = 0.5f; public float Size { get; set; } = 1; public int Align { get; set; } = 1;
    public Block() { }
    public Block(float x, float y, float size, int align = 1, bool on = true) { X = x; Y = y; Size = size; Align = align; On = on; }
    public const float Min = 0.3f, Max = 2.5f;
    static float Fix(float v, float lo, float hi, float bad) => float.IsFinite(v) ? Math.Clamp(v, lo, hi) : bad;
    public void Clamp() { X = Fix(X, 0, 1, 0.5f); Y = Fix(Y, 0, 1, 0.5f); Size = Fix(Size, Min, Max, 1); Align = Math.Clamp(Align, 0, 2); }
    public void Take(Block b) { On = b.On; X = b.X; Y = b.Y; Size = b.Size; Align = b.Align; }
}

/// Reglages du lecteur en plein ecran. Tout s'y change depuis l'ecran lui-meme.
public sealed class Cinema {
    /// cote, centre, paroles, pochette, ou perso des qu'un element a ete deplace.
    public string Layout { get; set; } = "cote";
    public Block Cover { get; set; } = new(0.26f, 0.39f, 1); public Block Info { get; set; } = new(0.26f, 0.7f, 1); public Block Lyrics { get; set; } = new(0.7f, 0.5f, 1, 0); public Block Controls { get; set; } = new(0.26f, 0.87f, 1);
    public Block Bars { get; set; } = new(0.7f, 0.93f, 1, 1, false); public Block Clock { get; set; } = new(0.08f, 0.07f, 1, 1, false);
    /// Bulle des notifications de l'ecran de veille : posee ici, elle s'ouvre vers le milieu de l'ecran.
    public Block Notes { get; set; } = new(0.5f, 0.94f, 1);
    /// Pochette : arrondie, carree ou ronde ; tourne ; lueur derriere.
    public string Shape { get; set; } = "arrondie"; public bool Spin { get; set; } public bool Halo { get; set; } = true; public float HaloPower { get; set; } = 1;
    /// Fond : pochette, degrade, couleur ou noir.
    public string Back { get; set; } = "pochette"; public float BackBlur { get; set; } = 0.5f; public float BackLight { get; set; } = 0.6f; public bool BackMove { get; set; } = true; public bool BackBeat { get; set; } = true;
    public string Font { get; set; } = "moderne"; public string TextColor { get; set; } = "blanc"; public bool Title { get; set; } = true; public bool Artist { get; set; } = true; public bool Album { get; set; } = true;
    public int Lines { get; set; } = 5; public float LyricWidth { get; set; } = 1; public bool Grow { get; set; } = true; public float GrowPower { get; set; } = 0.5f; public bool SeekLine { get; set; } = true;
    /// Cadres de verre derriere les elements ; commandes cachees sans souris ; tout au centre sans paroles ; ecran qui reste allume.
    public bool Frames { get; set; } public bool HideIdle { get; set; } = true; public bool CenterAlone { get; set; } = true; public bool KeepOn { get; set; } = true;
    /// Ecran de veille : s'ouvre seul apres `SaverMinutes` sans toucher au PC. Eteint au depart.
    public bool Saver { get; set; } public int SaverMinutes { get; set; } = 3;
    /// S'ouvre aussi sans musique, avec l'heure ; montre le texte des messages, cache au depart car le PC n'est pas verrouille.
    public bool SaverAlone { get; set; } = true; public bool SaverText { get; set; } public bool SaverFilmed { get; set; }
    /// Egaliseur autour de la pochette et sa force ; particules et leur nombre.
    public bool Ring { get; set; } = true; public float RingPower { get; set; } = 1; public bool Dust { get; set; } = true; public float DustAmount { get; set; } = 1;

    public static readonly string[] Layouts = ["cote", "centre", "paroles", "pochette"], Shapes = ["arrondie", "carree", "ronde"], Backs = ["pochette", "degrade", "couleur", "noir"], Fonts = ["moderne", "elegante", "machine", "manuscrite", "epaisse"], Colors = ["blanc", "pochette"];
    [System.Text.Json.Serialization.JsonIgnore] public Block[] All => [Cover, Info, Lyrics, Controls, Bars, Clock, Notes];

    public void Apply(string id) {
        Block[]? b = id switch {
            "cote" => [new(0.26f, 0.39f, 1), new(0.26f, 0.7f, 1), new(0.7f, 0.5f, 1, 0), new(0.26f, 0.87f, 1)],
            "centre" => [new(0.5f, 0.27f, 0.85f), new(0.5f, 0.54f, 0.85f), new(0.5f, 0.74f, 0.75f), new(0.5f, 0.92f, 0.85f)],
            "paroles" => [new(0.09f, 0.86f, 0.36f), new(0.29f, 0.86f, 0.75f, 0), new(0.5f, 0.4f, 1.25f), new(0.78f, 0.87f, 0.8f)],
            "pochette" => [new(0.5f, 0.38f, 1.4f), new(0.5f, 0.78f, 0.9f), new(0.5f, 0.5f, 1, 1, false), new(0.5f, 0.92f, 0.85f)], _ => null };
        if (b is null) return; Layout = id; for (int i = 0; i < b.Length; i++) All[i].Take(b[i]);
        (Bars.X, Bars.Y) = id switch { "cote" => (0.7f, 0.93f), "paroles" => (0.5f, 0.94f), _ => (0.84f, 0.92f) }; (Clock.X, Clock.Y) = (0.08f, 0.07f); if (id == "centre") Lines = 3; else if (Lines == 3) Lines = 5;
    }
    /// Echange la gauche et la droite.
    public void Mirror() { foreach (var b in All) { b.X = 1 - b.X; if (b.Align != 1) b.Align = 2 - b.Align; } }
    /// Sans paroles a montrer, la colonne de la pochette glisse au milieu : decalage a appliquer aux elements qui la composent.
    public float Shift(Block b, bool lyrics) => lyrics || !CenterAlone || !Lyrics.On || ReferenceEquals(b, Lyrics) || ReferenceEquals(b, Notes) || MathF.Abs(Lyrics.X - Cover.X) < 0.2f || MathF.Abs(b.X - Cover.X) > 0.06f || Layout == "paroles" ? 0 : 0.5f - Cover.X;
    /// Aimante au milieu de l'ecran, puis aux autres elements.
    public (float X, float Y) Snap(Block b, float x, float y, float near = 0.012f) {
        float P(float v, Func<Block, float> of) { if (MathF.Abs(v - 0.5f) < near) return 0.5f; foreach (var o in All) if (o.On && !ReferenceEquals(o, b) && (Saver || !ReferenceEquals(o, Notes)) && MathF.Abs(of(o) - v) < near) return of(o); return Math.Clamp(v, 0, 1); }
        return (P(x, o => o.X), P(y, o => o.Y));
    }
    static float Fix(float v, float lo, float hi, float bad) => float.IsFinite(v) ? Math.Clamp(v, lo, hi) : bad;
    public void Clamp() {
        Cover ??= new(); Info ??= new(); Lyrics ??= new(); Controls ??= new(); Bars ??= new(); Clock ??= new(); Notes ??= new(0.5f, 0.94f, 1); foreach (var b in All) b.Clamp();
        if (Layout != "perso" && !Layouts.Contains(Layout)) Layout = "perso"; if (!Shapes.Contains(Shape)) Shape = "arrondie"; if (!Backs.Contains(Back)) Back = "pochette"; if (!Fonts.Contains(Font)) Font = "moderne"; if (!Colors.Contains(TextColor)) TextColor = "blanc";
        HaloPower = Fix(HaloPower, 0.2f, 2, 1); BackBlur = Fix(BackBlur, 0, 1, 0.5f); BackLight = Fix(BackLight, 0.1f, 1, 0.6f); LyricWidth = Fix(LyricWidth, 0.5f, 1.5f, 1); GrowPower = Fix(GrowPower, 0.1f, 1, 0.5f); Lines = Math.Clamp(Lines, 1, 9);
        SaverMinutes = Math.Clamp(SaverMinutes, 1, 30); RingPower = Fix(RingPower, 0.3f, 1.5f, 1); DustAmount = Fix(DustAmount, 0.2f, 2, 1);
    }

    /// Flou regulier (trois passages de moyenne) d'une image BGRA carree ; rend aussi sa luminosite moyenne, de 0 a 1.
    public static (byte[] Pixels, float Light) Blur(byte[] bgra, int px, int radius) {
        var a = (byte[])bgra.Clone(); if (radius > 0) { var t = new byte[a.Length]; for (int k = 0; k < 3; k++) { Pass(a, t, px, radius, 4, px * 4); Pass(t, a, px, radius, px * 4, 4); } }
        double sum = 0; int n = 0; for (int i = 0; i + 3 < a.Length; i += 28) { sum += 0.114 * a[i] + 0.587 * a[i + 1] + 0.299 * a[i + 2]; n++; } return (a, n == 0 ? 0 : (float)(sum / n / 255));
    }
    static void Pass(byte[] from, byte[] to, int px, int r, int step, int line) {
        r = Math.Min(r, px - 1); int w = 2 * r + 1;
        Parallel.For(0, px, y => { for (int c = 0; c < 4; c++) { int o = y * line + c; int sum = from[o] * (r + 1); for (int i = 1; i <= r; i++) sum += from[o + i * step];
            for (int x = 0; x < px; x++) { to[o + x * step] = (byte)((sum + w / 2) / w); sum += from[o + Math.Min(px - 1, x + r + 1) * step] - from[o + Math.Max(0, x - r) * step]; } } });
    }
    /// Reduit une image carree en moyennant ses pixels.
    public static byte[] Shrink(byte[] bgra, int px, int n) {
        if (n >= px) return bgra; var o = new byte[n * n * 4];
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { int x0 = x * px / n, x1 = Math.Max(x0 + 1, (x + 1) * px / n), y0 = y * px / n, y1 = Math.Max(y0 + 1, (y + 1) * px / n), k = (x1 - x0) * (y1 - y0); for (int c = 0; c < 4; c++) { int s = 0; for (int v = y0; v < y1; v++) for (int u = x0; u < x1; u++) s += bgra[(v * px + u) * 4 + c]; o[(y * n + x) * 4 + c] = (byte)(s / k); } }
        return o;
    }
    /// Voile noir du fond : une pochette tres claire est assombrie davantage, pour que le texte blanc reste lisible.
    public float Dim(float light) => 1 - BackLight * MathF.Min(1, 0.5f / MathF.Max(light, 0.01f));
}

/// Une rangee de mots d'une phrase : premiers mots, nombre et largeur.
public readonly record struct FlowRow(int First, int Count, float Width);
/// Paroles mises en lignes pour une largeur donnee.
public sealed class LyricFlow {
    public readonly LyricSheet Sheet; public readonly FlowRow[][] Rows; public readonly float[][] Words; public readonly float[] Top, Height; public readonly float Size, Space;
    public LyricFlow(LyricSheet sheet, float size, float width, Func<string, float> measure, float grow) {
        Sheet = sheet; Size = size; Space = size * 0.29f; int n = sheet.Count; Rows = new FlowRow[n][]; Words = new float[n][]; Top = new float[n]; Height = new float[n]; float y = 0;
        for (int i = 0; i < n; i++) {
            var w = Words[i] = sheet[i].Words.Select(x => measure(x.Text)).ToArray(); var rows = new List<FlowRow>(); int first = 0; float line = 0, big = 0;
            for (int k = 0; k < w.Length; k++) {
                float add = (k > first ? Space : 0) + w[k]; // la place du mot qui grossit est reservee
                if (k > first && line + add + MathF.Max(big, w[k]) * grow > width) { rows.Add(new(first, k - first, line)); first = k; line = w[k]; big = w[k]; } else { line += add; big = MathF.Max(big, w[k]); }
            }
            rows.Add(new(first, w.Length - first, line)); Rows[i] = [.. rows]; Top[i] = y; Height[i] = rows.Count * size * 1.3f; y += Height[i] + size * 0.62f;
        }
    }
    public float Middle(int i) => Rows.Length == 0 ? 0 : i < 0 ? Top[0] - Size : Top[i] + Height[i] / 2;
}
