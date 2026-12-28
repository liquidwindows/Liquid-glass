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
    /// Fleche des applis en arriere-plan.
    public bool Tray { get; set; } = true;
    /// Effet des basses (vague, pulsation, saut ou tremblement), et sa force.
    public string BassMode { get; set; } = "vague";
    public bool Bass { get; set; } = true; public float BassPower { get; set; } = 1;
    /// Memes effets sur les sons du PC (jeux, videos, notifications) quand aucune musique ne joue.
    public bool PcSound { get; set; } = true; public float PcPower { get; set; } = 1;
    /// Ondulation continue sur la voix et la melodie.
    public bool Voice { get; set; } public float VoicePower { get; set; } = 1;
    public bool Player { get; set; } = true; public bool AutoUpdate { get; set; } = true;
    /// meteo, horloge, systeme, note ou aucun.
    public string Widget { get; set; } = "meteo"; public City? City { get; set; } public string Note { get; set; } = "";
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
    public void Clamp() { Size = Math.Clamp(Size, 0.8f, 1.3f); Strength = Math.Clamp(Strength, 0, 2); Blur = Math.Clamp(Blur, 0, 3); Contrast = Math.Clamp(Contrast, 0, 1); BassPower = Math.Clamp(BassPower, 0.2f, 2); PcPower = Math.Clamp(PcPower, 0.2f, 2); VoicePower = Math.Clamp(VoicePower, 0.2f, 2); if (BassMode is not ("vague" or "pulsation" or "saut" or "tremblement")) BassMode = "vague"; if (Stretch is not ("titres" or "taille" or "classique")) Stretch = "titres";
        Width = Width <= 0 || !float.IsFinite(Width) ? 0 : Math.Clamp(Width, BarLayout.MinWidth, 8000); if (Widget is not ("meteo" or "horloge" or "systeme" or "note" or "aucun")) Widget = "meteo";
        Note ??= ""; if (Note.Length > 80) Note = Note[..80]; if (City?.Name is null) City = null; }
    public void Save(string path) {
        if (Locked) return;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(this, Json)); File.Move(path + ".tmp", path, true);
    }
}
