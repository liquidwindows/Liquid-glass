namespace LiquidWindows.Ui;

/// Case d'une rangee : jour du calendrier, duree du minuteur...
sealed record Cell(string Text, Action? Click, bool On = false, bool Dim = false, bool Glyph = false);
sealed class Row {
    public string Text = ""; public string? Detail, Glyph, IconId; public bool Header, Selected, Art, Hot; public Action? Done;
    public Action? Click, GlyphClick; public Func<float>? Get; public Action<float>? Set; public Func<string>? Value; public string? Emoji; public IReadOnlyList<Shell.TrayIcon>? Tiles; public Func<string>? Input; public IReadOnlyList<Cell>? Cells; public IReadOnlyList<Core.AppWindow>? Thumbs;
    /// Dessin libre de hauteur `Tall` ; `Files` : une vignette par fichier ; `Drag` : fichier que la ligne laisse glisser hors de la barre.
    public Action<RectangleF, float, Ink>? Draw; public float Tall; public IReadOnlyList<string>? Files; public string? Drag;
    public float Height => Tall > 0 ? Tall : Header ? 56 : Art ? 222 : Thumbs is not null ? 164 : Cells is not null ? 36 : Get is not null || Tiles is not null ? 46 : 40;
}
/// Panneau de verre qui se detache de la barre. `Build` est rappele regulierement pour rester a jour.
sealed class Panel(string id, float anchor, float width, Func<List<Row>> build) {
    public readonly string Id = id; public readonly float Anchor = anchor, Width = width; public readonly Func<List<Row>> Build = build;
    public List<Row> Rows = build(); public float Scroll; public const float Pad = 10; public static float MaxHeight = 380;
    public float ContentHeight => Rows.Sum(r => r.Height); public float Height => Math.Min(ContentHeight, MaxHeight) + 2 * Pad;
    public void Update() { Rows = Build(); Scroll = Math.Clamp(Scroll, 0, Math.Max(0, ContentHeight - MaxHeight)); }
}
