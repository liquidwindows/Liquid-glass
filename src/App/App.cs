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
    static void TrySave(Settings s, string path) { try { s.Save(path); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Console.Error.WriteLine(e.Message); } }
    public static int Run(bool replace, int seconds) {
        using var one = new Mutex(true, @"Local\LiquidWindows-instance" + Environment.GetEnvironmentVariable("LIQUID_INSTANCE"), out bool first); if (!first) return 0;
        var path = SettingsPath; var settings = Settings.Load(path); L.Set(settings.Language);
        if (settings.Pinned is null) { settings.Pinned = Apps.ImportPins(); TrySave(settings, path); }
        using var st = new Stage(); using var native = new NativeTaskbar(); using var guard = new Guardian("--relaunched");
        using var sys = new SystemMonitor(); using var media = new MediaWatcher(); using var widgets = new WidgetData(); Updater.CleanUp(); using var updates = new Updater(() => settings.AutoUpdate); using var apps = new Apps(settings.Pinned);
        using var tray = new Tray(); if (replace) tray.Start();
        using var ui = new BarUi(st, apps, settings, path, native, sys, media, widgets, updates, replace, tray);
        if (replace) { guard.Beat(); native.Hide(); st.Second += () => { if (Native.IsWindow(st.Win.Handle)) guard.Beat(); native.Enforce(); }; }
        if (seconds > 0) new Thread(() => { Thread.Sleep(seconds * 1000); st.Post(st.Quit); }) { IsBackground = true }.Start();
        ui.Appear(); st.Run(); native.Restore(); return 0; // d'abord la barre de Windows, puis le reste se ferme
    }
}
