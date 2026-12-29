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
        // Version 1.6 : outils, compagnons, jeux et cours
        ["Le PC peut se remettre en veille"] = "The PC can sleep again", ["Extinction dans {0}, clique pour annuler"] = "Shutting down in {0}, click to cancel", ["Le PC reste éveillé"] = "The PC stays awake", ["Étagère"] = "Shelf", ["clic droit : retirer"] = "right-click to remove", ["Lâche ici"] = "Drop here",
        ["Glisse un fichier sur la barre"] = "Drag a file onto the bar", ["Envoyer au téléphone"] = "Send to phone", ["Vider l'étagère"] = "Empty the shelf", ["Dernières captures"] = "Latest screenshots", ["Aucun fichier, ou pas de réseau"] = "No file, or no network", ["Scanne, sur le même Wi-Fi"] = "Scan it, on the same Wi-Fi",
        ["Se ferme dans {0}"] = "Closes in {0}", ["Arrêter le partage"] = "Stop sharing", ["Extinction dans {0}"] = "Shutting down in {0}", ["Éteindre le PC"] = "Shut down the PC", ["Après le téléchargement"] = "After the download", ["J'attends qu'il commence"] = "Waiting for one to start",
        ["Annuler l'extinction"] = "Cancel the shutdown", ["PC éveillé"] = "Keep awake", ["Sans limite"] = "No limit", ["Laisser le PC dormir"] = "Let the PC sleep", ["S'arrête seul à 15 % de batterie"] = "Stops by itself at 15% battery", ["Mini-fenêtre"] = "Mini window",
        ["Aucune fenêtre ouverte"] = "No open window", ["Fermer la mini-fenêtre"] = "Close the mini window", ["Outils"] = "Tools", ["Dessiner dans la buée"] = "Draw in the fog", ["Forcer la fermeture"] = "Force quit", ["bloquée"] = "frozen",
        ["Chat"] = "Cat", ["Lapin"] = "Rabbit", ["Ours"] = "Bear", ["Rien"] = "Nothing", ["Nœud papillon"] = "Bow tie", ["Lunettes"] = "Glasses",
        ["Casque"] = "Headphones", ["Couronne"] = "Crown", ["Verre"] = "Glass", ["Métal liquide"] = "Liquid metal", ["Bulle de savon"] = "Soap bubble", ["Dessine avec la souris"] = "Draw with the mouse",
        ["Remettre de la buée"] = "Fog it up again", ["À débloquer"] = "Locked", ["Mascotte"] = "Pet", ["Accessoire"] = "Accessory", ["Matière du verre"] = "Glass material", ["Île et effets"] = "Island and effects",
        ["Île d'activité"] = "Activity island", ["Place de l'île"] = "Island position", ["En haut"] = "Top", ["En bas"] = "Bottom", ["Suivre les téléchargements"] = "Follow downloads", ["Liquide au branchement"] = "Liquid when plugged in",
        ["Goutte à lancer"] = "Throwable drop", ["Fenêtres aspirées"] = "Windows sucked in", ["Succès"] = "Achievements", ["Compter le temps de jeu"] = "Track play time", ["Succès : {0}"] = "Achievement: {0}", ["Succès secret"] = "Secret achievement",
        ["À découvrir"] = "To be discovered", ["Roulette des jeux"] = "Game roulette", ["Aucun jeu trouvé (Steam, Epic, Riot)"] = "No game found (Steam, Epic, Riot)", ["Jouer à {0}"] = "Play {0}", ["Relancer"] = "Spin again", ["Lancer la roulette"] = "Spin the roulette",
        ["Semaine dernière : {0} de jeu"] = "Last week: {0} played", ["Cette semaine"] = "This week", ["Semaine dernière"] = "Last week", ["Temps de jeu"] = "Play time", ["Le compteur est désactivé"] = "Tracking is off", ["Jeux"] = "Games",
        ["Ping"] = "Ping", ["Excellent"] = "Excellent", ["Bon"] = "Good", ["Moyen"] = "Fair", ["Lent"] = "Slow", ["jusqu'à {0}"] = "until {0}",
        ["dans {0} min"] = "in {0} min", ["Prochain cours"] = "Next class", ["Aucun cours"] = "No class", ["ces deux semaines"] = "in the next two weeks", ["Emploi du temps"] = "Timetable", ["Copie ton lien iCal, puis colle-le"] = "Copy your iCal link, then paste it",
        ["Coller le lien"] = "Paste the link", ["Retirer l'emploi du temps"] = "Remove the timetable", ["Lien non reconnu"] = "Link not recognized", ["Ajouter"] = "Add", ["Horloge liquide"] = "Liquid clock", ["Premier lancer"] = "First throw",
        ["Lance la goutte"] = "Throw the drop", ["Flipper"] = "Pinball", ["Fais rebondir la goutte 100 fois"] = "Bounce the drop 100 times", ["Plafond"] = "Ceiling", ["Touche le haut de l'écran avec la goutte"] = "Hit the top of the screen with the drop", ["Bon gardien"] = "Good keeper",
        ["Caresse la mascotte 50 fois"] = "Stroke the pet 50 times", ["Désolé"] = "Sorry", ["Réveille la mascotte la nuit"] = "Wake the pet up at night", ["Doigt froid"] = "Cold finger", ["Dessine dans la buée"] = "Draw in the fog", ["Rangé"] = "Tidy",
        ["Pose 20 fichiers sur l'étagère"] = "Put 20 files on the shelf", ["Sans fil"] = "Wireless", ["Envoie un fichier à ton téléphone"] = "Send a file to your phone", ["Bien vu"] = "Well spotted", ["Glisse une capture hors de la barre"] = "Drag a screenshot out of the bar", ["Toujours devant"] = "Always on top",
        ["Ouvre une mini-fenêtre"] = "Open a mini window", ["Le hasard décide"] = "Luck decides", ["Lance la roulette 10 fois"] = "Spin the roulette 10 times", ["Bien installé"] = "Settled in", ["Joue 10 heures"] = "Play for 10 hours", ["Vétéran"] = "Veteran",
        ["Joue 100 heures"] = "Play for 100 hours", ["Dehors"] = "Outside", ["Une semaine sans jouer"] = "A week without playing", ["Plein"] = "Full", ["Charge la batterie à 100 %"] = "Charge the battery to 100%", ["Sur le fil"] = "Close call",
        ["Branche le PC sous 5 %"] = "Plug in the PC below 5%", ["Couche-tard"] = "Night owl", ["Programme l'extinction après minuit"] = "Schedule a shutdown after midnight", ["À l'heure"] = "On time", ["Ajoute ton emploi du temps"] = "Add your timetable", ["Réseau parfait"] = "Perfect network",
        ["Un ping sous 10 ms"] = "A ping under 10 ms", ["Décorateur"] = "Decorator", ["Essaie tous les thèmes"] = "Try every theme",
        // 2.0 : notifications et « Ne pas deranger »
        ["Ne pas déranger"] = "Do not disturb", ["Notifications"] = "Notifications", ["Notification"] = "Notification", ["Afficher dans l'île"] = "Show in the island",
        ["Windows refuse l'accès"] = "Windows denies access", ["Autoriser"] = "Allow", ["Windows ne répond pas, j'attends"] = "Windows isn't responding, waiting", ["Couper les bulles de Windows"] = "Turn off Windows pop-ups",
        ["Me le rappeler avant de quitter"] = "Remind me before quitting", ["Montrer le texte"] = "Show the text", ["Durée"] = "Duration", ["Son de l'île"] = "Island sound",
        ["Coupé"] = "Off", ["Choisir les applis"] = "Choose apps", ["Jusqu'à {0}"] = "Until {0}", ["Jusqu'à demain"] = "Until tomorrow",
        ["Reprendre maintenant"] = "Resume now", ["Tous les jours, à heures fixes"] = "Every day, at set times", ["Début"] = "Start", ["Fin"] = "End",
        ["Pendant un jeu ou un film"] = "During a game or a movie", ["Applis autorisées"] = "Allowed apps", ["Jamais"] = "Never", ["Toujours"] = "Always",
        ["Elles arrivent avec leurs messages"] = "They show up with their messages", ["Toujours : passe aussi au calme"] = "Always: gets through quiet times too", ["Avant de quitter"] = "Before quitting", ["Les bulles de Windows sont coupées"] = "Windows pop-ups are turned off",
        ["Les remettre"] = "Turn them back on", ["Nouvelle notification"] = "New notification", [", {0} messages"] = ", {0} messages", ["{0} : {1}"] = "{0}: {1}",
        [" : {0}"] = ": {0}", ["{0} notification en attente"] = "{0} notification waiting", ["{0} notifications en attente"] = "{0} notifications waiting", ["{0} ne passera plus dans l'île"] = "{0} won't show in the island anymore",
        // 2.0 : Windows et partage de style
        ["Marche/arrêt"] = "Power", ["Éteindre"] = "Shut down", ["Redémarrer"] = "Restart", ["Mettre en veille"] = "Sleep",
        ["Veille prolongée"] = "Hibernate", ["Verrouiller"] = "Lock", ["Se déconnecter"] = "Sign out", ["Extinction programmée"] = "Scheduled shutdown",
        ["Bureau et fenêtres"] = "Desktop and windows", ["Afficher le Bureau"] = "Show the desktop", ["Toutes les fenêtres"] = "All windows", ["Nouveau bureau"] = "New desktop",
        ["Bureau précédent"] = "Previous desktop", ["Bureau suivant"] = "Next desktop", ["Capture d'écran"] = "Screenshot", ["Projeter l'écran"] = "Project the screen",
        ["Diffuser vers un écran"] = "Cast to a screen", ["Emojis"] = "Emojis", ["Clavier : changer de langue"] = "Keyboard: switch language", ["Gestionnaire des tâches"] = "Task Manager",
        ["Paramètres de Windows"] = "Windows Settings", ["Explorateur de fichiers"] = "File Explorer", ["Recherche Windows"] = "Windows Search", ["Exécuter"] = "Run",
        ["Notifications de Windows"] = "Windows notifications", ["Applis installées"] = "Installed apps", ["Alimentation"] = "Power and battery", ["Date et heure"] = "Date and time",
        ["Retirer une clé USB"] = "Remove a USB drive", ["Gestionnaire de périphériques"] = "Device Manager", ["Gestion des disques"] = "Disk Management", ["À propos du PC"] = "About this PC",
        ["Réglages de la barre"] = "Bar settings", ["Son"] = "Sound", ["Sortie, applis"] = "Output, apps", ["Recherche des sorties…"] = "Looking for outputs…",
        ["Paramètres du son"] = "Sound settings", ["Réseau et Bluetooth"] = "Network and Bluetooth", ["Choisir un réseau"] = "Choose a network", ["Appareils Bluetooth"] = "Bluetooth devices",
        ["Mode avion"] = "Airplane mode", ["Partage de connexion"] = "Mobile hotspot", ["Ouvrir en administrateur"] = "Run as administrator", ["Réduire"] = "Minimize",
        ["Récents"] = "Recent", ["Quitter Liquid Windows"] = "Quit Liquid Windows", ["Partager mon style"] = "Share my style", ["Partager"] = "Share",
        ["Barre et grand lecteur"] = "Bar and big player", ["La barre"] = "The bar", ["Le grand lecteur"] = "The big player", ["Copier le code"] = "Copy the code",
        ["Copié"] = "Copied", ["Créer un fichier"] = "Create a file", ["Rien de personnel n'est dedans"] = "Nothing personal is inside", ["Style reçu"] = "Received style",
        ["Coller un code"] = "Paste a code", ["Ouvrir un fichier"] = "Open a file", ["Revenir à mon style d'avant"] = "Go back to my previous style", ["Mon style"] = "My style",
        ["Ouvrir un style Liquid Windows"] = "Open a Liquid Windows style", ["Style"] = "Style", ["Style non reconnu"] = "Style not recognized", ["Tout appliquer"] = "Apply everything",
        ["Appliquer à la barre"] = "Apply to the bar", ["Appliquer au grand lecteur"] = "Apply to the big player", ["Tu pourras revenir en arrière"] = "You can go back afterwards", ["Partager ce style"] = "Share this style",
        ["Presse-papiers occupé"] = "Clipboard is busy", ["Terminal (administrateur)"] = "Terminal (administrator)", ["Code copié"] = "Code copied", ["Style appliqué"] = "Style applied", ["Style d'avant remis"] = "Previous style restored",
    };
}
