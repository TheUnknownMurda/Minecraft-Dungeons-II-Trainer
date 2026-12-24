using DungeonsTrainer.Moteur;

namespace DungeonsTrainer.Mods;

/// <summary>Tous les mods du trainer. Chacun a été vérifié dans le jeu avant d'être ajouté ici.</summary>
public sealed class ListeMods
{
    public List<Mod> Tous { get; } = [];
    public Mod this[string id] => _parId[id];
    readonly Dictionary<string, Mod> _parId = [];
    string _section = "", _groupe = "";

    void Page(string s) => _section = s;
    void Groupe(string g) => _groupe = g;
    T Ajouter<T>(T m) where T : Mod { m.Section = _section; m.Groupe = _groupe; m.Local = Locaux.Contains(m.Id); Tous.Add(m); _parId.Add(m.Id, m); return m; }

    /// <summary>Mods qui n'agissent que sur l'affichage de cet ordinateur. Tous les autres changent la partie, ce que seul son hôte peut faire.</summary>
    static readonly HashSet<string> Locaux =
    [
        "radar", "portee_radar", "vue", "zoom", "champ", "angle", "rotation", "camera_clavier", "hud", "carte", "carte_devoilee", "taille",
        "brouillard", "flou", "profondeur", "ips", "resolution", "nettete", "distance", "ombres"
    ];

    static string Fois(double v) => "×" + v.ToString(v < 10 ? "0.##" : "0");
    static string Pourcent(double v) => Trf($"{v * 100:0} %");

    readonly Interrupteur _radar, _unCoup, _vol, _fantome, _sauts, _gel, _camClavier, _hud, _carte, _ralenti, _arret;
    readonly Reglage _portee, _degats, _vitVol, _vitEnnemis, _zoom, _champ, _angle, _rotation, _vitesseJeu;
    readonly Choix _moment, _vue;

    /// <summary>Valeurs bloquées depuis la page Labo.</summary>
    public Laboratoire Labo { get; }
    /// <summary>Le brouillard de la carte du jeu, que l'on enlève aussi depuis la page Carte.</summary>
    public Interrupteur Devoilee { get; }
    public Reglage Zoom => _zoom; public Reglage Champ => _champ; public Reglage Angle => _angle; public Reglage Rotation => _rotation;

