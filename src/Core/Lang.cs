using System.Globalization;

namespace LiquidWindows.Core;

/// Langue de l'interface. Les textes sont ecrits en francais dans le code ; l'anglais est applique a l'affichage.
public static class L {
    public static readonly (string Id, string Name)[] All = [("auto", "Automatique"), ("fr", "Français"), ("en", "English")];
    static readonly CultureInfo Windows = CultureInfo.CurrentUICulture, Region = CultureInfo.CurrentCulture;
    public static bool English { get; private set; } = Pick("auto", Windows.TwoLetterISOLanguageName);
    /// Pour les noms de jours et de mois : la region du PC si elle parle la meme langue.
    public static CultureInfo Culture { get; private set; } = CultureFor(English);
    /// Francais sur un Windows en francais, anglais partout ailleurs.
    public static bool Pick(string choice, string windows) => choice == "en" || choice != "fr" && windows != "fr";
    static CultureInfo CultureFor(bool en) => Region.TwoLetterISOLanguageName == (en ? "en" : "fr") ? Region : CultureInfo.GetCultureInfo(en ? "en-US" : "fr-FR");
    public static void Set(string choice) { English = Pick(choice, Windows.TwoLetterISOLanguageName); Culture = CultureFor(English); }
    public static string Code => English ? "en" : "fr";
    public static string T(string fr) => English && Words.TryGetValue(fr, out var en) ? en : fr;
    public static string T(string fr, params object?[] a) => string.Format(CultureInfo.InvariantCulture, T(fr), a);
    public static string Percent(double v) => $"{v:F0}{(English ? "" : " ")}%";
    /// « lundi 28 decembre » ou « Monday, December 28 », avec une majuscule.
    public static string Day(DateTime d, bool brief = false) { var s = d.ToString((brief ? "ddd" : "dddd") + (English ? ", " : " ") + (brief && English ? Culture.DateTimeFormat.MonthDayPattern.Replace("MMMM", "MMM") : Culture.DateTimeFormat.MonthDayPattern), Culture); return brief ? s : char.ToUpper(s[0], Culture) + s[1..]; }

