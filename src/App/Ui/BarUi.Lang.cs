using LiquidWindows.Core;

namespace LiquidWindows.Ui;

/// Pour l'essai des langues : tous les panneaux, et les textes trop longs pour leur place.
sealed partial class BarUi {
    internal IReadOnlyList<Panel> AllPanels() {
        float x = layout.Bar.X + layout.Bar.W / 2; Panel P(string id, float w, Func<List<Row>> r) => new(id, x, w, r); var app = apps.Entries.FirstOrDefault(e => e.Windows.Count > 0) ?? apps.Entries[0];
        return [P("voix", 360, VoiceRows), P("voix-caractere", 340, CharRows), P("voix-ecoute", 340, EarRows), P("voix-nom", 340, NameRows), P("voix-phrases", 340, PhraseRows), P("voix-dire", 360, SayRows), P("voix-aide", 380, HelpRows), P("voix-allure", 340, OrbRows), P("voix-entrainement", 360, TrainRows), P("clips", 340, ClipSetRows), P("recherche", 340, SearchRows), P("menu", 310, MainMenu), P("reglages", 360, SettingsRows), P("langue", 340, LangRows), P("perso", 360, CustomRows), P("theme", 340, ThemeRows), P("applis", 340, AppRows), P("etirer", 340, StretchRows), P("widget", 300, WidgetRows), P("lecteur", 340, PlayerRows), P("sons", 340, BassRows),
            P("effets", 340, EffectRows), P("paroles", 340, LyricRows), P("sommeil", 340, SleepRows), P("morceaux", 340, SongRows), P("sources", 340, SourceRows), P("grand", 330, BigRows), P("controle", 320, ControlRows), P("volumes", 360, MixerRows), P("meteo", 330, WeatherRows), P("ville", 330, CityRows),
            P("minuteur", 340, TimerRows), P("agenda", 340, CalendarRows), P("copies", 360, ClipRows), P("fleche", PerRow * 46 + 2 * Panel.Pad, TrayRows), P("appli", 280, () => AppMenu(app.AppId)), P("outils", 340, ToolRows), P("etagere", 360, ShelfRows), P("telephone", 320, PhoneRows), P("mini", 340, MiniRows), P("eteindre", 340, OffRows), P("eveil", 340, AwakeRows), P("buee", 520, FogRows),
            P("jeux", 340, PlayRows), P("roulette", 420, RouletteRows), P("temps", 340, TimeRows), P("succes", 360, TrophyRows), P("ile", 340, LiveRows), P("mascotte", 340, PetRows), P("gelee", 340, JellyRows), P("pong", 340, PongRows), P("balle", 340, BallRows), P("matiere", 340, MatterRows), P("cours", 360, LessonRows), P("notifications", 340, NoticeRows), P("calme", 340, CalmRows), P("quitter", 340, QuitRows), P("marche", 320, PowerRows), P("bureau", 340, DesktopRows), P("windows", 340, WindowsRows), P("rapide", 310, QuickRows), P("son", 360, SoundRows), P("reseau", 340, NetRows), P("partage", 350, ShareRows), P("recu", 340, ReceivedRows)];
    }
    internal void Show(Panel p) => Open(p);
    /// Textes coupes, avec les memes mesures que PaintPanel.
    internal IEnumerable<string> TooLong(Panel p) {
        float width = (p.Width - 2 * Panel.Pad) * S;
        foreach (var r in p.Rows) {
            if (r.Get is not null || r.Cells is not null || r.Tiles is not null || r.Thumbs is not null || r.Art || r.Tall > 0) continue; float d = r.Detail is null ? 0 : paint.Measure(r.Detail, 12.5f * S) + 12 * S, dw = MathF.Min(d, width * 0.5f);
            float room = r.Input is not null ? width - 68 * S : width - (r.Header ? 12 : 48) * S - dw - 8 * S; if (paint.Measure(r.Text, (r.Header ? 19 : 14) * S, r.Header || r.Selected) > room) yield return r.Text; if (d > dw + 1) yield return r.Detail!;
        }
    }
}