    public ListeMods()
    {
        // ======================================================== JOUEUR
        Page("Joueur");
        Groupe("Survie");
        Statut("invincible", "Invincible", "Aucun dégât. Un anneau doré entoure ton personnage.", "bouclier", "SW.Status.Invulnerable.Infinite", "god dieu immortel");
        Ajouter(new Interrupteur { Id = "vie", Nom = "Vie infinie", Aide = "La vie remonte aussitôt, sans effet visible.", Icone = "coeur", Mots = "santé hp", Periode = 80, Entretien = j => Plein(j, "Health", "HealthMax") });
        Ajouter(new Interrupteur { Id = "potions", Nom = "Potions illimitées", Aide = "La potion de soin est toujours prête.", Icone = "potion", Mots = "soin santé", Periode = 200, Entretien = j => Plein(j, "HealthPotionCharges", "HealthPotionChargesMax") });
        Ajouter(Attr("degats_subis", "Dégâts reçus", "Baisse ou augmente les coups que tu prends.", "armure", "BaseDamageResistanceMultiplier", 0.2, 3, 0.1, Pourcent, 0.2, "résistance armure défense"));
        Ajouter(new Reglage { Id = "vie_max", Nom = "Vie maximale", Aide = "Agrandit ta barre de vie.", Icone = "coeur", Min = 1, Max = 20, Pas = 0.5, Repos = 1, Favori = 5, Format = Fois, Mots = "santé hp", Appliquer = (j, v) => { float avant = j.Lire("HealthMax").Actuel; j.Multiplier("HealthMax", (float)v); if (j.Lire("HealthMax").Actuel > avant) j.Ecrire("Health", j.Lire("HealthMax").Actuel); }, Retirer = j => { j.Rendre("HealthMax"); if (j.Lire("Health").Actuel > j.Lire("HealthMax").Actuel) j.Ecrire("Health", j.Lire("HealthMax").Actuel); } });
        Ajouter(new Reglage { Id = "vol_vie", Nom = "Vol de vie", Aide = "Tes coups te soignent.", Icone = "coeur", Min = 0, Max = 1, Pas = 0.05, Repos = 0, Favori = 0.5, Format = Pourcent, Mots = "soin leech", Appliquer = (j, v) => { j.Imposer("LifeLeechMeleePercentage", (float)v); j.Imposer("LifeLeechRangedPercentage", (float)v); }, Retirer = j => { j.Rendre("LifeLeechMeleePercentage"); j.Rendre("LifeLeechRangedPercentage"); } });
        Ajouter(new Reglage { Id = "epines", Nom = "Épines", Aide = "Les ennemis qui te frappent se blessent.", Icone = "epine", Min = 0, Max = 50, Pas = 1, Repos = 0, Favori = 10, Format = v => v == 0 ? Tr("aucune") : Fois(v), Mots = "thorns renvoi", Appliquer = (j, v) => { j.Imposer("ThornsActivationChance", 1); j.Imposer("ThornsDamageMultiplier", (float)v); }, Retirer = j => { j.Rendre("ThornsActivationChance"); j.Rendre("ThornsDamageMultiplier"); } });
        Ajouter(new ActionMod { Id = "soigner", Nom = "Se soigner", Aide = "Remet toute ta vie.", Icone = "coeur", Bouton = "Soigner", Mots = "santé vie", Executer = j => { j.Ecrire("Health", j.Lire("HealthMax").Actuel); return Tr("Vie remplie"); } });

        Groupe("Déplacement");
        Ajouter(Attr("vitesse", "Vitesse de course", "Cours plus vite.", "botte", "MovementSpeedMultiplier", 0.5, 5, 0.1, Fois, 2, "speed rapide", true));
        Ajouter(Attr("saut", "Hauteur de saut", "Saute par-dessus les maisons.", "saut", "JumpVerticalMultiplier", 1, 6, 0.25, Fois, 3, "jump", true));
        Ajouter(Attr("gravite", "Gravité", "Plus c'est bas, plus tu flottes.", "lune", "MovementGravity", 0.1, 2, 0.1, Fois, 0.3, "gravity poids lune planer", true));
        _sauts = Ajouter(new Interrupteur { Id = "sauts", Nom = "Sauts infinis", Aide = "Appuie sur Espace en l'air pour ressauter.", Icone = "saut", Mots = "jump air double" });
        Ajouter(new Interrupteur { Id = "roulades", Nom = "Roulades illimitées", Aide = "Plus d'attente entre deux roulades.", Icone = "roulade", Mots = "esquive dodge roll", Periode = 60, Entretien = j => Plein(j, "RollCharges", "RollChargesMax", false) });
        _vol = Ajouter(new Interrupteur { Id = "vol", Nom = "Vol libre", Aide = "Espace pour monter, Ctrl pour descendre.", Icone = "aile", Mots = "fly voler", Periode = 120, Allumer = AppliquerVol, Entretien = AppliquerVol, Retirer = FinirVol });
        _fantome = Ajouter(new Interrupteur { Id = "fantome", Nom = "Passe-muraille", Aide = "Vole à travers les murs et le sol.", Icone = "fantome", Mots = "noclip mur collision", Periode = 120, Allumer = AppliquerVol, Entretien = AppliquerVol, Retirer = FinirVol });
        _vitVol = Ajouter(new Reglage { Id = "vitesse_vol", Nom = "Vitesse de vol", Aide = "Pour le vol libre et le passe-muraille.", Icone = "aile", Min = 0.5, Max = 10, Pas = 0.5, Repos = 1, Favori = 4, Format = Fois, Mots = "fly", Appliquer = (j, v) => { if (_vol!.Allume || _fantome!.Allume) AppliquerVol(j); } });

        // ======================================================== COMBAT
        Page("Combat");
        Groupe("Attaque");
        _unCoup = Ajouter(new Interrupteur { Id = "un_coup", Nom = "Tuer en un coup", Aide = "Chaque coup est mortel, même pour les boss.", Icone = "crane", Mots = "one hit kill dégâts", Periode = 500, Allumer = AppliquerDegats, Entretien = AppliquerDegats, Retirer = AppliquerDegats });
        _degats = Ajouter(new Reglage { Id = "degats", Nom = "Dégâts infligés", Aide = "Toutes tes attaques.", Icone = "epee", Min = 1, Max = 100, Pas = 1, Repos = 1, Favori = 5, Format = Fois, Mots = "force puissance", Appliquer = (j, _) => AppliquerDegats(j), Retirer = AppliquerDegats });
        Ajouter(new Interrupteur { Id = "critique", Nom = "Critiques garantis", Aide = "Chaque coup est un coup critique.", Icone = "eclat", Mots = "crit", Allumer = j => j.Imposer("CriticalHitChance", 1), Entretien = j => j.Imposer("CriticalHitChance", 1), Retirer = j => j.Rendre("CriticalHitChance") });
        Ajouter(Attr("critique_force", "Force des critiques", "Dégâts d'un coup critique.", "eclat", "CriticalHitMultiplier", 1.5, 20, 0.5, Fois, 5, "crit"));
        Ajouter(new Reglage { Id = "cadence", Nom = "Vitesse d'attaque", Aide = "Mêlée et tir.", Icone = "eclair", Min = 1, Max = 5, Pas = 0.25, Repos = 1, Favori = 2, Format = Fois, Mots = "cadence tir mêlée", Appliquer = (j, v) => { j.Multiplier("MeleeAttackSpeed", (float)v); j.Multiplier("RangedAttackSpeed", (float)v); }, Retirer = j => { j.Rendre("MeleeAttackSpeed"); j.Rendre("RangedAttackSpeed"); } });
        Ajouter(Attr("recul", "Recul infligé", "Envoie valser les ennemis.", "poing", "KnockbackMultiplier", 1, 20, 1, Fois, 8, "knockback projection"));

        Groupe("Tir, âmes et artefacts");
        Ajouter(new Interrupteur { Id = "fleches", Nom = "Flèches illimitées", Aide = "Le carquois reste plein.", Icone = "arc", Mots = "munitions ammo", Periode = 120, Entretien = j => Plein(j, "RangedAttackAmmoCount", "RangedAttackAmmoCountMax") });
        Ajouter(new Reglage { Id = "multitir", Nom = "Tir multiple", Aide = "Flèches en plus à chaque tir.", Icone = "arc", Min = 0, Max = 15, Pas = 1, Repos = 0, Favori = 5, Format = v => v == 0 ? Tr("aucune") : "+" + v.ToString("0"), Mots = "multishot flèche", Appliquer = (j, v) => { j.Imposer("MultiShotChance", 1); j.Imposer("MultiShotAdditionalProjectiles", (float)v); }, Retirer = j => { j.Rendre("MultiShotChance"); j.Rendre("MultiShotAdditionalProjectiles"); } });
        Ajouter(new Reglage { Id = "ricochet", Nom = "Ricochets", Aide = "Tes flèches rebondissent d'un ennemi à l'autre.", Icone = "arc", Min = 0, Max = 10, Pas = 1, Repos = 0, Favori = 5, Format = v => v == 0 ? Tr("aucun") : v.ToString("0"), Mots = "rebond flèche", Appliquer = (j, v) => j.Imposer("AdditionalRicochetTargets", (float)v), Retirer = j => j.Rendre("AdditionalRicochetTargets") });
        Ajouter(new Interrupteur { Id = "ames", Nom = "Âmes illimitées", Aide = "La jauge d'âmes reste pleine.", Icone = "ame", Mots = "souls", Periode = 120, Entretien = j => Plein(j, "Souls", "SoulsMax") });
        Ajouter(new Interrupteur { Id = "artefacts", Nom = "Artefacts sans recharge", Aide = "Réutilise tes artefacts presque aussitôt.", Icone = "artefact", Mots = "cooldown", Allumer = j => j.Imposer("ArtifactCooldownMultiplier", 0.01f), Entretien = j => j.Imposer("ArtifactCooldownMultiplier", 0.01f), Retirer = j => j.Rendre("ArtifactCooldownMultiplier") });

        Groupe("Effets permanents");
        Statut("force", "Renforcement", "Augmente tes dégâts.", "epee", "SW.Status.Strength.Infinite", "force buff");
        Statut("regeneration", "Régénération", "Soigne en continu.", "coeur", "SW.Status.Regeneration.Infinite", "soin buff");
        Statut("ruee", "Ruée", "Rien ne t'arrête : tu bouscules tout sur ton passage.", "poing", "SW.Status.Unstoppable", "unstoppable buff");
        Statut("frenesie", "Frénésie", "Attaques plus rapides.", "eclair", "SW.Status.Acceleration", "accélération buff");
        Statut("hate", "Hâte", "Déplacements plus rapides.", "botte", "SW.Status.Swiftness", "vitesse buff");
        Statut("deviation", "Déviation", "Repousse les projectiles.", "bouclier", "SW.Status.Deflection", "flèche buff");
        Statut("artificier", "Artificier", "Renforce tes artefacts.", "artefact", "SW.Status.Arcane", "buff");

        // ======================================================== ENNEMIS
        Page("Ennemis");
        Groupe("Contrôle");
        _gel = Ajouter(new Interrupteur { Id = "geler", Nom = "Geler les ennemis", Aide = "Ils restent figés sur place.", Icone = "glace", Mots = "freeze stop", Periode = 250, Allumer = AppliquerGel, Entretien = AppliquerGel, Retirer = AppliquerGel });
        _vitEnnemis = Ajouter(new Reglage { Id = "vitesse_ennemis", Nom = "Vitesse des ennemis", Aide = "Au ralenti ou survoltés.", Icone = "sablier", Min = 0.1, Max = 3, Pas = 0.1, Repos = 1, Favori = 0.3, Format = Pourcent, Mots = "lent slow", Periode = 250, Appliquer = (j, _) => AppliquerGel(j), Retirer = AppliquerGel });
        Ajouter(new Interrupteur { Id = "ombre", Nom = "Invisible", Aide = "Les ennemis ne te voient plus, et tes coups sont critiques.", Icone = "fantome", Mots = "discrétion furtif stealth voile ombre", Periode = 200, Allumer = Voiler, Entretien = Voiler,
            Retirer = j => { j.RetirerEffet(Voile); j.Rendre("StayInShadowformChance"); j.Rendre("ShadowformDurationModifier"); } });
        Ajouter(new ActionMod { Id = "eliminer", Nom = "Éliminer les ennemis proches", Aide = "Dans un rayon d'environ 30 blocs. Ne donne pas d'expérience.", Icone = "tnt", Bouton = "Éliminer", Mots = "tuer kill nettoyer", Executer = j => { int n = j.EliminerEnnemis(3500); return n == 0 ? Tr("Aucun ennemi autour") : n == 1 ? Tr("1 ennemi éliminé") : Trf($"{n} ennemis éliminés"); } });

        Groupe("Repérage");
        _radar = Ajouter(new Interrupteur { Id = "radar", Nom = "Radar", Aide = "Ennemis, coffres et objets au sol, en bas à gauche du jeu.", Icone = "radar", Mots = "carte esp détecter coffre", Periode = 180, Allumer = Balayer, Entretien = Balayer, Retirer = _ => Echos = [] });
        _portee = Ajouter(new Reglage { Id = "portee_radar", Nom = "Portée du radar", Aide = "Jusqu'où il regarde.", Icone = "radar", Min = 20, Max = 100, Pas = 5, Repos = 40, Favori = 70, Format = v => v.ToString("0") + " m", Mots = "distance", Repeter = false, Appliquer = (_, _) => { } });

        // ======================================================== BUTIN
        Page("Butin");
        Groupe("Gains");
        Ajouter(Attr("xp", "Expérience gagnée", "Monte de niveau plus vite.", "xp", "XPYieldMultiplier", 1, 100, 1, Fois, 10, "niveau level", true));
        Ajouter(new Reglage { Id = "chance", Nom = "Chance de butin", Aide = "Les ennemis lâchent plus d'objets et d'émeraudes.", Icone = "coffre", Min = 1, Max = 50, Pas = 1, Repos = 1, Favori = 10, Format = Fois, Mots = "loot drop émeraudes", Appliquer = (j, v) => { j.Multiplier("DropChanceMultiplier", (float)v); j.Multiplier("EmeraldDropChanceMultiplier", (float)v); }, Retirer = j => { j.Rendre("DropChanceMultiplier"); j.Rendre("EmeraldDropChanceMultiplier"); } });
        Ajouter(new Interrupteur { Id = "aimant", Nom = "Aimant à objets", Aide = "Ramasse seul les objets tombés autour de toi.", Icone = "aimant", Mots = "loot ramassage magnet", Periode = 300, Entretien = j => j.Ramasser(4000) });

        Groupe("Ressources");
        Ajouter(new Compteur { Id = "emeraudes", Nom = "Émeraudes", Icone = "emeraude", Attribut = "Emeralds", Max = 999999, Raccourcis = [1000, 10000, 100000], Durable = true, Mots = "argent monnaie" });
        Ajouter(new Compteur { Id = "pierres", Nom = "Éclats d'écho", Icone = "pierre", Attribut = "SpringStone", Max = 999, Raccourcis = [10, 100], Durable = true, Mots = "echo shards spring stone" });
        Ajouter(new Compteur { Id = "points", Nom = "Points d'enchantement", Icone = "livre", Attribut = "EnchantmentPoints", Max = 99, Raccourcis = [1, 10], Durable = true, Mots = "enchanter" });
        Ajouter(new Interrupteur { Id = "marchand", Nom = "Marchand toujours renouvelable", Aide = "Les renouvellements d'étal du marchand ne s'épuisent plus.", Icone = "emeraude", Mots = "boutique refresh", Periode = 1000, Entretien = j => Plein(j, "VillageMerchantRefreshCharges", "VillageMerchantRefreshChargesMax") });

        // ======================================================== MONDE
        Page("Monde");
        Groupe("Temps");
        _moment = Ajouter(new Choix { Id = "moment", Nom = "Moment de la journée", Aide = "Le soleil reste à la position choisie.", Icone = "soleil", Options = ["Naturel", "Aube", "Midi", "Crépuscule", "Minuit"], Mots = "heure nuit jour", Periode = 2000, Appliquer = (j, i) => { float h = new[] { 0f, 0.6f, 6f, 11.6f, 18f }[i], c = j.Heure(); if (Math.Abs(c - h) > 0.15f) j.ReglerHeure(h); } });
        _vitesseJeu = Ajouter(new Reglage { Id = "vitesse_jeu", Nom = "Vitesse du jeu", Aide = "Accélère ou ralentit tout le monde.", Icone = "sablier", Min = 0.1, Max = 4, Pas = 0.1, Repos = 1, Favori = 2, Format = Fois, Mots = "speedhack accélérer", Repeter = false, Appliquer = (j, _) => AppliquerTemps(j), Retirer = AppliquerTemps });
        _ralenti = Ajouter(new Interrupteur { Id = "ralenti", Nom = "Temps ralenti, sauf toi", Aide = "Le monde passe au quart de sa vitesse, toi non.", Icone = "sablier", Mots = "bullet time slow", Periode = 400, Allumer = AppliquerTemps, Entretien = AppliquerTemps, Retirer = AppliquerTemps });
        _arret = Ajouter(new Interrupteur { Id = "arret", Nom = "Arrêt sur image", Aide = "Fige toute l'action, la caméra reste libre.", Icone = "photo", Mots = "pause photo", Allumer = AppliquerTemps, Retirer = AppliquerTemps });

        Groupe("Carte");
        Devoilee = Ajouter(new Interrupteur { Id = "carte_devoilee", Nom = "Carte sans brouillard", Aide = "Dévoile toute la carte et la mini-carte du jeu. Ton exploration ne change pas.", Icone = "monde", Mots = "map fog découvrir révéler explorer minimap", Periode = 200, Allumer = j => j.Devoiler(true), Entretien = j => j.Devoiler(true), Retirer = j => j.Devoiler(false) });

        // ======================================================== CAMÉRA
        Page("Caméra");
        Groupe("Vue");
        _vue = Ajouter(new Choix { Id = "vue", Nom = "Point de vue", Aide = "Change la façon de jouer, d'un clic.", Icone = "camera", Options = ["D'origine", "3ᵉ personne", "Proche", "Large", "Dessus"], Mots = "caméra third person", Appliquer = (_, _) => { } });
        _vue.Choisi = i =>
        {
            var (z, c, a) = new[] { (0d, 45d, -45d), (700d, 75d, -22d), (1900d, 45d, -38d), (6500d, 45d, -50d), (4500d, 45d, -88d) }[i];
            _zoom!.Valeur = z == 0 ? _zoom.Repos : z; _champ!.Valeur = c; _angle!.Valeur = a; _rotation!.Valeur = 45;
        };
        _zoom = Ajouter(new Reglage { Id = "zoom", Nom = "Distance", Aide = "Éloigne la caméra pour voir plus loin.", Icone = "loupe", Min = 400, Max = 12000, Pas = 100, Repos = 3700, Favori = 6500, Format = v => (v / 100).ToString("0") + " m", Mots = "zoom", Periode = 700, Appliquer = (j, v) => { if (Math.Abs(j.ZoomActuel - v) > 1) j.Zoom((float)v); }, Retirer = j => j.Zoom(0) });
        _champ = Ajouter(new Reglage { Id = "champ", Nom = "Champ de vision", Aide = "Plus large ou plus serré.", Icone = "oeil", Min = 20, Max = 110, Pas = 5, Repos = 45, Favori = 75, Format = v => v.ToString("0") + "°", Mots = "fov", Periode = 150, Appliquer = (j, v) => { if (j.Champ != (float)v) j.Champ = (float)v; }, Retirer = j => j.Champ = 45 });
        _angle = Ajouter(new Reglage { Id = "angle", Nom = "Inclinaison", Aide = "De rasant à vertical.", Icone = "camera", Min = -89, Max = 5, Pas = 1, Repos = -45, Favori = -22, Format = v => (-v).ToString("0") + "°", Mots = "pitch", Periode = 700, Appliquer = (j, _) => AppliquerOrientation(j), Retirer = AppliquerOrientation });
        _rotation = Ajouter(new Reglage { Id = "rotation", Nom = "Rotation", Aide = "Tourne autour de ton personnage.", Icone = "camera", Min = -135, Max = 225, Pas = 1, Repos = 45, Favori = 135, Format = v => (v - 45).ToString("0") + "°", Mots = "yaw tourner", Periode = 700, Appliquer = (j, _) => AppliquerOrientation(j), Retirer = AppliquerOrientation });
        _camClavier = Ajouter(new Interrupteur { Id = "camera_clavier", Nom = "Caméra au clavier", Aide = "Flèches pour tourner et incliner, Page ↑ ↓ pour la distance.", Icone = "camera", Mots = "flèches libre" });

        Groupe("Image");
        _hud = Ajouter(new Interrupteur { Id = "hud", Nom = "Masquer l'interface", Aide = "Pour des captures propres. Rallume-la avant d'ouvrir un menu.", Icone = "photo", Mots = "hud photo ui", Allumer = AppliquerInterface, Retirer = AppliquerInterface });
        _carte = Ajouter(new Interrupteur { Id = "carte", Nom = "Masquer carte et quêtes", Aide = "Garde seulement la barre de vie.", Icone = "photo", Mots = "hud minimap", Allumer = AppliquerInterface, Retirer = AppliquerInterface });
        Ajouter(new Reglage { Id = "taille", Nom = "Taille du personnage", Aide = "Géant ou minuscule.", Icone = "tete", Min = 0.3, Max = 4, Pas = 0.1, Repos = 1, Favori = 2.5, Format = Fois, Mots = "grand petit scale", Periode = 2500, Appliquer = (j, v) => j.Echelle(v), Retirer = j => j.Echelle(1) });
        Variable("brouillard", "Sans brouillard", "Voir jusqu'à l'horizon.", "oeil", "r.Fog", 0, "fog");
        Variable("flou", "Sans flou de mouvement", "Image nette quand tu cours.", "oeil", "r.MotionBlurQuality", 0, "motion blur");
        Variable("profondeur", "Sans flou de profondeur", "Arrière-plan toujours net.", "oeil", "r.DepthOfFieldQuality", 0, "dof");

        Groupe("Performances");
        Echelle("ips", "Limite d'images par seconde", "Au repos : pas de limite.", "eclair", "t.MaxFPS", 0, 240, 10, 0, 60, v => v == 0 ? Tr("aucune") : v.ToString("0"), "fps");
        Echelle("resolution", "Résolution interne", "Moins : plus fluide. Plus : plus net.", "oeil", "r.ScreenPercentage", 50, 200, 5, 100, 75, v => Pourcent(v / 100), "qualité fluide");
        Echelle("nettete", "Netteté", "Renforce les contours.", "oeil", "r.Tonemapper.Sharpen", 0, 4, 0.25, 0, 1, v => v == 0 ? Tr("normale") : v.ToString("0.##"), "sharpen", -1);
        Echelle("distance", "Distance d'affichage", "Affiche les décors de plus loin.", "loupe", "r.ViewDistanceScale", 0.5, 5, 0.5, 1, 3, Fois, "view distance");
        Echelle("ombres", "Qualité des ombres", "Zéro coupe les ombres.", "soleil", "r.ShadowQuality", 0, 5, 1, 5, 2, v => v == 0 ? Tr("sans") : v.ToString("0") + "/5", "shadow");

        Page("Labo"); Groupe("");
        Labo = Ajouter(new Laboratoire { Id = "labo", Nom = "Valeurs bloquées", Icone = "fiole", Aide = "Réglées dans le Labo." });

        foreach (var g in Tous.GroupBy(m => (m.Section, m.Groupe)))
        {
            var l = g.ToList(); l[^1].Dernier = true;
            void Fil(Mod _) { bool suite = false; for (int i = l.Count - 1; i >= 0; i--) { l[i].FilSuite = suite; l[i].FilActif = suite |= l[i].Actif; } }
            foreach (var m in l) m.Change += Fil;
        }
    }

