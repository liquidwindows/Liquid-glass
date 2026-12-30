namespace LiquidWindows.Core;

/// Prepare une icone BGRA carree : bords correctement melanges, marges inutiles retirees, reduction par moyenne.
public static class IconPixels {
    /// Deux images BGRA identiques, a un leger ecart de rendu pres. Sert a reconnaitre la feuille blanche que Windows donne quand il n'a pas d'icone.
    public static bool Same(byte[] a, byte[] b) { if (a.Length != b.Length || a.Length == 0) return false; long gap = 0; for (int i = 0; i < a.Length; i++) gap += Math.Abs(a[i] - b[i]); return gap <= a.Length / 2; }

    public static byte[] Prepare(byte[] src, int n, int size) {
        var p = (byte[])src.Clone(); bool straight = false;
        for (int i = 0; i < p.Length && !straight; i += 4) straight = Math.Max(p[i], Math.Max(p[i + 1], p[i + 2])) > p[i + 3];
        // Couleur plus forte que l'opacite : l'image n'etait pas premultipliee.
        if (straight) for (int i = 0; i < p.Length; i += 4) for (int c = 0; c < 3; c++) p[i + c] = (byte)((p[i + c] * p[i + 3] + 127) / 255);
        int x0 = n, y0 = n, x1 = -1, y1 = -1;
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) if (p[(y * n + x) * 4 + 3] > 8) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
        // Une vieille appli n'a qu'une petite icone, que Windows pose au milieu d'un grand carre vide.
        double left = 0, top = 0, side = n; int box = Math.Max(x1 - x0, y1 - y0) + 1;
        if (x1 >= 0 && box <= n / 2) { side = box; left = (x0 + x1 + 1 - side) / 2.0; top = (y0 + y1 + 1 - side) / 2.0; }
        var o = new byte[size * size * 4]; double k = side / size;
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) {
            double ax = left + x * k, bx = ax + k, ay = top + y * k, by = ay + k; Span<double> s = [0, 0, 0, 0];
            for (int v = (int)Math.Floor(ay); v < by; v++) for (int u = (int)Math.Floor(ax); u < bx; u++) {
                if (u < 0 || v < 0 || u >= n || v >= n) continue; double w = (Math.Min(bx, u + 1) - Math.Max(ax, u)) * (Math.Min(by, v + 1) - Math.Max(ay, v)); if (w <= 0) continue;
                for (int c = 0; c < 4; c++) s[c] += p[(v * n + u) * 4 + c] * w;
            }
            for (int c = 0; c < 4; c++) o[(y * size + x) * 4 + c] = (byte)Math.Min(255, Math.Round(s[c] / (k * k)));
        }
        return o;
    }
}