    public static readonly IReadOnlyDictionary<string, string> Words = new Dictionary<string, string> {
        // Recherche, batterie, reflet, ecran de veille
        ["Rechercher une appli"] = "Search for an app", ["Tape quelques lettres"] = "Type a few letters", ["Ouverte"] = "Open", ["Aucune appli trouvée"] = "No app found", ["Chargement…"] = "Loading…", ["Batterie faible : {0}"] = "Low battery: {0}",
        ["Reflet qui suit la souris"] = "Glow that follows the mouse", ["Loupe dans la barre"] = "Search button in the bar", ["Alerte de batterie faible"] = "Low battery alert",
        ["Écran de veille musical"] = "Music screen saver", ["S'ouvre sans toucher au PC"] = "Opens when the PC is idle", ["Égaliseur autour"] = "Equalizer around it", ["Particules"] = "Particles",
        // Lecteur en plein ecran
        ["Pochette"] = "Cover", ["Titre et artiste"] = "Title and artist", ["Commandes"] = "Controls", ["Terminé"] = "Done", ["Glisse pour déplacer, molette pour la taille"] = "Drag to move, scroll to resize", ["Paroles à côté"] = "Lyrics beside", ["Tout au centre"] = "All centered", ["Paroles en grand"] = "Big lyrics", ["Pochette en grand"] = "Big cover", ["Coins arrondis"] = "Rounded", ["Carrée"] = "Square", ["Ronde"] = "Round", ["Pochette floue"] = "Blurred cover", ["Dégradé de couleurs"] = "Color gradient", ["Couleur unie"] = "Solid color", ["Noir"] = "Black", ["Moderne"] = "Modern", ["Élégante"] = "Elegant", ["Machine à écrire"] = "Typewriter", ["Manuscrite"] = "Handwritten", ["Épaisse"] = "Heavy", ["Perso"] = "Custom", ["Alignement"] = "Alignment", ["Centre"] = "Center", ["Disposition"] = "Layout", ["Inverser gauche et droite"] = "Swap left and right", ["Déplacer les éléments"] = "Move elements", ["Tout au centre sans paroles"] = "Center without lyrics", ["Éléments affichés"] = "Visible elements", ["Titre"] = "Title", ["Artiste"] = "Artist", ["Album"] = "Album", ["Cadres en verre"] = "Glass frames", ["Tourne avec la musique"] = "Spins with the music", ["Lueur derrière"] = "Glow behind", ["Fond"] = "Background", ["Luminosité"] = "Brightness", ["Bouge lentement"] = "Slow motion", ["Bat avec les basses"] = "Beats with the bass", ["Textes"] = "Text", ["Blanc"] = "White", ["De la pochette"] = "From the cover", ["Taille du titre"] = "Title size", ["Phrases affichées"] = "Lines shown", ["Clic sur une phrase : y aller"] = "Click a line to jump to it", ["Commandes et écran"] = "Controls and screen", ["Cacher sans souris"] = "Hide when mouse is still", ["Taille des commandes"] = "Controls size", ["Garder l'écran allumé"] = "Keep the screen on", ["Personnaliser"] = "Customize", ["Sûr ? Clique encore"] = "Sure? Click again", ["Tout remettre d'origine"] = "Reset everything", ["Fermer le plein écran"] = "Close full screen", ["Échap"] = "Esc", ["Lance une musique, elle apparaîtra ici"] = "Play some music to see it here", ["Plein écran"] = "Full screen",
        ["Oui"] = "On", ["Non"] = "Off", ["Choisi"] = "Selected", ["Automatique"] = "Automatic", ["Aucun"] = "None",
        // Barre et menus
        ["Démarrer"] = "Start", ["Autres applis"] = "More apps", ["Applis en arrière-plan"] = "Background apps", ["En arrière-plan"] = "In the background", ["Afficher la barre Windows"] = "Show the Windows taskbar",
        ["{0} fenêtres"] = "{0} windows", ["Nouvelle fenêtre"] = "New window", ["Ouvrir"] = "Open", ["Ouvrir {0}"] = "Open {0}", ["Épingler"] = "Pin", ["Désépingler"] = "Unpin", ["Fermer"] = "Close", ["Fermer les {0} fenêtres"] = "Close all {0} windows", ["Réduite"] = "Minimized",
        ["Installer la version {0}"] = "Install version {0}", ["Presse-papiers"] = "Clipboard", ["Réglages"] = "Settings", ["Personnalisation"] = "Customize", ["Quitter"] = "Quit", ["Visible à l'enregistrement"] = "Visible in recordings",
        // Son, reseau, batterie
        ["Volume par appli"] = "Volume per app", ["Aucune appli n'utilise le son"] = "No app is using sound", ["Muet"] = "Muted", ["Sons du système"] = "System sounds", ["Non connecté"] = "Not connected", ["Réseau"] = "Network", ["Batterie {0}"] = "Battery {0}", ["Sur secteur"] = "Plugged in",
        // Widgets
        ["Widget"] = "Widget", ["Météo"] = "Weather", ["Horloge"] = "Clock", ["Processeur et mémoire"] = "CPU and memory", ["Processeur"] = "CPU", ["Mémoire"] = "Memory", ["Note"] = "Note", ["Minuteur"] = "Timer", ["restant"] = "left",
        ["Choisir ma ville"] = "Choose my city", ["Pas de réseau"] = "No network", ["Chargement…"] = "Loading…", ["Écrire une note"] = "Write a note", ["Ma note"] = "My note", ["Écris ici"] = "Write here", ["Enregistrer"] = "Save",
        ["Ma ville"] = "My city", ["Tape le nom de ta ville"] = "Type your city's name", ["Recherche…"] = "Searching…", ["Aucune ville trouvée"] = "No city found", ["Pas de connexion, réessaie"] = "No connection, try again",
        ["{0}°, ressenti {1}°"] = "{0}°, feels like {1}°", ["Aujourd'hui"] = "Today", ["Pas encore reçue"] = "Not received yet", ["Changer de ville"] = "Change city", ["Changer de widget"] = "Change widget",
        ["Ciel dégagé"] = "Clear", ["Peu nuageux"] = "Mostly clear", ["Nuages épars"] = "Partly cloudy", ["Couvert"] = "Overcast", ["Brouillard"] = "Fog", ["Bruine"] = "Drizzle", ["Pluie"] = "Rain", ["Neige"] = "Snow", ["Averses"] = "Showers", ["Orage"] = "Thunderstorm", ["Variable"] = "Mixed",
        ["C'est l'heure !"] = "Time's up!", ["Encore 5 minutes"] = "5 more minutes", ["Arrêter"] = "Stop", ["en minutes"] = "in minutes", ["Une minute de plus"] = "One more minute", ["Arrêter le minuteur"] = "Stop the timer", ["LMMJVSD"] = "MTWTFSS",
        ["Copie un texte, il apparaîtra ici"] = "Copy some text to see it here", ["Tout effacer"] = "Clear all",
        // Themes
        ["Thème"] = "Theme", ["Verre d'origine"] = "Original glass", ["Clair"] = "Light", ["Sombre"] = "Dark", ["Coloré"] = "Color", ["Néon"] = "Neon", ["Couleur"] = "Color", ["Intensité"] = "Strength", ["Créer un fichier à partager"] = "Create a file to share", ["Ouvrir un thème reçu"] = "Open a shared theme",
        ["Mon thème"] = "My theme", ["Sur le Bureau"] = "On the desktop", ["Impossible"] = "Failed", ["Ouvrir un thème Liquid Windows"] = "Open a Liquid Windows theme", ["Ce fichier n'est pas un thème Liquid Windows."] = "This file is not a Liquid Windows theme.",
        // Personnalisation
        ["Applis"] = "Apps", ["Aperçu des fenêtres"] = "Window previews", ["Pastilles de notification"] = "Notification badges", ["Ordre"] = "Order", ["Glisse une appli"] = "Drag an app", ["Remettre celui d'origine"] = "Reset",
        ["Taille"] = "Size", ["Déformation du verre"] = "Glass distortion", ["Flou"] = "Blur", ["Lisibilité"] = "Readability", ["Barre étirée"] = "Stretched bar", ["Titres des fenêtres"] = "Window titles", ["Tout grossit"] = "Everything grows", ["Classique, applis à gauche"] = "Classic, apps on the left", ["Largeur"] = "Width", ["Remettre en auto"] = "Reset to auto", ["Auto : tire un bord"] = "Auto: drag an edge",
        ["Flèche des applis en arrière-plan"] = "Background apps arrow", ["Effets du son"] = "Sound effects", ["Vague"] = "Wave", ["Pulsation"] = "Pulse", ["Saut des icônes"] = "Jumping icons", ["Tremblement"] = "Shake", ["Basses de la musique"] = "Music bass", ["Sons du PC"] = "PC sounds", ["Voix et mélodie"] = "Voice and melody", ["Voix"] = "Voice",
        // Lecteur
        ["Lecteur de musique"] = "Music player", ["Afficher le lecteur"] = "Show the player", ["Toujours affiché"] = "Always visible", ["Coin"] = "Corner", ["Remettre"] = "Reset", ["Gauche"] = "Left", ["Droite"] = "Right", ["Rejoint la barre"] = "Joins the bar", ["Rester en plein écran"] = "Stay in full screen", ["Mini-format au repos"] = "Mini size when idle", ["Effet de rebond"] = "Bounce effect", ["Se cacher en pause"] = "Hide when paused",
        ["Lecteur"] = "Player", ["Lecteur multimédia"] = "Media Player", ["Aucun morceau"] = "No track", ["En lecture"] = "Playing", ["Réglages du lecteur"] = "Player settings", ["Derniers morceaux"] = "Recent tracks", ["Rien pour l'instant"] = "Nothing yet", ["L'historique est désactivé"] = "History is off",
        ["Arrêt programmé"] = "Sleep timer", ["Le son baisse, puis la musique s'arrête"] = "Sound fades, then music stops", ["Annuler"] = "Cancel",
        ["Paroles"] = "Lyrics", ["Afficher les paroles"] = "Show lyrics", ["Titre, artiste, durée envoyés à LRCLIB"] = "Sends title, artist, length to LRCLIB", ["Le mot chanté grossit"] = "Sung word grows", ["Décalage"] = "Timing", ["En retard : vers la droite"] = "Late: move right", ["Remettre à zéro"] = "Reset", ["Ce morceau : chaque mot est minuté"] = "This track: every word is timed", ["Ce morceau : mots estimés"] = "This track: estimated words", ["Ce morceau : pas de paroles"] = "This track: no lyrics",
        ["Couleurs et effets"] = "Colors and effects", ["Contours de la pochette"] = "Cover-colored outline", ["Battent avec les basses"] = "Beats with the bass", ["Deux couleurs qui tournent"] = "Two rotating colors", ["Vague au nouveau morceau"] = "Wave on new track", ["Progression sur le contour"] = "Progress on the outline", ["Pochette floue en fond"] = "Blurred cover background", ["Teinte unie en fond"] = "Plain tint background", ["Vinyle qui tourne"] = "Spinning vinyl", ["Pochette qui se retourne"] = "Flipping cover", ["Égaliseur"] = "Equalizer",
        ["Annoncer le morceau"] = "Announce new tracks", ["Molette : son du lecteur"] = "Wheel: player volume", ["Tous les lecteurs"] = "All players", ["Garder les derniers morceaux"] = "Keep recent tracks",
        // Reglages et mises a jour
        ["Mises à jour automatiques"] = "Automatic updates", ["Mode jeu en plein écran"] = "Game mode in full screen", ["Historique du presse-papiers"] = "Clipboard history", ["Lancer au démarrage"] = "Start with Windows",
        ["Pas encore reliées"] = "Not connected yet", ["À jour"] = "Up to date", ["Téléchargement de la {0}…"] = "Downloading {0}…", ["Version {0} prête"] = "Version {0} ready", ["Échec, nouvel essai plus tard"] = "Failed, will try again later", ["Installation impossible"] = "Could not install",
    };
}