    // ---------------------------------------------------------------- fabriques
    static Reglage Attr(string id, string nom, string aide, string icone, string attribut, double min, double max, double pas, Func<double, string> f, double favori, string mots, bool relatif = false) => new()
    {
        Id = id, Nom = nom, Aide = aide, Icone = icone, Min = min, Max = max, Pas = pas, Repos = attribut == "CriticalHitMultiplier" ? 1.5 : 1, Favori = favori, Format = f, Mots = mots,
        Appliquer = (j, v) => { if (relatif) j.Multiplier(attribut, (float)v); else j.Imposer(attribut, (float)v); }, Retirer = j => j.Rendre(attribut)
    };

    void Statut(string id, string nom, string aide, string icone, string etiquette, string mots)
    {
        string effet = "SW_Status_" + etiquette.Split('.')[2] + "_GE";
        Ajouter(new Interrupteur { Id = id, Nom = nom, Aide = aide, Icone = icone, Mots = mots, Periode = 250, Entretien = j => { if (!j.AEffet(effet)) j.AppliquerStatut(etiquette); }, Retirer = j => j.RetirerEffet(effet), Allumer = j => { if (!j.AEffet(effet)) j.AppliquerStatut(etiquette); } });
    }

    readonly Dictionary<string, float> _variables = [];
    void PoserVariable(Jeu j, string nom, float v)
    {
        if (!_variables.ContainsKey(nom)) _variables[nom] = j.VariableConsole(nom);
        j.Console(FormattableString.Invariant($"{nom} {v}"));
    }
    void RendreVariable(Jeu j, string nom) { if (_variables.TryGetValue(nom, out float v)) j.Console(FormattableString.Invariant($"{nom} {v}")); }

