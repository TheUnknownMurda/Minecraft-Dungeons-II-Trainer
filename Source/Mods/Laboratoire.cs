using System.Collections.Concurrent;
using System.Globalization;
using DungeonsTrainer.Moteur;

namespace DungeonsTrainer.Mods;

/// <summary>Valeur interne du personnage, affichée et modifiable dans le Labo.</summary>
public sealed class Valeur(string id, string titre) : Observable
{
    public string Id => id;
    public string Titre => titre;
    float _actuel = float.NaN; public float Actuel { get => _actuel; set { if (Poser(ref _actuel, value)) Signaler(nameof(Texte)); } }
    public string Texte => float.IsNaN(_actuel) ? "–" : _actuel.ToString("0.###");
    bool _bloque; public bool Bloque { get => _bloque; set => Poser(ref _bloque, value); }
    string _saisie = ""; public string Saisie { get => _saisie; set => Poser(ref _saisie, value); }
}

/// <summary>Garde bloquées les valeurs choisies dans le Labo, comme un mod ordinaire.</summary>
public sealed class Laboratoire : Mod
{
    readonly ConcurrentDictionary<string, float> _voulus = []; readonly HashSet<string> _poses = [];
    public override bool Actif => !_voulus.IsEmpty;
    public bool EstBloque(string id) => _voulus.ContainsKey(id);
    public void Bloquer(string id, float v) { if (Verrouille) return; _voulus[id] = v; Changer(); }
    public void Liberer(string id) { if (_voulus.TryRemove(id, out _)) Changer(); }
    public override void Declencher() => Eteindre();
    public override void Eteindre() { if (_voulus.IsEmpty) return; _voulus.Clear(); Changer(); }

    internal override void Synchroniser(Jeu j, long t)
    {
        if (!AFaire && t < Prochain) return;
        AFaire = false; Prochain = t + 150;
        foreach (string id in _poses.Where(x => !_voulus.ContainsKey(x)).ToList()) { j.Rendre(id); _poses.Remove(id); }
        foreach (var (id, v) in _voulus) if (j.AttributExiste(id)) { j.Imposer(id, v); _poses.Add(id); }
    }

    public override string? Sauver() => Actif ? string.Join(';', _voulus.Select(x => x.Key + "=" + x.Value.ToString(CultureInfo.InvariantCulture))) : null;
    public override void Charger(string v)
    {
        if (Verrouille) return;
        foreach (var p in v.Split(';')) if (p.Split('=') is [var id, var n] && float.TryParse(n, CultureInfo.InvariantCulture, out float f)) _voulus[id] = f;
        Changer();
    }
    public override string Resume => _voulus.Count == 1 ? Tr("1 valeur bloquée") : Trf($"{_voulus.Count} valeurs bloquées");

    static readonly Dictionary<string, string> Titres = new()
    {
        ["Health"] = "Vie", ["HealthMax"] = "Vie maximale", ["Level"] = "Niveau", ["XP"] = "Expérience", ["Emeralds"] = "Émeraudes", ["SpringStone"] = "Éclats d'écho", ["EnchantmentPoints"] = "Points d'enchantement", ["Souls"] = "Âmes", ["SoulsMax"] = "Âmes maximum",
        ["MovementSpeed"] = "Vitesse de base", ["MovementSpeedMultiplier"] = "Vitesse (multiplicateur)", ["MovementGravity"] = "Gravité du personnage", ["GravityScale"] = "Gravité (échelle)", ["AirControl"] = "Contrôle en l'air", ["JumpVerticalMultiplier"] = "Saut en hauteur", ["JumpHorizontalMultiplier"] = "Saut en longueur",
        ["RollCharges"] = "Roulades prêtes", ["RollChargesMax"] = "Roulades maximum", ["RollCooldown"] = "Recharge de la roulade", ["InteractionRange"] = "Portée d'interaction", ["BaseDamageMultiplier"] = "Dégâts (multiplicateur)", ["MeleeDamageMultiplier"] = "Dégâts de mêlée", ["RangedDamageMultiplier"] = "Dégâts à distance",
        ["ArtifactDamageMultiplier"] = "Dégâts des artefacts", ["ElementalDamageMultiplier"] = "Dégâts élémentaires", ["FireDamageMultiplier"] = "Dégâts de feu", ["IceDamageMultiplier"] = "Dégâts de givre", ["LightningDamageMultiplier"] = "Dégâts de foudre", ["PoisonDamageMultiplier"] = "Dégâts de poison", ["SoulDamageMultiplier"] = "Dégâts d'âmes", ["BlastDamageMultiplier"] = "Dégâts d'explosion",
        ["BaseDamageResistanceMultiplier"] = "Dégâts reçus (multiplicateur)", ["KnockbackMultiplier"] = "Recul infligé", ["KnockbackResistanceMultiplier"] = "Recul reçu", ["CriticalHitChance"] = "Chance de critique", ["CriticalHitMultiplier"] = "Force des critiques", ["MeleeAttackSpeed"] = "Vitesse de mêlée", ["RangedAttackSpeed"] = "Vitesse de tir",
        ["RangedAttackAmmoCount"] = "Flèches", ["RangedAttackAmmoCountMax"] = "Flèches maximum", ["RangedAttackRechargeTime"] = "Recharge des flèches", ["MultiShotChance"] = "Chance de tir multiple", ["MultiShotAdditionalProjectiles"] = "Flèches supplémentaires", ["AdditionalRicochetTargets"] = "Ricochets", ["ArtifactCooldownMultiplier"] = "Recharge des artefacts",
        ["HealthPotionBaseCooldown"] = "Recharge de la potion", ["HealthPotionCharges"] = "Potions prêtes", ["HealthPotionChargesMax"] = "Potions maximum", ["HealthPotionHealingMultiplier"] = "Soin de la potion", ["LifeLeechMeleePercentage"] = "Vol de vie en mêlée", ["LifeLeechRangedPercentage"] = "Vol de vie à distance", ["ThornsActivationChance"] = "Chance d'épines", ["ThornsDamageMultiplier"] = "Force des épines",
        ["XPYieldMultiplier"] = "Expérience gagnée", ["DropChanceMultiplier"] = "Chance de butin", ["EmeraldDropChanceMultiplier"] = "Chance d'émeraudes", ["EmeraldIncreasePercentage"] = "Émeraudes en plus", ["DropDuplicationChance"] = "Chance de butin doublé", ["RarityBonusChance"] = "Bonus de rareté", ["LootingMultiplier"] = "Pillage",
        ["VillageMerchantRefreshCharges"] = "Renouvellements du marchand", ["VillageMerchantUpgradeLevel"] = "Niveau du marchand", ["EnchantsmithUpgradeLevel"] = "Niveau de l'enchanteur", ["OldBlacksmithUpgradeLevel"] = "Niveau du forgeron", ["CompanionDamageMultiplier"] = "Dégâts du compagnon", ["CompanionCooldownMultiplier"] = "Recharge du compagnon",
        ["ThrowableHeldCountMax"] = "Objets à lancer maximum", ["AggroMultiplier"] = "Attention des ennemis", ["SoulGathering"] = "Récolte d'âmes", ["ThreatLevelCurrent"] = "Niveau de menace", ["ThreatLevelOffset"] = "Décalage de menace"
    };
    public static string Titre(string id) => Titres.TryGetValue(id, out var t) ? Tr(t) : Catalogue.Lisible(id);
    /// <summary>Valeur assez parlante pour avoir un titre ; les autres ne sont montrées que sur demande.</summary>
    public static bool Connue(string id) => Titres.ContainsKey(id);
}
