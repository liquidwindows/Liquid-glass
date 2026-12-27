using System.Runtime.InteropServices;
using LiquidWindows.Shell;

namespace LiquidWindows.Checks;

/// Une vraie petite icone d'essai passe par notre fenetre puis par celle de Windows, et on verifie que rien n'est perdu.
static unsafe class TrayCheck {
    [StructLayout(LayoutKind.Sequential)] struct AppBar { public int Size; public nint Window; public uint Callback, Edge; public Native.RECT Rect; public nint Param; }
    [DllImport("shell32")] static extern nint SHAppBarMessage(uint m, ref AppBar d);
    static string Bar() { var a = new AppBar { Size = sizeof(AppBar) }; nint pos = SHAppBarMessage(5, ref a); var b = new AppBar { Size = sizeof(AppBar) }; nint state = SHAppBarMessage(4, ref b); return $"place {pos} bord {a.Edge} ({a.Rect.L},{a.Rect.T},{a.Rect.R},{a.Rect.B}), etat {state}"; }
    public static int Run() {
        var c = new Checker(); string before = Bar(); nint native = Tray.Native_(); int left = 0, right = 0, twice = 0;
        using var t = new Tray(); t.Start(); Thread.Sleep(2500);
        c.Check("la barre de Windows reste reconnue", native != 0 && Tray.Native_() == native && Native.FindWindowW("Shell_TrayWnd", null) != native);
        Console.WriteLine($"{t.Items.Count} icones recues, {t.Messages} messages"); c.Check("des applis ont repondu", t.Items.Count > 0);
        string after = Bar(); Console.WriteLine($"avant : {before}\napres : {after}\n{t.LastBar}"); c.Check("place et etat de la barre inchanges pour les autres applis", before == after && t.LastBar is not null);
        using var n = new NotifyIcon { Icon = SystemIcons.Information, Text = "Essai Liquid", Visible = true }; n.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) left++; else right++; }; n.MouseDoubleClick += (_, _) => twice++;
        void Pump(int ms) { var w = System.Diagnostics.Stopwatch.StartNew(); while (w.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(5); } }
        Pump(400); TrayIcon? Mine() => t.Items.FirstOrDefault(i => i.Tip.StartsWith("Essai Liquid")); c.Check("icone d'essai recue avec son image", Mine() is { Pixels: not null });
        if (Mine() is { } m) { Tray.Click(m, false, false, default); Tray.Click(m, true, false, default); Pump(300); c.Check($"clic gauche {left}, clic droit {right}", left == 1 && right == 1); }
        n.Text = "Essai Liquid 2"; Pump(300); c.Check("nom mis a jour", Mine()?.Tip == "Essai Liquid 2"); n.Visible = false; Pump(300); c.Check("icone retiree", Mine() is null);
        t.Dispose(); c.Check("a la fermeture, Windows reprend la main", Native.FindWindowW("Shell_TrayWnd", null) == native); c.Check("barre de Windows intacte", Bar() == before); return c.Done("ARRIERE-PLAN");
    }
}