    void Variable(string id, string nom, string aide, string icone, string variable, float valeur, string mots) =>
        Ajouter(new Interrupteur { Id = id, Nom = nom, Aide = aide, Icone = icone, Mots = mots, Allumer = j => PoserVariable(j, variable, valeur), Retirer = j => RendreVariable(j, variable) });

    void Echelle(string id, string nom, string aide, string icone, string variable, double min, double max, double pas, double repos, double favori, Func<double, string> f, string mots, double? _ = null) =>
        Ajouter(new Reglage { Id = id, Nom = nom, Aide = aide, Icone = icone, Min = min, Max = max, Pas = pas, Repos = repos, Favori = favori, Format = f, Mots = mots, Repeter = false, Appliquer = (j, v) => PoserVariable(j, variable, (float)v), Retirer = j => RendreVariable(j, variable) });

    static void Plein(Jeu j, string n, string max, bool prevenir = true) { float m = j.Lire(max).Actuel; if (j.Lire(n).Actuel < m) j.Ecrire(n, m, null, prevenir); }

    // ---------------------------------------------------------------- mods qui se combinent
    void AppliquerDegats(Jeu j)
    {
        if (_unCoup.Allume) j.Imposer("BaseDamageMultiplier", 100000);
        else if (_degats.Actif) j.Imposer("BaseDamageMultiplier", (float)_degats.Valeur);
        else j.Rendre("BaseDamageMultiplier");
    }

