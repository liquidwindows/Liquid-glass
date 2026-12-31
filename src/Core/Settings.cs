using System.Text.Encodings.Web;
using System.Text.Json;

namespace LiquidWindows.Core;

public sealed class Settings {
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    /// Multiplicateurs : 1 est le rendu valide sur le prototype.
    public float Size { get; set; } = 1; public float Strength { get; set; } = 1; public float Blur { get; set; } = 1;
    /// 0 : verre d'origine ; 1 : contraste garanti sur les fonds clairs et sombres.
    public float Contrast { get; set; } = 1;
    /// Barre toujours visible, sauf en plein ecran. Elle passe par-dessus les applis ; `LeaveRoom` : les fenetres agrandies s'arretent au-dessus d'elle.
    public bool AlwaysShow { get; set; } public bool LeaveRoom { get; set; }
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
    /// Ile : l'activite en cours, barre cachee, en haut ou en bas ; `Follow` : telechargements suivis.
    public bool Island { get; set; } = true; public bool IslandTop { get; set; } public bool Follow { get; set; } = true; public bool Suction { get; set; } public bool Charge { get; set; } = true;
    /// Mascotte (chat, lapin, ours ou aucun) et son accessoire ; goutte antistress ; matiere du verre et sa force.
    /// Place choisie en la prenant a la souris : `PetFree`, posee en bas de l'ecran et non sur la barre ; `PetStay`, elle y reste quand la barre descend.
    public bool PetPlaced { get; set; } public bool PetFree { get; set; } public float PetX { get; set; } = 0.5f; public bool PetStay { get; set; } = true;
    /// Corps mou : rebond de 0 a 1, mollesse, poids ; `PetSplash` : la barre ondule et eclabousse a l'impact. `PetMusic` : tete, saut, deux ou rien ; `PetNod` : force du hochement.
    public float PetBounce { get; set; } = 0.65f; public float PetJelly { get; set; } = 1; public float PetWeight { get; set; } = 1; public bool PetSplash { get; set; } = true; public string PetMusic { get; set; } = "tete"; public float PetNod { get; set; } = 1;
    /// Jeu de balle quand le PC est inactif : apres combien de secondes, pendant combien de temps, a quelle vitesse, avec quelle balle ; `PetPlayOut` : elle sort meme si la barre est cachee.
    public bool PetPlay { get; set; } = true; public int PetPlayAfter { get; set; } = 60; public int PetPlayLong { get; set; } = 25; public float PetPlayPace { get; set; } = 1; public string PetBall { get; set; } = "goutte"; /* des qu'on approche la goutte, elle joue avec */ public bool PetDrop { get; set; } = true; public bool PetPlayOut { get; set; } = true;
    /// Pong : niveau de 0 a 2, points pour gagner, vitesse et taille des raquettes.
    public int PongLevel { get; set; } = 1; public int PongTo { get; set; } = 5; /* lancee, elle touche la barre et la musique : la partie commence */ public bool PongThrow { get; set; } = true; public float PongSpeed { get; set; } = 1; public float PongSize { get; set; } = 1;
    public string Pet { get; set; } = "chat"; public string PetWear { get; set; } = ""; public bool Drop { get; set; } = true; public string Matter { get; set; } = "verre"; public float MatterPower { get; set; } = 0.8f;
    /// Assistant vocal : eteint au depart, car il ecoute le micro. `VoiceHeard` et `VoiceFixes` : ce que l'entrainement a appris ; `VoicePrint` : empreinte de la voix, gardee seulement ici.
    public bool Assistant { get; set; } public string VoiceName { get; set; } = "Jarvis"; public bool VoiceMute { get; set; } public int VoiceId { get; set; } = 9; public float VoicePace { get; set; } = 1.06f; public float VoiceLoud { get; set; } = 0.9f; public bool VoiceSpeak { get; set; } = true; public bool VoiceShort { get; set; } public string VoiceDear { get; set; } = "";
    public float VoiceEase { get; set; } = 0.6f; public bool VoiceMine { get; set; } public bool VoiceFollow { get; set; } = true; public bool VoiceDuck { get; set; } = true; public bool VoiceGames { get; set; } = true; public bool VoiceKey { get; set; } = true; public bool VoiceWeb { get; set; }
    public List<string> VoiceHeard { get; set; } = []; public List<HeardAs> VoiceFixes { get; set; } = []; public List<HeardAs> VoicePhrases { get; set; } = []; public float[]? VoicePrint { get; set; }
    /// Son apparence : place (bas, haut ou centre), taille, couleur, jauges autour.
    public string OrbPlace { get; set; } = "bas"; public float OrbSize { get; set; } = 1; public float OrbHue { get; set; } = 0.53f; public bool OrbGauges { get; set; } = true; public bool OrbAlways { get; set; } = true;
    /// Dernieres secondes de l'ecran gardees en memoire : eteint au depart.
    public bool Clips { get; set; } public int ClipSeconds { get; set; } = 30; public int ClipFps { get; set; } = 30; public bool ClipMic { get; set; }
    /// Temps de jeu garde sur le PC ; dernier lundi resume. Emploi du temps : lien iCal, jamais envoye ailleurs qu'a son site.
    public bool PlayTime { get; set; } = true; public string WeekTold { get; set; } = ""; public bool Trophies { get; set; } = true; public string? Lessons { get; set; } public int MiniWidth { get; set; } = 420;
    /// Notifications de Windows dans l'ile : eteint au depart, car la barre lit alors les messages. `NoticeSound` : 0, aucun son. `NoticeAlone` : les bulles de Windows ont ete coupees par l'utilisateur.
    public bool Notices { get; set; } public int NoticeSeconds { get; set; } = 5; public bool NoticeText { get; set; } = true; /// Texte montre meme quand la barre se voit dans les partages d'ecran : demande a part.
    public bool NoticeFilmed { get; set; }
    /// Ce qui se passe vraiment, pour que le reglage ne dise jamais « Oui » alors que le texte est cache.
    [System.Text.Json.Serialization.JsonIgnore] public bool ShowNoticeText { get => NoticeText && (!Record || NoticeFilmed); set { NoticeText = value; NoticeFilmed = value && Record; } }
    [System.Text.Json.Serialization.JsonIgnore] public bool ShowSaverText { get => Cinema.SaverText && (!Record || Cinema.SaverFilmed); set { Cinema.SaverText = value; Cinema.SaverFilmed = value && Record; } }
    public float NoticeSound { get; set; } public bool NoticeAlone { get; set; } public List<NoticeRule> NoticeRules { get; set; } = [];
    /// « Ne pas deranger » : sans limite, jusqu'a une heure, a horaires fixes ou en plein ecran. `QuietSkip` : horaires ignores jusque-la.
    public bool QuietOn { get; set; } public DateTime? QuietUntil { get; set; } public DateTime? QuietSkip { get; set; } public bool QuietHours { get; set; } public int QuietFrom { get; set; } = 23; public int QuietTo { get; set; } = 8; public bool QuietFull { get; set; } = true;
    /// Ce que chaque style recu a remplace, du plus ancien au plus recent.
    public List<string> StylesBefore { get; set; } = [];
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
            string text = File.ReadAllText(path); var s = JsonSerializer.Deserialize<Settings>(text) ?? throw new JsonException("vide");
            if (s.Cinema is { Saver: true } k && !text.Contains("\"SaverAlone\"")) k.SaverAlone = false; // avant la 2.0, il ne s'ouvrait qu'avec de la musique
            s.Clamp(); s.Pinned?.RemoveAll(p => p?.AppId is null || p.Name is null || p.Launch is null); return s;
        } catch (JsonException) { File.Copy(path, path + ".bak", true); return new(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return new() { Locked = true }; }
    }
    static float Unit(float v, float bad) => float.IsFinite(v) ? Math.Clamp(v, 0, 1) : bad;
    public void Clamp() { VoiceName = Words.Sound(VoiceName ?? "").Length < 3 ? "Jarvis" : VoiceName!.Trim(); VoiceDear ??= ""; VoiceId = Math.Clamp(VoiceId, 0, 9); VoicePace = float.IsFinite(VoicePace) ? Math.Clamp(VoicePace, 0.8f, 1.4f) : 1.06f; VoiceLoud = float.IsFinite(VoiceLoud) ? Math.Clamp(VoiceLoud, 0.1f, 1.2f) : 0.9f; VoiceEase = float.IsFinite(VoiceEase) ? Math.Clamp(VoiceEase, 0, 1) : 0.6f; VoiceHeard = (VoiceHeard ?? []).Where(x => x is { Length: > 0 }).Take(20).ToList(); VoiceFixes = (VoiceFixes ?? []).Where(x => x is { Heard.Length: > 0, Means.Length: > 0 }).Take(40).ToList(); VoicePhrases = (VoicePhrases ?? []).Where(x => x is { Heard.Length: > 0, Means.Length: > 0 }).Take(60).ToList(); if (VoicePrint is { } vp && (vp.Length is < 32 or > 2048 || vp.Any(x => !float.IsFinite(x)))) VoicePrint = null; if (VoicePrint is null) VoiceMine = false;
        if (OrbPlace is not ("bas" or "haut" or "centre")) OrbPlace = "bas"; OrbSize = float.IsFinite(OrbSize) ? Math.Clamp(OrbSize, 0.7f, 1.8f) : 1; OrbHue = float.IsFinite(OrbHue) ? Math.Clamp(OrbHue, 0, 1) : 0.53f; if (ClipSeconds is not (15 or 30 or 60 or 120)) ClipSeconds = 30; if (ClipFps is not (30 or 60)) ClipFps = 30;
        StylesBefore = Style.Trim(StylesBefore ?? []); NoticeSeconds = Math.Clamp(NoticeSeconds, 2, 15); NoticeSound = float.IsFinite(NoticeSound) ? Math.Clamp(NoticeSound, 0, 1) : 0; QuietFrom = Math.Clamp(QuietFrom, 0, 23); QuietTo = Math.Clamp(QuietTo, 0, 23);
        NoticeRules = (NoticeRules ?? []).Where(r => r is { Id.Length: > 0, Rule: "non" or "toujours" }).DistinctBy(r => r.Id.ToLowerInvariant()).Take(200).ToList(); foreach (var r in NoticeRules) r.Name ??= r.Id;
        MatterPower = float.IsFinite(MatterPower) ? Math.Clamp(MatterPower, 0.2f, 1) : 0.8f; if (Matter is not ("verre" or "metal" or "bulle")) Matter = "verre"; if (Pet is not ("chat" or "lapin" or "ours" or "aucun")) Pet = "chat"; if (PetWear is not ("" or "noeud" or "couronne" or "lunettes" or "casque")) PetWear = ""; PetX = PetSpot.Fit(PetX); static float Within(float v, float low, float high, float usual) => float.IsFinite(v) ? Math.Clamp(v, low, high) : usual; PetBounce = Within(PetBounce, 0, 1, 0.65f); PetJelly = Within(PetJelly, 0, 1.5f, 1); PetWeight = Within(PetWeight, 0.3f, 2, 1); PetNod = Within(PetNod, 0.2f, 2, 1); if (PetMusic is not ("tete" or "saut" or "deux" or "rien")) PetMusic = "tete"; PetPlayAfter = Math.Clamp(PetPlayAfter, 30, 600); PetPlayLong = Math.Clamp(PetPlayLong, 15, 60); PetPlayPace = Within(PetPlayPace, 0.6f, 1.6f, 1); if (PetBall is not ("goutte" or "auto" or "pelote" or "tennis" or "cirque" or "verre")) PetBall = "goutte"; PongLevel = Math.Clamp(PongLevel, 0, 2); PongTo = Math.Clamp(PongTo, 1, 11); PongSpeed = Within(PongSpeed, 0.6f, 1.8f, 1); PongSize = Within(PongSize, 0.6f, 1.8f, 1); MiniWidth = Math.Clamp(MiniWidth, 200, 1200); WeekTold ??= ""; if (Lessons is not null) Lessons = Core.Lessons.Link(Lessons); Cinema ??= new(); Cinema.Clamp(); ShinePower = float.IsFinite(ShinePower) ? Math.Clamp(ShinePower, 0.2f, 2) : 1; BatteryLevel = Math.Clamp(BatteryLevel, 5, 50); PlayerX = Unit(PlayerX, 1); PlayerY = Unit(PlayerY, 1); ThemeHue = Unit(ThemeHue, 0.55f); ThemeAmount = Unit(ThemeAmount, 0.6f); if (!Themes.All.Any(t => t.Id == Theme)) Theme = "verre"; Order?.RemoveAll(o => o is null);
        Size = Math.Clamp(Size, 0.8f, 1.3f); Strength = Math.Clamp(Strength, 0, 2); Blur = Math.Clamp(Blur, 0, 3); Contrast = Math.Clamp(Contrast, 0, 1); BassPower = Math.Clamp(BassPower, 0.2f, 2); PcPower = Math.Clamp(PcPower, 0.2f, 2); VoicePower = Math.Clamp(VoicePower, 0.2f, 2); LyricSize = float.IsFinite(LyricSize) ? Math.Clamp(LyricSize, 0.8f, 1.8f) : 1; LyricShift = float.IsFinite(LyricShift) ? Math.Clamp(LyricShift, -1.5f, 1.5f) : 0; RimPower = float.IsFinite(RimPower) ? Math.Clamp(RimPower, 0.3f, 1.5f) : 1; if (BassMode is not ("vague" or "pulsation" or "saut" or "tremblement")) BassMode = "vague"; if (Stretch is not ("titres" or "taille" or "classique")) Stretch = "titres";
        Width = Width <= 0 || !float.IsFinite(Width) ? 0 : Math.Clamp(Width, BarLayout.MinWidth, 8000); if (Widget is not ("meteo" or "horloge" or "systeme" or "note" or "minuteur" or "liquide" or "ping" or "cours" or "aucun")) Widget = "meteo";
        if (Language is not ("auto" or "fr" or "en")) Language = "auto"; Note ??= ""; if (Note.Length > 80) Note = Note[..80]; if (City?.Name is null) City = null; }
    public void Save(string path) {
        if (Locked) return;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(this, Json)); File.Move(path + ".tmp", path, true);
    }
}
