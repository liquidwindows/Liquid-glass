using System.Globalization;
using System.Text.RegularExpressions;

namespace LiquidWindows.Core;

/// Un ordre compris : ce qu'il faut faire, avec un nombre et un nom s'il y en a.
public sealed record VoiceOrder(string Id, string Text = "", double Value = double.NaN) {
    public bool HasValue => !double.IsNaN(Value);
    /// Demande « oui » avant : on ne perd pas son travail sur un mot mal compris ou dit par une video.
    public bool Confirm => Id is "eteindre" or "redemarrer" or "deconnecter" or "fermer-tout";
}

/// Comprend les ordres dits en francais ou en anglais. Tout se passe ici, sans Internet.
public static class VoiceOrders {
    const RegexOptions O = RegexOptions.CultureInvariant;
    const string Set = @"(?:met|mets|mettre|mais|mes|regle|passe|place|fixe|set|put)", On = @"(?:active|allume|lance|met|mets|mais|demarre|ouvre|turn on|enable|start)", Off = @"(?:desactive|eteins?|eteint|etein|coupe|arrete|enleve|retire|turn off|disable|stop)", Open = @"(?:ouvre|ouvres|ouvrir|lance|lances|lancer|demarre|open|launch|start|run|va sur|va dans|go to)", Do = @"(?:fais|fait|faire|prends?|do|take|make)";
    static readonly (Regex Rule, Func<Match, string, VoiceOrder?> Make)[] Rules = Build();
    static Regex R(string s) => new(s, O);
    static double N(Match m, string g = "n") => m.Groups[g].Success && double.TryParse(m.Groups[g].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : double.NaN;
    static (Regex, Func<Match, string, VoiceOrder?>)[] Build() {
        var l = new List<(Regex, Func<Match, string, VoiceOrder?>)>(); void Add(string rule, string id) => l.Add((R(rule), (m, _) => new(id, m.Groups["t"].Success ? m.Groups["t"].Value.Trim() : "", N(m)))); void Make(string rule, Func<Match, string, VoiceOrder?> f) => l.Add((R(rule), f));
        // Reponses et politesse
        Add(@"^(?!.*\b(?:non|no|not|don t|pas|annule|annuler|cancel|laisse|attends?|wait|stop|arrete|mais|but|plus tard|later|dans)\b)(?:oui|ouais|ok|okay|d accord|vas y|confirme|je confirme|yes|yeah|sure|confirm|go ahead|do it)(?: .{0,18})?$", "oui"); Add(@"^(?:non|no|nope|annule|annuler|laisse tomber|laisse|cancel|never mind|rien)(?: (?:merci|thanks|ca|tout))?$", "non");
        // Ce qu'on dicte ou cherche passe avant tout : ses mots ne sont pas des ordres.
        Make(@"^(?:ecris|ecrit|tape|note que|write|type) (?<t>.+)$", (m, _) => new(m.Value.StartsWith("note") ? "noter" : "ecrire", m.Groups["t"].Value)); Add(@"^(?:note|prends note|take a note) (?<t>.+)$", "noter");
        Add(@"^(?:cherche|recherche|search)(?: for)? (?<t>.+?) (?:sur|on|dans) (?:youtube|you tube)$", "youtube"); Add(@"^(?:mets?|mais|lance|joue|play) (?<t>.+?) (?:sur|on) (?:youtube|you tube)$", "youtube"); Add(@"^(?:mets?|mais|lance|joue|play|cherche) (?<t>.+?) (?:sur|on) spotify$", "spotify");
        Add(@"^(?:merci|thank you|thanks)", "merci"); Add(@"^(?:tais toi|silence|chut|stop|arrete|arrete toi|quiet|shut up|be quiet)$", "silence"); Add(@"^(?:bonjour|salut|coucou|hello|hey|bonsoir|good (?:morning|evening)|hi)\b", "bonjour"); Add(@"(?:comment (?:ca va|vas tu|tu vas|allez vous)|ca va|how are you)", "ca-va");
        Add(@"(?:qui es tu|t es qui|tu es qui|comment tu t appelles|quel est ton nom|who are you|your name)", "qui"); Add(@"(?:que (?:sais|peux) tu faire|qu est ce que tu (?:sais|peux) faire|tu (?:sais|peux) faire quoi|aide moi|liste des commandes|what can you do|^help$|^aide$)", "aide"); Add(@"^(?:repete|redis|repeat|say (?:it|that) again)", "repete");
        Add(@"(?:raconte|dis|tell).{0,12}(?:blague|joke)", "blague"); Add(@"(?:pile ou face|lance une piece|flip a coin)", "piece"); Add(@"(?:lance|jette|roll).{0,8}(?:de|des|dice|die)$", "de");
        // Enregistrer l'ecran
        Make(@"\b(?:clip|clippe|clipe|clips|enregistre|sauvegarde|garde|save|record|capture)(?:r)?(?:.{0,20}?(?<n>\d+) (?:dernieres? |last )?(?<u>seconde|minute|second)s?|.{0,16}?(?:derniere|dernier|ce moment|cette action|last|that|ca\b))", (m, _) => new("clip", "", double.IsNaN(N(m)) ? double.NaN : N(m) * (m.Groups["u"].Value == "minute" ? 60 : 1))); Add(@"^(?:clip|clippe|clipe|clip ca|clip it|fais un clip|fait un clip|make a clip)$", "clip");
        Make(@"^" + Off + @".{0,14}(?:replay|clips?|enregistrement|rediffusion)", (_, _) => new("replay-non")); Make(@"^" + On + @".{0,14}(?:replay|clips?|enregistrement|rediffusion)", (_, _) => new("replay-oui"));
        Add(@"(?:capture|screenshot|copie|photo).{0,4}(?:d |de l )?(?:ecran|screen)|screenshot", "capture");
        // Extinction et session
        Make(@"annule.{0,12}(?:extinction|arret)|cancel.{0,12}shutdown", (_, _) => new("extinction-non"));
        Make(@"^(?:eteins?|eteint|etein|arrete|shut ?down|turn off|power off).{0,10}(?:pc|ordi|ordinateur|computer|machine|tout)\b", (m, s) => When(s) is { } w ? new("extinction", "", w) : Later(s) ? new("extinction-quand") : new("eteindre")); Make(@"^(?:shut ?down|eteins? le|eteint le)$", (_, _) => new("eteindre"));
        Make(@"\b(?:redemarre|reboot|restart).{0,10}(?:pc|ordi|ordinateur|computer|machine)|^(?:redemarre|reboot|restart)$", (_, s) => new(Later(s) ? "delai-non" : "redemarrer")); Make(@"\b(?:mets?|mais|passe|put|go).{0,16}(?:en veille|to sleep)|^(?:veille|sleep)$", (_, s) => new(Later(s) ? "delai-non" : "veille")); Make(@"\b(?:verrouille|verouille|lock)\b", (_, s) => new(Later(s) ? "delai-non" : "verrouiller")); Add(@"\bdeconnecte (?:.{0,8}\b)?(?:moi|session)\b|^ferme (?:la |ma )?session\b|^(?:sign|log) (?:me )?out$", "deconnecter");
        Make(@"(?:reste|garde|laisse|keep).{0,16}(?:allume|eveille|awake)", (_, _) => new("eveille-oui"));
        // Minuteur, heure, date
        Make(@"(?:annule|arrete|coupe|enleve|cancel|stop).{0,12}(?:minuteur|minuterie|compte a rebours|timer|alarme)", (_, _) => new("minuteur-non")); Make(@"(?:combien|reste|left|how (?:long|much)).{0,24}(?:minuteur|minuterie|timer|temps)", (_, _) => new("minuteur-reste"));
        Make(@"(?:minuteur|minuterie|compte a rebours|timer|reveille|rappelle|previens|remind|alarme)", (_, s) => At(s) is { } c ? new("minuteur-heure", "", c) : Span(s) is { } t ? new("minuteur", "", t) : Clock(s) is { } h ? new("minuteur-heure", "", h) : new("minuteur"));
        Add(@"(?:quelle? (?:heure|h)\b|l heure qu il est|il est quelle heure|what time|the time)", "heure"); Add(@"(?:quel jour|quelle date|la date|on est quel jour|what day|what date|the date)", "date"); Add(@"(?:meteo|quel temps|temps qu il fait|temperature dehors|il fait (?:combien|chaud|froid)|weather|va t il pleuvoir|il va pleuvoir|parapluie)", "meteo");
        Add(@"(?:batterie|battery)", "batterie"); Add(@"(?:etat du (?:pc|systeme)|tableau de bord|diagnostic|system status|dashboard|rapport)", "tableau");
        // Luminosite et son
        Make(@"(?:luminosite|brightness|ecran plus (?:clair|sombre|lumineux))", (_, s) => Level("lum", s, @"clair|lumineux|monte|montre|augmente|plus|up|raise|increase", @"sombre|baisse|diminue|moins|down|lower|decrease|reduce"));
        Make(@"(?:remet|remets|reactive|retablis|unmute|rends?).{0,14}(?:son|volume|sound)?$", (m, s) => R(@"unmute|son|sound|volume").IsMatch(s) && !R(@"\d").IsMatch(s) ? new("son-oui") : null);
        Make(@"(?:coupe|couper|mute|muet|sourdine|desactive|eteins?).{0,10}(?:micro\b|microphone|mic\b)", (_, _) => new("micro-non")); Make(@"^(?:coupe|couper|mute|desactive|eteins?)(?: (?:le|the))?(?: (?:son|volume|sound))?$|\b(?:muet|sourdine)\b", (_, _) => new("son-non"));
        Make(@"(?:volume|son|sound)(?: (?:de|du|d|of))? (?<t>(?!a\b|au\b|to\b|\d)[a-z][a-z0-9 ]*?) (?:a|au|to) (?<n>\d+)|(?:monte|baisse|met|mets|set|turn) (?<t>(?!le\b|la\b|un\b|du\b|the\b|a\b|volume|son\b)[a-z][a-z0-9 ]*?) (?:a|au|to) (?<n>\d+)(?: pour cent| percent)?$", (m, _) => new("son-appli", m.Groups["t"].Value.Trim(), N(m)));
        Make(@"(?:volume|\bson\b|sound|plus fort|moins fort|louder|quieter|\bsens\b.*pour cent)", (_, s) => R(@"musique suivante").IsMatch(s) ? null : Level("son", s, @"monte|montre|augmente|plus|up|louder|raise|increase|fort", @"baisse|diminue|moins|down|quieter|lower|decrease|reduce"));
        // Musique
        Add(@"(?:suivante?|prochaine|next|skip|passe (?:la|cette) (?:musique|chanson))", "suivant"); Add(@"(?:precedente?|d avant|previous|go back)", "precedent"); Add(@"(?:c est quoi|quelle est|quel est|qu est ce que c est|what s?).{0,14}(?:musique|chanson|titre|morceau|song|playing)", "titre");
        Add(@"(?:mets?|mais|met) (?:en )?pause|^pause|(?:arrete|coupe|stoppe|stop|pause).{0,6}(?:musique|chanson|music|song|video)", "pause"); Add(@"^(?:play|lecture|reprends?|resume)|(?:mets?|mais|met|lance|joue|relance|remets?|play|reprends?).{0,10}(?:musique|chanson|music)$", "lecture"); Add(@"(?:lecture )?aleatoire|shuffle", "melange");
        Add(@"(?:affiche|montre|ouvre|show|open).{0,8}(?:paroles|lyrics)", "paroles"); Add(@"(?:grand lecteur|musique en plein ecran|lecteur en grand|full ?screen player)", "grand-lecteur");
        // Reseau, notifications, modes
        Make(@"\bwi ?fi\b", (_, s) => R(Off).IsMatch(s) ? new("wifi-non") : R(On).IsMatch(s) ? new("wifi-oui") : new("reseau")); Make(@"\bbluetooth\b", (_, s) => R(Off).IsMatch(s) ? new("bluetooth-non") : new("bluetooth-oui"));
        Make(@"(?:ne pas deranger|deranger?|derange|do not disturb|mode silencieux)", (_, s) => R("desactive|arrete|enleve|quitte|turn off|disable").IsMatch(s) ? new("calme-non") : new("calme-oui", "", At(s) is { } c ? -1 - c : Span(s) ?? double.NaN)); Add(@"(?:notifications?|messages? (?:non lus?|recus?)|j ai (?:recu|des messages)|unread)", "notifications");
        Make(@"mode (?<t>jeu|gaming|cinema|film|nuit|travail|concentration|focus|game|movie|night|work)", (m, s) => R(@"\b(?:desactive|arrete|quitte|enleve|coupe|sors|stop|turn off|disable|exit|leave)\b").IsMatch(s) ? new("calme-non") : new("mode", m.Groups["t"].Value switch { "gaming" or "game" => "jeu", "film" or "movie" => "cinema", "night" => "nuit", "concentration" or "focus" or "work" => "travail", var t => t })); Add(@"^(?:bonne nuit|good night)", "nuit");
        // Fenetres
        Add(@"(?:affiche|montre|show|va sur|retour).{0,8}(?:bureau|desktop)", "bureau"); Add(@"(?:ferme|close).{0,6}(?:tout|toutes|all|everything)", "fermer-tout"); Add(@"(?:reduis|minimise|cache|minimize|hide).{0,14}(?:fenetre|ca\b|window|appli|it$|this)|^(?:reduis|minimise|minimize)$", "reduire"); Add(@"(?:agrandis|maximise|plein ecran|maximize).{0,14}", "agrandir");
        Add(@"(?:fenetre|mets?|snap).{0,12}(?:a gauche|left)", "gauche"); Add(@"(?:fenetre|mets?|snap).{0,12}(?:a droite|right)", "droite"); Add(@"(?:ferme|close)(?: (?:la|cette|the|this))? (?:fenetre|window|ca)$|^(?:ferme|close)$", "fermer-fenetre"); Add(@"(?:toutes les fenetres|change de fenetre|all windows|switch window)", "fenetres");
        // Mascotte et jeux
        Add(@"\bpong\b", "pong"); Add(@"(?:joue|play).{0,14}(?:balle|ball|chat|cat)|fais jouer", "balle"); Add(@"(?:choisis|roulette).{0,10}(?:jeu|game)|a quoi (?:je|on) joue", "roulette");
        // Ecrire
        Add(@"^(?:copie|copier|copy)(?: ca| this)?$", "copier"); Add(@"^(?:colle|coller|paste)(?: ca| this)?$", "coller");
        // Theme
        Make(@"(?:verre|couleur|theme|barre|glass|color|colour).{0,16}?\b(?<t>rouge|orange|jaune|vert|bleu|violet|rose|neon|clair|sombre|normal|red|yellow|green|blue|purple|pink|light|dark)\b", (m, _) => new("couleur", m.Groups["t"].Value));
        // Chercher
        Add(@"^(?:cherche|recherche|google|search|look up)(?: for| moi)? (?<t>.+?)(?: (?:sur|on) (?:google|internet|le web|the web))?$", "chercher");
        Make(@"^(?:combien (?:font|fait|ca fait)|calcule|how much is|calculate|what s?) (?<t>.*\d.*)$", (m, _) => Sum(m.Groups["t"].Value) is { } v ? new("calcul", m.Groups["t"].Value, v) : null);
        Add(@"^(?:c est quoi|qu est ce qu(?:e|un|une)?(?: c est que?)?|c est qui|qui (?:est|etait)|definis|parle moi d(?:e|u|es)?|who (?:is|was)|what is|tell me about) (?<t>.{2,})$", "question");
        // Applis, a la fin : « ouvre » se dit de tout
        Make(@"^(?:ferme|quitte|close|quit|exit) (?:moi )?(?:l appli |le |la |les |the )?(?<t>.+)$", (m, _) => new("fermer", m.Groups["t"].Value)); Make(@"^" + Open + @" (?:l appli |l application |moi |le jeu |le |la |les |l |the |mes |mon |ma )*(?<t>.+)$", (m, _) => new("ouvrir", m.Groups["t"].Value)); Make(@"^ouvre ?(?<t>.{3,})$", (m, _) => new("ouvrir", m.Groups["t"].Value.TrimStart('s', ' ')));
        return l.ToArray();
    }
    static VoiceOrder Level(string id, string s, string up, string down) {
        var m = R(@"(?<by>de |by )?(?<n>\d+)").Match(s); double v = m.Success ? double.Parse(m.Groups["n"].Value, CultureInfo.InvariantCulture) : double.NaN; bool plus = R(@"\b(?:" + up + @")\b").IsMatch(s), minus = R(@"\b(?:" + down + @")\b").IsMatch(s);
        if (R(@"\b(?:a fond|maximum|max|au max)\b").IsMatch(s)) return new(id, "", minus && !plus ? (id == "lum" ? 10 : 5) : 100); if (R(@"\b(?:minimum|mini)\b").IsMatch(s)) return new(id, "", id == "lum" ? 10 : 5); if (R(@"\bmoitie\b|\bhalf\b").IsMatch(s)) return new(id, "", 50);
        if (m.Success && !(m.Groups["by"].Success && (plus || minus))) return new(id, "", Math.Clamp(v, 0, 100)); double step = m.Success ? v : 10; return minus ? new(id + "-moins", "", step) : plus ? new(id + "-plus", "", step) : new(id + "-niveau");
    }
    /// Duree en secondes : « 1 heure et demie », « 2 minutes 30 ».
    public static double? Span(string s) {
        if (R(@"\bquart d heure\b").IsMatch(s)) return R(@"trois quart|3 quart").IsMatch(s) ? 2700 : 900; if (R(@"\b(?:demi|demie) heure\b|\bhalf an hour\b").IsMatch(s)) return 1800;
        double t = 0; bool any = false; foreach (Match m in R(@"\b(?<n>\d+(?:\.\d+)?) (?<u>seconde|second|sec|s|minute|min|mn|heure|hour|h|jour|day)s?\b(?<h> et demie?| and a half)?(?: (?<r>\d{1,2})\b(?! (?:seconde|second|sec|s|minute|min|mn|heure|hour|h)s?\b))?").Matches(s)) {
            double k = m.Groups["u"].Value switch { "seconde" or "second" or "sec" or "s" => 1, "minute" or "min" or "mn" => 60, "heure" or "hour" or "h" => 3600, _ => 86400 }; t += N(m) * k + (m.Groups["h"].Success ? k / 2 : 0) + (m.Groups["r"].Success && k > 1 ? N(m, "r") * k / 60 : 0); any = true;
        }
        return any && t > 0 ? t : null;
    }
    /// Heure du jour en minutes : « a 23 heures 30 », « a midi ».
    public static double? Clock(string s) {
        if (R(@"\ba midi\b|\bat noon\b").IsMatch(s)) return 720; if (R(@"\ba minuit\b|\bat midnight\b").IsMatch(s)) return 0;
        var m = R(@"\b(?:a|at) (?<n>\d{1,2})(?: (?:heures?|h|o clock))?(?: (?<r>\d{1,2}|et demie?|et quart))?(?: (?<p>pm|p m))?\b").Match(s); if (!m.Success) return null; double h = N(m); if (m.Groups["p"].Success && h < 12) h += 12; if (h > 23) return null;
        return h * 60 + (m.Groups["r"].Value switch { "" => 0, "et quart" => 15, "et demi" or "et demie" => 30, var r => Math.Min(59, double.Parse(r, CultureInfo.InvariantCulture)) });
    }
    /// Un delai est demande, compris ou non : ne surtout pas agir tout de suite.
    static bool Later(string s) => R(@"\b(?:dans|in|d ici|apres|after)\b").IsMatch(s) || When(s) is not null;
    /// « a 7 heures » est une heure de la journee, pas sept heures d'attente.
    static double? At(string s) => R(@"\b(?:a|at|jusqu a|until) \d{1,2} (?:heures?|h|o clock|pm|p m)\b").IsMatch(s) ? Clock(s) : null;
    /// Dans combien de secondes : « dans une heure » ou « a 23 heures ». `now` : minutes depuis minuit.
    static double? When(string s) => R(@"\b(?:dans|in|d ici)\b").IsMatch(s) ? Span(s) : Clock(s) is { } c ? -1 - c : null;
    /// Heure demandee (voir `When`) en secondes a attendre.
    public static double Wait(double value, DateTime now) { if (value >= 0) return value; double at = -1 - value, d = at * 60 - now.TimeOfDay.TotalSeconds; return d <= 0 ? d + 86400 : d; }
    /// Calcul simple, avec les priorites : 3 fois 4 plus 2.
    public static double? Sum(string s) {
        s = R(@"\b(?:pour cent|percent) (?:de|of)\b").Replace(s, "/ 100 *"); s = R(@"\b(?:divise|divided)(?: par| by)?\b").Replace(s, "/"); s = R(@"\b(?:fois|multiplie(?: par)?|times|x)\b").Replace(s, "*"); s = R(@"\b(?:plus|and)\b").Replace(s, "+"); s = R(@"\b(?:moins|minus)\b").Replace(s, "-");
        var t = R(@"\d+(?:\.\d+)?|[-+*/]").Matches(s).Select(m => m.Value).ToList(); if (R(@"[a-z]").IsMatch(R(@"\b(?:egale?|ca fait|equals?)\b").Replace(s, "")) || t.Count < 3 || t.Count % 2 == 0) return null;
        for (int i = 0; i < t.Count; i++) if (i % 2 == 0 != char.IsDigit(t[i][0])) return null; var v = new List<double> { P(t[0]) }; static double P(string x) => double.Parse(x, CultureInfo.InvariantCulture);
        for (int i = 1; i < t.Count; i += 2) { double x = P(t[i + 1]); switch (t[i]) { case "*": v[^1] *= x; break; case "/": if (x == 0) return null; v[^1] /= x; break; case "-": v.Add(-x); break; default: v.Add(x); break; } } return v.Sum();
    }
    static readonly Regex Polite = R(@"^(?:(?:s il (?:te|vous) plait|stp|please|alors|bon|euh|eh|et|dis|ok|tu peux|peux tu|tu pourrais|pourrais tu|est ce que tu peux|je veux que tu|je voudrais que tu|il faut que tu|can you|could you|would you) )+|(?: (?:s il (?:te|vous) plait|stp|please|merci|maintenant|now))+$");
    /// « un minute heure » : le minuteur, tel qu'il est parfois entendu.
    static readonly Regex Mended = R(@"\bminute heure\b|\bminutes heures?\b|\bminute eur\b");
    /// Comprend une phrase deja debarrassee du nom ; null si rien ne correspond.
    static readonly Regex SoundWord = new(@"\b(monte|baisse|augmente|diminue|coupe|remets|mets) (le|du) (?:saune|sonne|somme|sons|sont|saum|zone)\b", RegexOptions.Compiled);
    public static VoiceOrder? Parse(string heard, IEnumerable<HeardAs>? learned = null) {
        string s = SoundWord.Replace(Mended.Replace(Words.Clean(heard), "minuteur"), "$1 $2 son"); if (learned is not null) foreach (var h in learned) if (Words.Like(Words.Clean(h.Heard), s) > 0.9f) { s = Words.Clean(h.Means); break; }
        s = Polite.Replace(s, ""); if (s.Length == 0) return null; foreach (var (rule, make) in Rules) { var m = rule.Match(s); if (m.Success && make(m, s) is { } o) return o; } return null;
    }
}
