namespace LiquidWindows.Core;

/// `Goal` : nombre a atteindre. `Secret` : le nom reste cache jusqu'au succes. `Gift` : ce qu'il debloque.
public sealed record Trophy(string Id, string Name, string What, int Goal = 1, bool Secret = false, string? Gift = null);
public sealed class Trophies {
    public static readonly Trophy[] All = [
        new("lancer", "Premier lancer", "Lance la goutte"), new("rebond", "Flipper", "Fais rebondir la goutte 100 fois", 100, false, "lunettes"), new("haut", "Plafond", "Touche le haut de l'écran avec la goutte", 1, true),
        new("chat", "Bon gardien", "Caresse la mascotte 50 fois", 50, false, "noeud"), new("reveil", "Désolé", "Réveille la mascotte la nuit", 1, true), new("buee", "Doigt froid", "Dessine dans la buée"),
        new("etagere", "Rangé", "Pose 20 fichiers sur l'étagère", 20), new("telephone", "Sans fil", "Envoie un fichier à ton téléphone"), new("capture", "Bien vu", "Glisse une capture hors de la barre"), new("clip", "Réalisateur", "Enregistre un clip de l'écran"), new("mini", "Toujours devant", "Ouvre une mini-fenêtre"),
        new("roulette", "Le hasard décide", "Lance la roulette 10 fois", 10, false, "casque"), new("jeu10", "Bien installé", "Joue 10 heures", 600), new("jeu100", "Vétéran", "Joue 100 heures", 6000, false, "couronne"), new("pause", "Dehors", "Une semaine sans jouer", 1, true),
        new("charge", "Plein", "Charge la batterie à 100 %"), new("limite", "Sur le fil", "Branche le PC sous 5 %", 1, true), new("nuit", "Couche-tard", "Programme l'extinction après minuit", 1, true), new("cours", "À l'heure", "Ajoute ton emploi du temps"), new("ping", "Réseau parfait", "Un ping sous 10 ms", 1, true), new("theme", "Décorateur", "Essaie tous les thèmes", 5)];
    public Dictionary<string, int> Count { get; set; } = new(); public List<string> Seen { get; set; } = new();
    public static Trophy? Find(string id) => All.FirstOrDefault(t => t.Id == id);
    public int At(string id) => Count.GetValueOrDefault(id);
    public bool Has(string id) => Find(id) is { } t && At(id) >= t.Goal;
    public bool Unlocked(string gift) => All.Where(t => t.Gift == gift).All(t => Has(t.Id));
    /// Le succes, seulement au moment ou il est atteint.
    public Trophy? Add(string id, int n = 1) { if (Find(id) is not { } t || n <= 0 || Has(id)) return null; Count[id] = Math.Min(t.Goal, At(id) + n); return Has(id) ? t : null; }
    /// Pour ce qui se compte par choses differentes : chacune une seule fois.
    public Trophy? AddOnce(string id, string what) { string k = id + ":" + what; if (Seen.Contains(k)) return null; Seen.Add(k); return Add(id); }
}
