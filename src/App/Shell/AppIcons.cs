using System.Collections.Concurrent;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using LiquidWindows.Core;
using Windows.UI.Notifications;

namespace LiquidWindows.Shell;

/// Icone d'une appli. Quand Windows n'en trouve pas, il rend une feuille blanche : on la reconnait, et on cherche l'icone ailleurs.
/// Rend null s'il n'y en a vraiment pas : une lettre ou une cloche la remplace.
static class AppIcons {
    static readonly ConcurrentDictionary<string, byte[]> logos = new(StringComparer.OrdinalIgnoreCase); static readonly ConcurrentDictionary<string, bool> asked = new(StringComparer.OrdinalIgnoreCase); const int Most = 64, Heavy = 4_000_000;
    /// La feuille blanche de ce PC, prise sur un fichier vide d'un type inconnu.
    static readonly Lazy<byte[]?> blank = new(() => {
        string f = Path.Combine(Path.GetTempPath(), $"lw{Environment.ProcessId}.sans-icone-lw");
        try { File.WriteAllBytes(f, []); return ShellItems.Raw(f); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; } finally { try { File.Delete(f); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    });
    /// L'autre image passe-partout : la petite fenetre blanche des programmes sans icone. Prise sur deux outils de Windows qui n'en ont pas, et seulement s'ils sont d'accord.
    static readonly Lazy<byte[]?> plain = new(() => { string d = Environment.SystemDirectory; return ShellItems.Raw(Path.Combine(d, "where.exe")) is { } a && ShellItems.Raw(Path.Combine(d, "whoami.exe")) is { } b && IconPixels.Same(a, b) ? a : null; });
    public static bool IsBlank(byte[] raw) => blank.Value is { } b && IconPixels.Same(raw, b) || plain.Value is { } p && IconPixels.Same(raw, p);
    [DllImport("user32")] static extern nint SendMessageTimeoutW(nint h, uint m, nint w, nint l, uint how, uint ms, out nint r);
    [DllImport("user32")] static extern nint GetClassLongPtrW(nint h, int i);
    /// Icone que la fenetre s'est donnee elle-meme : jeux et petits outils dont le programme n'en a pas.
    public static byte[]? OfWindow(nint h, int px) {
        nint i = 0; foreach (int kind in new[] { 1, 2, 0 }) if (i == 0) { SendMessageTimeoutW(h, 0x7F, kind, 0, 2, 200, out i); } if (i == 0) i = GetClassLongPtrW(h, -14); if (i == 0) return null;
        try { using var icon = Icon.FromHandle(i); using var b = icon.ToBitmap(); using var m = new MemoryStream(); b.Save(m, ImageFormat.Png); return Picture(m.ToArray(), px); } catch (Exception e) when (e is ArgumentException or ExternalException) { return null; }
    }
    public static byte[]? Good(string parsing, int px) => ShellItems.Raw(parsing) is { } d && !IsBlank(d) ? IconPixels.Prepare(d, ShellItems.Px, px) : null;
    public static byte[]? Of(string app, int px) {
        string shell = Catalog.Folder + app; if (Good(shell, px) is { } d) return d;
        if (Registered(app) is { } file && Picture(file, px) is { } r) return r;
        if (logos.TryGetValue(app, out var logo) && Picture(logo, px) is { } l) return l;
        return ShellItems.Shortcut(shell).Target is { Length: > 0 } t && File.Exists(t) ? Good(t, px) : File.Exists(app) ? Good(app, px) : null;
    }
    /// Image que l'appli a declaree a Windows pour ses notifications. Fichier de ce PC seulement.
    static byte[]? Registered(string app) {
        try {
            using var k = Microsoft.Win32.Registry.ClassesRoot.OpenSubKey(@"AppUserModelId\" + app); if (k?.GetValue("IconUri") is not string s) return null;
            if (Uri.TryCreate(s, UriKind.Absolute, out var u) && u.IsFile) s = u.LocalPath; if (s.StartsWith(@"\\") || !Path.IsPathFullyQualified(s)) return null;
            return new FileInfo(s) is { Exists: true, Length: > 0 and < Heavy } ? File.ReadAllBytes(s) : null;
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException) { return null; }
    }
    /// Garde le logo livre avec la premiere notification d'une appli. En memoire seulement.
    public static void Learn(string app, UserNotification n) {
        if (asked.Count >= Most || !asked.TryAdd(app, true)) return;
        try { var t = Task.Run(async () => {
            if (n.AppInfo.DisplayInfo.GetLogo(new(128, 128)) is not { } r) return; using var s = await r.OpenReadAsync(); if (s.Size is 0 or > Heavy) return;
            using var m = new MemoryStream(); using var from = s.AsStreamForRead(); await from.CopyToAsync(m); logos[app] = m.ToArray();
        }); t.Wait(2000); } catch (AggregateException e) { Console.Error.WriteLine($"logo : 0x{e.InnerException?.HResult:X8}"); }
    }
    /// Lit une image (PNG, ICO, JPEG) et la pose, entiere, dans un carre.
    static byte[]? Picture(byte[] file, int px) {
        try {
            const int n = ShellItems.Px; using var from = new MemoryStream(file); using var b = new Bitmap(from); if (b.Width > 4096 || b.Height > 4096) return null; using var o = new Bitmap(n, n, PixelFormat.Format32bppPArgb);
            float k = Math.Min((float)n / b.Width, (float)n / b.Height); using (var g = Graphics.FromImage(o)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality; g.DrawImage(b, (n - b.Width * k) / 2, (n - b.Height * k) / 2, b.Width * k, b.Height * k); }
            var l = o.LockBits(new(0, 0, n, n), ImageLockMode.ReadOnly, o.PixelFormat); var d = new byte[n * n * 4]; try { Marshal.Copy(l.Scan0, d, 0, d.Length); } finally { o.UnlockBits(l); }
            return d.Any(x => x != 0) ? IconPixels.Prepare(d, n, px) : null;
        } catch (Exception e) when (e is ArgumentException or ExternalException or OutOfMemoryException) { return null; }
    }
}
