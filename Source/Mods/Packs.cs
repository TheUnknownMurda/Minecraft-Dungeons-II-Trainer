namespace DungeonsTrainer.Mods;

/// <summary>Ensemble de mods prêts à jouer, allumé ou éteint d'un seul geste.</summary>
public sealed class Pack : Observable
{
    public required string Nom { get; init => field = Tr(value); }
    public required string Icone { get; init; }
    public required string Aide { get; init => field = Tr(value); }
    public required Dictionary<string, string> Valeurs { get; init; }
    ListeMods _liste = null!;

    public bool Actif => Valeurs.Keys.All(id => _liste[id].Actif);
    /// <summary>Au moins un de ses mods demande d'être l'hôte.</summary>
    public bool Verrouille => Valeurs.Keys.Any(id => _liste[id].Verrouille);
    public IEnumerable<Mod> Mods => Valeurs.Keys.Select(id => _liste[id]);
    public string Contenu => string.Join("\n", Valeurs.Keys.Select(id => _liste[id].Nom));

    public Pack Lier(ListeMods l)
    {
        _liste = l;
        foreach (var id in Valeurs.Keys) { l[id].Change += _ => Signaler(nameof(Actif)); l[id].PropertyChanged += (_, e) => { if (e.PropertyName == nameof(Mod.Verrouille)) Signaler(nameof(Verrouille)); }; }
        return this;
    }

    public void Basculer()
    {
        if (Verrouille) return;
        bool etat = Actif;
        foreach (var (id, v) in Valeurs) if (etat) _liste[id].Eteindre(); else _liste[id].Charger(v);
    }

    public static Pack[] Tous(ListeMods l) =>
    [
        new Pack { Nom = "Dieu tranquille", Icone = "bouclier", Aide = "Rien ne te touche, tout tombe d'un coup.", Valeurs = new() { ["invincible"] = "1", ["un_coup"] = "1", ["fleches"] = "1", ["ames"] = "1", ["artefacts"] = "1", ["roulades"] = "1" } }.Lier(l),
        new Pack { Nom = "Coup de pouce", Icone = "coeur", Aide = "Le jeu garde son défi, en plus doux.", Valeurs = new() { ["degats_subis"] = "0.5", ["degats"] = "2", ["potions"] = "1", ["vol_vie"] = "0.1", ["xp"] = "2" } }.Lier(l),
        new Pack { Nom = "Explorateur", Icone = "boussole", Aide = "Vite, haut, loin, et sans être repéré.", Valeurs = new() { ["vitesse"] = "2", ["saut"] = "3", ["sauts"] = "1", ["ombre"] = "1", ["zoom"] = "6500", ["brouillard"] = "1" } }.Lier(l),
        new Pack { Nom = "Récolteur", Icone = "coffre", Aide = "Plus de butin et d'expérience, moins d'attente.", Valeurs = new() { ["xp"] = "10", ["chance"] = "10", ["aimant"] = "1", ["degats"] = "5", ["vitesse"] = "1.5" } }.Lier(l),
        new Pack { Nom = "Photographe", Icone = "photo", Aide = "Monde figé, écran propre, caméra libre.", Valeurs = new() { ["invincible"] = "1", ["geler"] = "1", ["vol"] = "1", ["hud"] = "1", ["camera_clavier"] = "1" } }.Lier(l),
        new Pack { Nom = "Gros bazar", Icone = "eclat", Aide = "Un géant qui fait tout exploser.", Valeurs = new() { ["taille"] = "2.5", ["cadence"] = "2.5", ["recul"] = "10", ["multitir"] = "8", ["ricochet"] = "5", ["critique"] = "1" } }.Lier(l)
    ];
}
