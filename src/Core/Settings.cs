using System.Text.Encodings.Web;
using System.Text.Json;

namespace LiquidWindows.Core;

public sealed class Settings {
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    /// Multiplicateurs : 1 est le rendu valide sur le prototype.
    public float Size { get; set; } = 1; public float Strength { get; set; } = 1; public float Blur { get; set; } = 1;
    /// 0 : verre d'origine ; 1 : contraste garanti sur les fonds clairs et sombres.
    public float Contrast { get; set; } = 1;
    /// Largeur choisie en tirant un bord ; 0 : automatique.
    public float Width { get; set; }
    /// Barre etiree : titres (des fenetres), taille (tout grossit) ou classique (applis a gauche).
    public string Stretch { get; set; } = "titres";
    /// Lecteur : reste dans un coin quand la barre descend, a gauche ou a droite.
    public bool PlayerStay { get; set; } public bool PlayerLeft { get; set; } public bool PlayerMini { get; set; } = true; public bool PlayerBounce { get; set; } = true; public bool PlayerFold { get; set; } = true; public bool PlayerTint { get; set; }
    /// Place choisie en glissant le lecteur ; sinon, le coin. `PlayerJoin` : il rejoint la barre quand elle monte. `PlayerFull` : reste en plein ecran.
    public bool PlayerPlaced { get; set; } public float PlayerX { get; set; } = 1; public float PlayerY { get; set; } = 1; public bool PlayerJoin { get; set; } = true; public bool PlayerFull { get; set; }
    /// En plein ecran, ni effets ni capture de l'ecran.
    public bool GameMode { get; set; } = true;
    /// Visible dans les enregistrements et les partages d'ecran ; le fond du verre est alors fige.
    public bool Record { get; set; }
    public bool Previews { get; set; } = true; public bool Badges { get; set; } = true; public bool Clipboard { get; set; }
    /// Ordre des applis choisi en les glissant ; null : ordre d'origine.
    public List<string>? Order { get; set; }
    /// Fin du minuteur en cours.
    public DateTime? TimerEnd { get; set; }
    public string Theme { get; set; } = "verre"; public float ThemeHue { get; set; } = 0.55f; public float ThemeAmount { get; set; } = 0.6f;
    /// Fleche des applis en arriere-plan.
    public bool Tray { get; set; } = true;
    /// Effet des basses (vague, pulsation, saut ou tremblement), et sa force.
    public string BassMode { get; set; } = "vague";
    public bool Bass { get; set; } = true; public float BassPower { get; set; } = 1;
    /// Memes effets sur les sons du PC (jeux, videos, notifications) quand aucune musique ne joue.
    public bool PcSound { get; set; } = true; public float PcPower { get; set; } = 1;
    /// Ondulation continue sur la voix et la melodie.
    public bool Voice { get; set; } public float VoicePower { get; set; } = 1;
    /// Contours de la barre a la couleur de la pochette, et leurs effets.
    public bool Rim { get; set; } = true; public float RimPower { get; set; } = 1; public bool RimBeat { get; set; } = true; public bool RimDuo { get; set; } = true; public bool RimWave { get; set; } = true; public bool RimProgress { get; set; } = true;
    public bool CoverBack { get; set; } public bool Vinyl { get; set; } public bool CoverFlip { get; set; } = true; public bool Equalizer { get; set; } = true;
    /// `Lyrics` envoie titre et artiste a un service en ligne : eteint au depart. `AllPlayers` : pas seulement Spotify.
    public bool PlayerWheel { get; set; } = true; public bool Announce { get; set; } = true; public bool SongHistory { get; set; } = true; public bool Lyrics { get; set; } public bool AllPlayers { get; set; } = true;
    /// Le mot chante grossit ; taille des paroles ; avance (+) ou retard (-) en secondes.
    public bool Karaoke { get; set; } = true; public float LyricSize { get; set; } = 1; public float LyricShift { get; set; }
    /// Reflet qui suit la souris sur le bord du verre ; loupe dans la barre ; alerte quand la batterie passe sous `BatteryLevel` %.
    public bool Shine { get; set; } = true; public float ShinePower { get; set; } = 1; public bool Search { get; set; } = true; public bool BatteryAlert { get; set; } = true; public int BatteryLevel { get; set; } = 20;
    /// Lecteur en plein ecran.
    public Cinema Cinema { get; set; } = new();
    public bool Player { get; set; } = true; public bool AutoUpdate { get; set; } = true;
    /// meteo, horloge, systeme, note ou aucun.
    public string Widget { get; set; } = "meteo"; public City? City { get; set; } public string Note { get; set; } = "";
    /// auto (celle de Windows), fr ou en.
    public string Language { get; set; } = "auto";
    public bool Autostart { get; set; }
    /// null tant que les favorites de Windows n'ont pas ete reprises.
    public List<PinnedApp>? Pinned { get; set; }