    float _volOrigine;
    void AppliquerVol(Jeu j)
    {
        if (_volOrigine == 0) _volOrigine = j.VitesseDeVol;
        j.VitesseDeVol = (float)(900 * _vitVol.Valeur);
        if (j.ModeMouvement != 5) j.ChangerMouvement(5);
        if (_fantome.Allume != _sansCollision) { j.Collision(!_fantome.Allume); _sansCollision = _fantome.Allume; }
    }
    bool _sansCollision;
    void FinirVol(Jeu j)
    {
        if (_vol.Allume || _fantome.Allume) { AppliquerVol(j); return; }
        if (_sansCollision) { j.Collision(true); _sansCollision = false; }
        if (_volOrigine > 0) { j.VitesseDeVol = _volOrigine; _volOrigine = 0; }
        j.ChangerMouvement(3);
    }

    const string Voile = "SW_Status_ShadowForm_GE";
    static void Voiler(Jeu j)
    {
        j.Imposer("StayInShadowformChance", 1); j.Imposer("ShadowformDurationModifier", 600);   // reste actif après un coup, dix minutes d'affilée
        if (!j.AEffet(Voile)) j.SeDonner(Voile);
    }

    void AppliquerGel(Jeu j) { float x = _gel.Allume ? 0f : (float)_vitEnnemis.Valeur; j.RalentirActeurs(j.Ennemis(), x); }

