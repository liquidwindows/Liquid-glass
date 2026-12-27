using LiquidWindows.Core;
using LiquidWindows.Glass;
using LiquidWindows.Shell;
using LiquidWindows.SystemState;
using LiquidWindows.Ui;

namespace LiquidWindows;

static class App {
    static string SettingsPath => Environment.GetEnvironmentVariable("LIQUID_SETTINGS")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiquidWindows", "reglages.json");
    /// `replace` : masque la barre de Windows tant que l'appli tourne.
    public static int Run(bool replace, int seconds) {
        using var one = new Mutex(true, @"Local\LiquidWindows-instance", out bool first); if (!first) return 0;
        var path = SettingsPath; var settings = Settings.Load(path);
        if (settings.Pinned is null) { settings.Pinned = Apps.ImportPins(); settings.Save(path); }
        using var st = new Stage(); using var native = new NativeTaskbar(); using var guard = new Guardian();
        using var sys = new SystemMonitor(); using var apps = new Apps(settings.Pinned);
        using var ui = new BarUi(st, apps, settings, path, native, sys, replace);
        if (replace) { guard.Beat(); native.Hide(); st.Second += () => { guard.Beat(); native.Enforce(); }; }
        if (seconds > 0) new Thread(() => { Thread.Sleep(seconds * 1000); st.Post(st.Quit); }) { IsBackground = true }.Start();
        ui.Appear(); st.Run(); return 0;
    }
}
