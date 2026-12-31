using LiquidWindows.Checks;

namespace LiquidWindows;

static class Program {
    [STAThread]
    static int Main(string[] args) {
        Native.SetProcessDpiAwarenessContext(-4);
        return args.FirstOrDefault() switch {
            "--self-test" => GlassChecks.SelfTest(),
            "--check-quality" => GlassChecks.Quality(),
            "--check-align" => GlassChecks.Align(),
            "--fail-capture" => GlassChecks.FailCapture(),
            "--measure" => Metrics.Run(),
            "--measure-rest" => Metrics.Run(true),
            "--measure-pet" => Metrics.Run(true, true),
            "--child" => Metrics.Child(),
            "--child-rest" => Metrics.Child(true),
            "--child-pet" => Metrics.Child(false, true),
            "--listen-bass" => ListenBass(),
            "--guardian" => Guardian.Run(int.Parse(args[1]), args[2]),
            "--guardian-launch" => Guardian.Launch(args[1], args[2]),
            "--install" => Updater.RunInstall(args),
            "--check-contrast" => GlassChecks.Contrast(),
            "--touch" => Touch(args[1]),
            "--guardian-subject" => GuardianCheck.Subject(args.ElementAtOrDefault(1)),
            "--check-icons" => IconSheet.Known(),
            "--check-room" => RoomCheck.Run(),
            "--room-subject" => RoomCheck.Subject(int.Parse(args[1])),
            "--check-guardian" => GuardianCheck.Run(),
            "--list-apps" => ListApps(),
            "--dummy" => UiCheck.Dummy(args[1]),
            "--watch-media" => WatchMedia(args[1]),
            "--icon-sheet" => IconSheet.Run(),
            "--dummy-media" => UiCheck.DummyMedia(),
            "--check-lang" => UiCheck.Languages(),
            "--check-seek" => CinemaCheck.Seek(),
            "--check-screen" => CinemaCheck.Run(),
            "--check-away" => CinemaCheck.Away(),
            "--check-ui" => UiCheck.Run(),
            "--check-player" => UiCheck.Run(true),
            "--check-music" => UiCheck.Run(false, false, true),
            "--check-record" => GlassChecks.Record(),
            "--check-new" => UiCheck.Run(false, true),
            "--check-assist" => UiCheck.Run(false, false, false, true),
            "--check-plus" => UiCheck.Run(false, false, false, false, true),
            "--check-pets" => UiCheck.Run(plus: true, pets: true),
            "--check-play" => UiCheck.Run(plus: true, ballgame: true),
            "--check-ball" => UiCheck.Run(plus: true, stress: true),
            "--check-clip" => VoiceCheck.Clip(args[1], args.Length > 2 ? args[2] : ""),
            "--check-voice" => VoiceCheck.Engine(args[1], args.Length > 2), "--check-leak" => VoiceCheck.Leak(), "--check-listen" => VoiceCheck.Listen(args[1], args[2]), "--check-orb" => VoiceCheck.Orb(),
            "--check-windows-live" => WindowsCheck.Run(),
            "--check-windows" => UiCheck.Run(plus: true, windows: true),
            "--check-notices" => UiCheck.Run(plus: true, notices: true),
            "--check-notices-watch" => NoticeCheck.Watch(),
            "--check-notices-read" => NoticeCheck.Run(),
            "--check-exits" => GuardianCheck.Exits(12),
            "--check-tray" => TrayCheck.Run(),
            "--check-system" => UiCheck.System_(),
            _ => App.Run(!args.Contains("--keep-taskbar"), args.SkipWhile(a => a != "--seconds").Skip(1).Select(int.Parse).FirstOrDefault())
        };
    }

    /// Montre ce que la barre lirait du lecteur `app`, sans rien commander, sauf au lecteur d'essai.
    static int WatchMedia(string app) {
        using var m = new SystemState.MediaWatcher(app) { Active = true };
        for (int i = 0; i < 8; i++) { if (app == "LiquidWindows") { if (i is 2 or 4) m.Toggle(); if (i == 6) m.Next(); } Thread.Sleep(900); Console.WriteLine(m.Now is { } t ? $"pochette {t.BigPx} px, album {(t.Album.Length > 0 ? "oui" : "non")}, titre {t.Title.Length} lettres, artiste {t.Artist.Length}, lecture {t.Playing}, precedent {t.CanPrev}, suivant {t.CanNext}, pochette {t.Cover?.Length ?? 0}" : "rien"); } return 0;
    }
    /// Montre la force des basses entendues pendant 8 secondes.
    /// Ecoute 8 s, dont un vrai son de notification de Windows apres 4 s.
    static int ListenBass() { using var b = new SystemState.BassListener { Active = true }; float l = 0, p = 0, v = 0; for (int i = 0; i < 160; i++) { if (i == 82) System.Media.SystemSounds.Asterisk.Play(); Thread.Sleep(50); l = MathF.Max(l, b.Level); p = MathF.Max(p, b.Sound); v = MathF.Max(v, b.Voice); if (i % 20 == 19) { Console.WriteLine($"{(i + 1) / 20} s : basses {l:F2}, sons du PC {p:F2}, voix {v:F2}"); l = p = v = 0; } } return 0; }
    static int Touch(string f) { File.WriteAllText(f, ""); return 0; }
    static int ListApps() {
        using var apps = new Shell.Apps(Shell.Apps.ImportPins()); apps.Refresh();
        foreach (var e in apps.Entries) Console.WriteLine($"{(e.Pinned ? "favorite" : "ouverte "),-9} fenetres {e.Windows.Count}  icone {(apps.Icon(e, 64) is null ? "ABSENTE" : "ok")}  {e.Name}");
        return 0;
    }
}