    void AppliquerTemps(Jeu j)
    {
        float x = _arret.Allume ? 0.0001f : _ralenti.Allume ? 0.25f : (float)_vitesseJeu.Valeur;
        j.VitesseDuJeu(x); j.TempsPropre = _ralenti.Allume && !_arret.Allume ? 4f : 1f;
    }

    void AppliquerOrientation(Jeu j)
    {
        if (_libre != null) return;                                                                         // une flèche est tenue : ne pas ramener la caméra
        var o = j.Orientation; if (Math.Abs(o.X - _angle.Valeur) > 0.5 || Math.Abs(o.Y - _rotation.Valeur) > 0.5) j.Orienter(_angle.Valeur, _rotation.Valeur);
    }

    // ---------------------------------------------------------------- radar
    public bool RadarAllume => _radar.Allume;
    /// <summary>Points du dernier balayage, orientés comme l'écran.</summary>
    public volatile Echo[] Echos = [];
    void Balayer(Jeu j)
    {
        double portee = _portee.Valeur * 100, lacet = j.Orientation.Y * Math.PI / 180, c = Math.Cos(lacet), s = Math.Sin(lacet); var ici = j.Position(); var l = new List<Echo>();
        void Voir(IEnumerable<ulong> acteurs, GenreEcho g)
        {
            foreach (ulong a in acteurs) { var v = j.Position(a); double dx = v.X - ici.X, dy = v.Y - ici.Y, d = Math.Sqrt(dx * dx + dy * dy); if (d < portee) l.Add(new((dy * c - dx * s) / portee, -(dx * c + dy * s) / portee, g)); }
        }
        Voir(j.Acteurs("SpicewoodGAS.SWItemActor").Where(j.U.Existe), GenreEcho.Objet); Voir(j.Coffres(), GenreEcho.Coffre); Voir(j.Ennemis(portee), GenreEcho.Ennemi);
        Echos = [.. l];
    }

