using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using LiquidWindows.Shell;

namespace LiquidWindows.Checks;

/// Planche des icones telles que Windows les fournit, a plusieurs tailles, sur fond clair et fonce.
static class IconSheet {
    /// Toutes les applis du menu Demarrer : combien Windows rend de feuilles blanches, et combien sont retrouvees ailleurs. Ne montre que les noms concernes.
    public static int Known() {
        using var ready = new ManualResetEventSlim(); Catalog.Refresh(ready.Set); if (!ready.Wait(20000)) return 1; int blank = 0, found = 0, none = 0, all = 0;
        var t = new Thread(() => { foreach (var a in Catalog.All ?? []) { all++; var raw = ShellItems.Raw(Catalog.Folder + a.Id); if (raw is not null && !AppIcons.IsBlank(raw)) continue; if (raw is null) none++; else blank++; bool ok = AppIcons.Of(a.Id, 64) is not null; if (ok) found++; Console.WriteLine($"{a.Name} : {(raw is null ? "rien" : "feuille blanche")}, {(ok ? "retrouvee" : "lettre a la place")}"); } }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join();
        // Ce que Windows rend pour une appli qu'il ne connait pas, un fichier inconnu, et les fenetres ouvertes.
        var u = new Thread(() => {
            Directory.CreateDirectory("out"); void Save(string name, byte[]? d) { if (d is null) { Console.WriteLine($"{name} : rien"); return; } using var b = new Bitmap(256, 256, PixelFormat.Format32bppPArgb); var l = b.LockBits(new(0, 0, 256, 256), ImageLockMode.WriteOnly, b.PixelFormat); Marshal.Copy(d, 0, l.Scan0, d.Length); b.UnlockBits(l); b.Save($"out/{name}.png"); Console.WriteLine($"{name} : image, reconnue comme feuille blanche : {AppIcons.IsBlank(d)}"); }
            Save("inconnue", ShellItems.Raw(Catalog.Folder + "LiquidWindows.Essai.Inconnue")); Save("inconnue-paquet", ShellItems.Raw(Catalog.Folder + "LiquidWindows.Essai_0123456789abc!App")); Save("programme", ShellItems.Raw(Path.Combine(Environment.SystemDirectory, "ipconfig.exe"))); var f = Path.Combine("out", "essai.sans-icone-lw2"); File.WriteAllText(f, "x"); Save("fichier", ShellItems.Raw(Path.GetFullPath(f))); File.Delete(f);
            using var apps = new Apps([]); apps.Refresh(); foreach (var e in apps.Entries) if (ShellItems.Raw(apps.LaunchOf(e)) is not { } r || AppIcons.IsBlank(r)) Console.WriteLine($"fenetre {e.Name} : {(apps.Icon(e, 64) is null ? "lettre a la place" : "retrouvee")}");
        }); u.SetApartmentState(ApartmentState.STA); u.Start(); u.Join();
        Console.WriteLine($"{all} applis, {blank} feuilles blanches, {none} sans icone, {found} retrouvees"); return 0;
    }

    public static int Run() {
        using var apps = new Apps(Apps.ImportPins()); apps.Refresh(); var list = apps.Entries.ToList(); int[] sizes = [58, 128]; int bad = 0; Directory.CreateDirectory("out");
        using var sheet = new Bitmap(520, 130 * list.Count); using var g = Graphics.FromImage(sheet); g.Clear(Color.FromArgb(40, 42, 54)); g.FillRectangle(Brushes.White, 260, 0, 260, sheet.Height); g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
        for (int i = 0; i < list.Count; i++) for (int k = 0; k < 2; k++) {
            int n = sizes[k]; if (Apps.Icon(list[i], apps.LaunchOf(list[i]), n) is not { } d) { Console.WriteLine($"{list[i].Name} {n} : absente"); continue; }
            int over = 0, soft = 0, x0 = n, x1 = 0; for (int p = 0; p < n * n; p++) { int a = d[p * 4 + 3]; if (a is > 0 and < 255) soft++; if (Math.Max(d[p * 4], Math.Max(d[p * 4 + 1], d[p * 4 + 2])) > a) over++; if (a > 8) { x0 = Math.Min(x0, p % n); x1 = Math.Max(x1, p % n); } }
            bad += over; Console.WriteLine($"{list[i].Name[..Math.Min(18, list[i].Name.Length)],-18} {n,3} : occupe {x0}-{x1}, demi-transparents {soft}, couleur > alpha {over}");
            using var b = new Bitmap(n, n, PixelFormat.Format32bppPArgb); var l = b.LockBits(new(0, 0, n, n), ImageLockMode.WriteOnly, b.PixelFormat); Marshal.Copy(d, 0, l.Scan0, d.Length); b.UnlockBits(l);
            for (int s = 0; s < 2; s++) g.DrawImage(b, new Rectangle(s * 260 + k * 128 + 4, i * 130 + 4, 120, 120));
        }
        sheet.Save("out/icones.png"); Console.WriteLine(bad == 0 ? "ICONES OK" : "ICONES ECHEC"); return bad == 0 ? 0 : 1;
    }
}