    /// Le fichier existe mais n'a pas pu etre lu : on ne l'ecrasera pas.
    [System.Text.Json.Serialization.JsonIgnore] public bool Locked { get; private set; }

    public static Settings Load(string path) {
        if (!File.Exists(path)) return new();
        try {
            var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path)) ?? throw new JsonException("vide");
            s.Clamp(); s.Pinned?.RemoveAll(p => p?.AppId is null || p.Name is null || p.Launch is null); return s;
        } catch (JsonException) { File.Copy(path, path + ".bak", true); return new(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return new() { Locked = true }; }
    }
    static float Unit(float v, float bad) => float.IsFinite(v) ? Math.Clamp(v, 0, 1) : bad;
    public void Clamp() { Cinema ??= new(); Cinema.Clamp(); ShinePower = float.IsFinite(ShinePower) ? Math.Clamp(ShinePower, 0.2f, 2) : 1; BatteryLevel = Math.Clamp(BatteryLevel, 5, 50); PlayerX = Unit(PlayerX, 1); PlayerY = Unit(PlayerY, 1); ThemeHue = Unit(ThemeHue, 0.55f); ThemeAmount = Unit(ThemeAmount, 0.6f); if (!Themes.All.Any(t => t.Id == Theme)) Theme = "verre"; Order?.RemoveAll(o => o is null);
        Size = Math.Clamp(Size, 0.8f, 1.3f); Strength = Math.Clamp(Strength, 0, 2); Blur = Math.Clamp(Blur, 0, 3); Contrast = Math.Clamp(Contrast, 0, 1); BassPower = Math.Clamp(BassPower, 0.2f, 2); PcPower = Math.Clamp(PcPower, 0.2f, 2); VoicePower = Math.Clamp(VoicePower, 0.2f, 2); LyricSize = float.IsFinite(LyricSize) ? Math.Clamp(LyricSize, 0.8f, 1.8f) : 1; LyricShift = float.IsFinite(LyricShift) ? Math.Clamp(LyricShift, -1.5f, 1.5f) : 0; RimPower = float.IsFinite(RimPower) ? Math.Clamp(RimPower, 0.3f, 1.5f) : 1; if (BassMode is not ("vague" or "pulsation" or "saut" or "tremblement")) BassMode = "vague"; if (Stretch is not ("titres" or "taille" or "classique")) Stretch = "titres";
        Width = Width <= 0 || !float.IsFinite(Width) ? 0 : Math.Clamp(Width, BarLayout.MinWidth, 8000); if (Widget is not ("meteo" or "horloge" or "systeme" or "note" or "minuteur" or "aucun")) Widget = "meteo";
        if (Language is not ("auto" or "fr" or "en")) Language = "auto"; Note ??= ""; if (Note.Length > 80) Note = Note[..80]; if (City?.Name is null) City = null; }
    public void Save(string path) {
        if (Locked) return;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(this, Json)); File.Move(path + ".tmp", path, true);
    }
}