    void AppliquerInterface(Jeu j) => j.Interface(!_hud.Allume, !_carte.Allume);

    // ---------------------------------------------------------------- touches suivies en continu
    static bool Appuyee(int vk) => (Natif.GetAsyncKeyState(vk) & 0x8000) != 0;
    bool _espace; long _camera;

    /// <summary>Vol, sauts et caméra au clavier. Rend vrai si la boucle doit rester rapide.</summary>
    internal bool Clavier(Jeu j, bool devant)
    {
        bool vole = _vol.Allume || _fantome.Allume, vif = vole || _sauts.Allume || _camClavier.Allume;
        int K(int vk) => devant && _camClavier.Allume && Appuyee(vk) ? 1 : 0;
        int r = K(0x25) - K(0x27), a = K(0x26) - K(0x28), z = K(0x22) - K(0x21);
        if (r == 0 && a == 0 && _libre is { } fin)
        {   // flèches relâchées, mod éteint ou jeu quitté : la position atteinte passe dans les réglages
            double y = fin.Y; while (y > 225) y -= 360; while (y < -135) y += 360;
            _angle.Valeur = Math.Round(fin.X); _rotation.Valeur = y; _libre = null;
        }
        if (z == 0) _loin = null;
        if (!vif) return false;
        bool espace = devant && Appuyee(0x20);
        if (vole)
        {
            double v = devant ? (espace ? 1 : 0) - (Appuyee(0xA2) || Appuyee(0x43) ? 1 : 0) : 0;
            j.VitesseVerticale = v * 750 * _vitVol.Valeur;
        }
        else if (_sauts.Allume && espace && !_espace && j.ModeMouvement == 3) j.VitesseVerticale = 1500;
        _espace = espace;
        long t = Environment.TickCount64; double dt = Math.Min(60, t - _camera) / 1000.0; _camera = t;
        if (r != 0 || a != 0) { var o = _libre ?? j.Orientation; o = new(Math.Clamp(o.X + a * 60 * dt, -89, 5), o.Y + r * 110 * dt, 0); _libre = o; j.Orienter(o.X, o.Y); }
        if (z != 0) { _loin = Math.Clamp((_loin ?? _zoom.Valeur) * (1 + z * 1.2 * dt), _zoom.Min, _zoom.Max); _zoom.Valeur = _loin.Value; }
        return true;
    }
    Vec3? _libre; double? _loin;                                                                            // orientation et distance pendant qu'une touche est tenue

