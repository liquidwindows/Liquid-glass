using System.Text;

namespace LiquidWindows.Core;

/// QR code en octets, correction moyenne, versions 1 a 10 : assez pour une adresse locale (213 octets).
public sealed class Qr {
    static readonly int[] Ecc = [10, 16, 26, 18, 24, 16, 18, 22, 22, 26], Blocks = [1, 1, 1, 2, 2, 4, 4, 4, 5, 5];
    public int Size { get; } readonly bool[,] on, fixedAt; public bool this[int x, int y] => on[x, y];
    static int Raw(int v) { int r = (16 * v + 128) * v + 64; if (v >= 2) { int a = v / 7 + 2; r -= (25 * a - 10) * a - 55; if (v >= 7) r -= 36; } return r / 8; }
    static int Capacity(int v) => Raw(v) - Ecc[v - 1] * Blocks[v - 1];
    public Qr(string text) {
        var data = Encoding.UTF8.GetBytes(text); int v = 1; while (v <= 10 && data.Length * 8 + 4 + (v < 10 ? 8 : 16) > Capacity(v) * 8) v++; if (v > 10) throw new ArgumentException("texte trop long");
        Size = 17 + 4 * v; on = new bool[Size, Size]; fixedAt = new bool[Size, Size]; Patterns(v); Place(Interleave(Encode(data, v), v));
        int best = 0, low = int.MaxValue; for (int m = 0; m < 8; m++) { Mask(m); Format(m); int p = Penalty(); if (p < low) (low, best) = (p, m); Mask(m); } Mask(best); Format(best);
    }
    static byte[] Encode(byte[] data, int v) {
        var bits = new List<bool>(); void Add(int val, int n) { for (int i = n - 1; i >= 0; i--) bits.Add((val >> i & 1) != 0); }
        Add(4, 4); Add(data.Length, v < 10 ? 8 : 16); foreach (var b in data) Add(b, 8); int cap = Capacity(v) * 8; Add(0, Math.Min(4, cap - bits.Count)); while (bits.Count % 8 != 0) bits.Add(false); for (int p = 0xEC; bits.Count < cap; p ^= 0xEC ^ 0x11) Add(p, 8);
        var r = new byte[bits.Count / 8]; for (int i = 0; i < bits.Count; i++) if (bits[i]) r[i / 8] |= (byte)(0x80 >> i % 8); return r;
    }
    static byte Mul(int a, int b) { int z = 0; for (int i = 7; i >= 0; i--) { z = z << 1 ^ (z >> 7) * 0x11D; z ^= (b >> i & 1) * a; } return (byte)z; }
    static byte[] Divisor(int n) { var r = new byte[n]; r[n - 1] = 1; int root = 1; for (int i = 0; i < n; i++) { for (int j = 0; j < n; j++) { r[j] = Mul(r[j], root); if (j + 1 < n) r[j] ^= r[j + 1]; } root = Mul(root, 2); } return r; }
    public static byte[] Remainder(ReadOnlySpan<byte> data, int n) { var d = Divisor(n); var r = new byte[n]; foreach (var b in data) { int f = b ^ r[0]; Array.Copy(r, 1, r, 0, n - 1); r[n - 1] = 0; for (int i = 0; i < n; i++) r[i] ^= Mul(d[i], f); } return r; }
    static byte[] Interleave(byte[] data, int v) {
        int n = Blocks[v - 1], e = Ecc[v - 1], raw = Raw(v), shorts = n - raw % n, len = raw / n; var parts = new List<(byte[] D, byte[] E)>();
        for (int i = 0, k = 0; i < n; i++) { int c = len - e + (i < shorts ? 0 : 1); var d = data[k..(k + c)]; k += c; parts.Add((d, Remainder(d, e))); }
        var r = new List<byte>(); for (int i = 0; i <= len - e; i++) foreach (var (d, _) in parts) if (i < d.Length) r.Add(d[i]); for (int i = 0; i < e; i++) foreach (var (_, c) in parts) r.Add(c[i]); return r.ToArray();
    }
    void Set(int x, int y, bool dark) { on[x, y] = dark; fixedAt[x, y] = true; }
    void Patterns(int v) {
        for (int i = 0; i < Size; i++) { Set(6, i, i % 2 == 0); Set(i, 6, i % 2 == 0); }
        foreach (var (cx, cy) in new[] { (3, 3), (Size - 4, 3), (3, Size - 4) }) for (int dy = -4; dy <= 4; dy++) for (int dx = -4; dx <= 4; dx++) { int d = Math.Max(Math.Abs(dx), Math.Abs(dy)), x = cx + dx, y = cy + dy; if (x >= 0 && x < Size && y >= 0 && y < Size) Set(x, y, d != 2 && d != 4); }
        if (v > 1) { int n = v / 7 + 2, step = (v * 4 + n * 2 + 1) / (n * 2 - 2) * 2; var at = new int[n]; at[0] = 6; for (int i = n - 1, p = Size - 7; i >= 1; i--, p -= step) at[i] = p;
            for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) if (!(i == 0 && j == 0 || i == 0 && j == n - 1 || i == n - 1 && j == 0)) for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) Set(at[i] + dx, at[j] + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1); }
        Format(0); if (v >= 7) { int r = v; for (int i = 0; i < 12; i++) r = r << 1 ^ (r >> 11) * 0x1F25; int b = v << 12 | r; for (int i = 0; i < 18; i++) { bool k = (b >> i & 1) != 0; int a = Size - 11 + i % 3, c = i / 3; Set(a, c, k); Set(c, a, k); } }
    }
    /// Correction moyenne (00) et masque, sur 15 bits.
    public static int FormatBits(int mask) { int d = mask, r = d; for (int i = 0; i < 10; i++) r = r << 1 ^ (r >> 9) * 0x537; return (d << 10 | r) ^ 0x5412; }
    void Format(int mask) {
        int b = FormatBits(mask); bool B(int i) => (b >> i & 1) != 0; for (int i = 0; i <= 5; i++) Set(8, i, B(i)); Set(8, 7, B(6)); Set(8, 8, B(7)); Set(7, 8, B(8)); for (int i = 9; i < 15; i++) Set(14 - i, 8, B(i));
        for (int i = 0; i < 8; i++) Set(Size - 1 - i, 8, B(i)); for (int i = 8; i < 15; i++) Set(8, Size - 15 + i, B(i)); Set(8, Size - 8, true);
    }
    void Place(byte[] c) { int i = 0; for (int right = Size - 1; right >= 1; right -= 2) { if (right == 6) right = 5; for (int k = 0; k < Size; k++) for (int j = 0; j < 2; j++) { int x = right - j, y = (right + 1 & 2) == 0 ? Size - 1 - k : k; if (!fixedAt[x, y] && i < c.Length * 8) { on[x, y] = (c[i >> 3] >> 7 - (i & 7) & 1) != 0; i++; } } } }
    public static bool Flips(int m, int x, int y) => m switch { 0 => (x + y) % 2 == 0, 1 => y % 2 == 0, 2 => x % 3 == 0, 3 => (x + y) % 3 == 0, 4 => (x / 3 + y / 2) % 2 == 0, 5 => x * y % 2 + x * y % 3 == 0, 6 => (x * y % 2 + x * y % 3) % 2 == 0, _ => ((x + y) % 2 + x * y % 3) % 2 == 0 };
    void Mask(int m) { for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++) if (!fixedAt[x, y] && Flips(m, x, y)) on[x, y] = !on[x, y]; }
    int Penalty() {
        int p = 0, dark = 0; for (int a = 0; a < Size; a++) foreach (bool row in new[] { true, false }) { int run = 0; bool last = false; int bits = 0; for (int b = 0; b < Size; b++) { bool c = row ? on[b, a] : on[a, b]; if (b > 0 && c == last) { run++; if (run == 5) p += 3; else if (run > 5) p++; } else run = 1; last = c; bits = (bits << 1 | (c ? 1 : 0)) & 0x7FF; if (b >= 10 && bits is 0x5D0 or 0x05D) p += 40; } }
        for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++) { if (on[x, y]) dark++; if (x + 1 < Size && y + 1 < Size && on[x, y] == on[x + 1, y] && on[x, y] == on[x, y + 1] && on[x, y] == on[x + 1, y + 1]) p += 3; }
        int all = Size * Size; return p + ((Math.Abs(dark * 20 - all * 10) + all - 1) / all - 1) * 10;
    }
}