    // ---------------------------------------------------------------- hôte ou non
    readonly Dictionary<string, string> _enAttente = [];
    /// <summary>Nombre de mods éteints par le verrou, à rallumer quand le joueur redevient l'hôte.</summary>
    public int EnAttente { get { lock (_enAttente) return _enAttente.Count; } }
    bool _verrou;

    /// <summary>Éteint et verrouille les mods réservés à l'hôte, ou les libère et rallume ceux qui l'étaient. Rend leur nombre.</summary>
    public int Verrouiller(bool oui)
    {
        lock (_enAttente)
        {
            if (oui == _verrou) return 0;
            _verrou = oui; int n = 0;
            if (oui)
                foreach (var m in Tous.Where(m => !m.Local))
                {
                    if (m.Sauver() is { } v) { _enAttente[m.Id] = v; n++; }
                    m.Verrouille = true; m.Applique = false; m.Eteindre();                                  // la partie n'est plus la même : il n'y a rien à y défaire
                }
            else
            {
                foreach (var m in Tous) m.Verrouille = false;
                foreach (var (id, v) in _enAttente) { _parId[id].Charger(v); n++; }
                _enAttente.Clear();
            }
            return n;
        }
    }

    /// <summary>Mods allumés et leurs valeurs. Pour la prochaine ouverture, on garde aussi ceux que le verrou a éteints.</summary>
    public Dictionary<string, string> Capturer(bool avecEnAttente = false)
    {
        var d = Tous.Select(m => (m.Id, V: m.Sauver())).Where(x => x.V != null).ToDictionary(x => x.Id, x => x.V!);
        if (avecEnAttente) lock (_enAttente) foreach (var (id, v) in _enAttente) d.TryAdd(id, v);
        return d;
    }

    /// <summary>Allume les mods d'un profil. Rend le nombre de ceux que le verrou refuse.</summary>
    public int Charger(Dictionary<string, string> d)
    {
        int refus = 0; foreach (var m in Tous) if (d.TryGetValue(m.Id, out var v)) { if (m.Verrouille) refus++; else m.Charger(v); }
        return refus;
    }

    public void EteindreTout() { foreach (var m in Tous) m.Eteindre(); lock (_enAttente) _enAttente.Clear(); }
    /// <summary>Le personnage vient d'être recréé par le jeu : ses réglages propres sont revenus à la normale.</summary>
    internal void NouveauPersonnage() { _volOrigine = 0; _sansCollision = false; _libre = null; _loin = null; }
    internal void JeuFerme() { _variables.Clear(); _volOrigine = 0; _sansCollision = false; _libre = null; }
}

public enum GenreEcho { Objet, Coffre, Ennemi }
/// <summary>Point du radar : -1 à 1, l'axe vertical vers le bas de l'écran.</summary>
public readonly record struct Echo(double X, double Y, GenreEcho Genre);

/// <summary>Choix entre plusieurs positions ; la première est l'état normal du jeu.</summary>
public sealed class Choix : Mod
{
    public required string[] Options { get; init => field = [.. value.Select(Tr)]; }
    public required Action<Jeu, int> Appliquer { get; init; }
    public Action<int>? Choisi { get; set; }
    public int Periode { get; init; } = 0;
    int _index, _dernier = 1;
    public int Index { get => _index; set { if (value < 0 || value >= Options.Length || value > 0 && Verrouille || !Poser(ref _index, value)) return; if (value > 0) _dernier = value; Choisi?.Invoke(value); Changer(); } }
    public override bool Actif => _index > 0;
    public override void Declencher() => Index = Actif ? 0 : _dernier;
    public override void Eteindre() => Index = 0;
    internal override void Synchroniser(Jeu j, long t)
    {
        if (!AFaire && !(Actif && Periode > 0 && t >= Prochain)) return;
        AFaire = false; Prochain = t + Periode;
        try { if (Actif) Appliquer(j, _index); } catch (JeuOccupe) { AFaire = true; throw; }
    }
    public override string? Sauver() => Actif ? _index.ToString() : null;
    public override void Charger(string v) { if (int.TryParse(v, out int i)) Index = i; }
    public override string Resume => Options[_index];
}
