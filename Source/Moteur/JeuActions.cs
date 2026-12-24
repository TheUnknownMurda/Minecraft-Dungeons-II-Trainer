using System.Buffers.Binary;

namespace DungeonsTrainer.Moteur;

public sealed partial class Jeu
{
    // ---------------------------------------------------------------- position et déplacement
    public Vec3 Position(ulong acteur = 0)
    {
        if (acteur == 0) acteur = Pion;
        ulong r = U.Champ(acteur, "RootComponent"); return r == 0 ? default : M.Lire<Vec3>(r + (ulong)U.Offset(r, "RelativeLocation"));
    }

    /// <summary>Direction du personnage, en degrés.</summary>
    public double Cap { get { ulong r = U.Champ(Pion, "RootComponent"); return r == 0 ? 0 : M.Lire<Vec3>(r + (ulong)U.Offset(r, "RelativeRotation")).Y; } }

    public void Deplacer(Vec3 v, ulong acteur = 0) => Appeler(acteur == 0 ? Pion : acteur, "Engine.Actor.K2_SetActorLocation", ("NewLocation", v), ("bSweep", false), ("bTeleport", true));

    static byte[] Lieu(Vec3 v)
    {
        var b = new byte[0x90]; var s = b.AsSpan();
        BinaryPrimitives.WriteDoubleLittleEndian(s[0x38..], 1);
        BinaryPrimitives.WriteDoubleLittleEndian(s[0x40..], v.X); BinaryPrimitives.WriteDoubleLittleEndian(s[0x48..], v.Y); BinaryPrimitives.WriteDoubleLittleEndian(s[0x50..], v.Z);
        for (int i = 0; i < 3; i++) BinaryPrimitives.WriteDoubleLittleEndian(s[(0x60 + i * 8)..], 1);
        return b;
    }

    /// <summary>Téléportation du jeu lui-même : il charge la zone d'arrivée avant de déposer le personnage.</summary>
    public void Voyager(Vec3 v)
    {
        var r = Statique("GameplayAbilities.AbilitySystemBlueprintLibrary.AbilityTargetDataFromLocations", ("SourceLocation", Lieu(Position())), ("TargetLocation", Lieu(v)));
        Evenement("SW.GameplayEvent.TeleportLocalPlayers", Pion, r.Champ("ReturnValue").ToArray());
    }

    public byte ModeMouvement => M.Lire<byte>(Mouvement + (ulong)U.Offset(Mouvement, "MovementMode"));
    public void ChangerMouvement(int mode) => Appeler(Mouvement, "Engine.CharacterMovementComponent.SetMovementMode", ("NewMovementMode", mode), ("NewCustomMode", 0));
    public void Collision(bool active) => Appeler(Pion, "Engine.Actor.SetActorEnableCollision", ("bNewActorEnableCollision", active));

    ulong AdresseVitesse => Mouvement + (ulong)U.Offset(Mouvement, "Velocity");
    public Vec3 Vitesse { get => M.Lire<Vec3>(AdresseVitesse); }
    public double VitesseVerticale { set => M.Ecrire(AdresseVitesse + 16, value); }
    public float VitesseDeVol { get => M.Lire<float>(Mouvement + (ulong)U.Offset(Mouvement, "MaxFlySpeed")); set => M.Ecrire(Mouvement + (ulong)U.Offset(Mouvement, "MaxFlySpeed"), value); }
    public float TempsPropre { set => M.Ecrire(Pion + (ulong)U.Offset(Pion, "CustomTimeDilation"), value); }

    public float LireTempsPropre() => M.Lire<float>(Pion + (ulong)U.Offset(Pion, "CustomTimeDilation"));
    public float LireTemps() => (float)Statique("Engine.GameplayStatics.GetGlobalTimeDilation", ("WorldContextObject", Controleur)).Reel();
    public bool LireCollision() => Appeler(Pion, "Engine.Actor.GetActorEnableCollision").Vrai();
    public double LireEchelle() { ulong m = U.Champ(Pion, "Mesh"); return M.Lire<Vec3>(m + (ulong)U.Offset(m, "RelativeScale3D")).X; }

    // ---------------------------------------------------------------- caméra et image
    ulong Bras => U.Champ(Pion, "CameraSpringArm");
    ulong Objectif => U.Champ(Pion, "PlayerCamera");

    int _zooms;
    public void Zoom(float longueur)
    {
        ulong b = Bras, lenteur = b + (ulong)U.Offset(b, "ArmLagSpeed"); int n = ++_zooms; M.Ecrire(lenteur, 3f);           // le jeu met sinon plusieurs secondes à bouger
        if (longueur > 0) { Appeler(b, "Dungeons.LovikaSpringArmComponent.SetDesiredArmLegnth", ("Length", longueur)); return; }
        Appeler(b, "Dungeons.LovikaSpringArmComponent.ResetDesiredArmLength"); PlusTard(2500, () => { if (n == _zooms && U.Existe(b)) M.Ecrire(lenteur, 0.5f); });
    }
    public float ZoomActuel { get { ulong b = Bras; return M.Lire<float>(b + (ulong)U.Offset(b, "TargetArmLength")); } }
    public float Champ { get { ulong c = Objectif; return M.Lire<float>(c + (ulong)U.Offset(c, "FieldOfView")); } set { ulong c = Objectif; M.Ecrire(c + (ulong)U.Offset(c, "FieldOfView"), value); } }
    public Vec3 Orientation { get { ulong b = Bras; return M.Lire<Vec3>(b + (ulong)U.Offset(b, "RelativeRotation")); } }
    public void Orienter(double tangage, double lacet) => Appeler(Bras, "Engine.SceneComponent.K2_SetRelativeRotation", ("NewRotation", new Vec3(tangage, lacet, 0)), ("bSweep", false), ("bTeleport", false));
    public void Echelle(double x) => Appeler(U.Champ(Pion, "Mesh"), "Engine.SceneComponent.SetRelativeScale3D", ("NewScale3D", new Vec3(x, x, x)));

    List<ulong> _widgets = []; int _genWidgets = -1;
    /// <summary>Masque l'interface du jeu en la rendant transparente ; les menus restent utilisables quand on la rend.</summary>
    public void Interface(bool toutVisible, bool carteVisible)
    {
        if (_genWidgets != Generation || _widgets.Count == 0 || _widgets.Any(w => !U.Existe(w)))
        {
            U.LireObjets(); _genWidgets = Generation;
            _widgets = U.Instances(c => c is "W_OverallUILayout_C" or "W_PlayerHUD_Activatable_C" or "W_PlayerHUD_C").Where(w => U.ParentAppelle(w, U.NomClasse(Instance))).ToList();
            foreach (var w in _widgets.Where(w => U.NomClasse(w) == "W_OverallUILayout_C").ToList())
                if (U.Proprietes(U.ClasseDe(w)).ContainsKey("LayoutWidget") && U.Champ(w, "LayoutWidget") is var l and not 0) _widgets.Add(l);
        }
        var lot = new Lot(this);
        foreach (var w in _widgets) lot.Ajouter(w, "UMG.Widget.SetRenderOpacity", ("InOpacity", toutVisible && (carteVisible || U.NomClasse(w) != "W_PlayerHUD_Activatable_C") ? 1f : 0f));
        lot.Lancer();
    }

    // ---------------------------------------------------------------- brouillard de la carte
    const string Matiere = "Engine.MaterialInstanceDynamic."; readonly Dictionary<ulong, float> _brumes = []; Nom? _nomBrume;
    Nom NomBrume => _nomBrume ??= Statique("Engine.KismetStringLibrary.Conv_StringToName", ("InString", Texte("FogOfWarEnabled"))).Nom();

    /// <summary>
    /// Enlève le brouillard de la carte et de la mini-carte du jeu, ou le remet comme il était. Seul l'affichage change : l'exploration du joueur reste la même.
    /// Le jeu crée sa grande carte quand on l'ouvre et refait la petite à chaque voyage : il faut donc y revenir régulièrement.
    /// </summary>
    public void Devoiler(bool oui)
    {
        if (!oui) { foreach (var (o, v) in _brumes) if (U.Existe(o)) try { Regler(o, v); } catch (ObjetDisparu) { } _brumes.Clear(); return; }
        ulong c = U.Champ(Controleur, "MiniMapComponent"), m = c == 0 ? 0 : U.Champ(c, "Material");
        if (m != 0 && Appeler(m, Matiere + "K2_GetScalarParameterValue", ("ParameterName", NomBrume)).Reel() is > 0 and var v0) { _brumes[m] = (float)v0; Regler(m, 0); }
        foreach (ulong w in Elements("Angelscript.AS_WorldMapMapGrid")) if (U.Champ(w, "FogOfWarImage") is var i and not 0 && M.Lire<float>(i + (ulong)U.Offset(i, "RenderOpacity")) is > 0 and var v1) { _brumes[i] = v1; Regler(i, 0); }
        void Regler(ulong o, float v) { if (U.NomClasse(o) == "MaterialInstanceDynamic") Appeler(o, Matiere + "SetScalarParameterValue", ("ParameterName", NomBrume), ("Value", v)); else Appeler(o, "UMG.Widget.SetRenderOpacity", ("InOpacity", v)); }
    }

    /// <summary>Morceaux d'interface présents d'une classe donnée, affichés ou non.</summary>
    public ulong[] Elements(string classe) => Enumerer("UMG.WidgetBlueprintLibrary.GetAllWidgetsOfClass", "WidgetClass", "FoundWidgets", classe).Where(U.Existe).ToArray();

    public void Console(string commande) => Statique("Engine.KismetSystemLibrary.ExecuteConsoleCommand", ("WorldContextObject", Controleur), ("Command", Texte(commande)));
    public float VariableConsole(string nom) => (float)Statique("Engine.KismetSystemLibrary.GetConsoleVariableFloatValue", ("VariableName", Texte(nom))).Reel();

    string? _ecran;
    /// <summary>
    /// En plein écran exclusif, rien ne s'affiche par-dessus le jeu. On le passe en plein écran fenêtré, à la même définition,
    /// et on lui rend son mode ensuite. Sans effet s'il est déjà fenêtré ou s'il tourne sous la définition de l'écran.
    /// </summary>
    public void PleinEcranFenetre(bool oui)
    {
        string? avant = _ecran; _ecran = null; if (!oui && avant == null) return;
        // si le joueur a changé de mode dans les options du jeu entre-temps, son choix passe avant
        const string c = "Engine.GameUserSettings."; ulong o = Statique(c + "GetGameUserSettings").Ptr(); if (o == 0 || Appeler(o, c + "GetFullscreenMode").Champ("ReturnValue")[0] != 0) return;
        if (!oui) { Console("r.SetRes " + avant); return; }
        var d = Appeler(o, c + "GetScreenResolution").Champ("ReturnValue").ToArray(); if (!d.AsSpan().SequenceEqual(Appeler(o, c + "GetDesktopResolution").Champ("ReturnValue"))) return;
        string taille = $"{BitConverter.ToInt32(d, 0)}x{BitConverter.ToInt32(d, 4)}"; _ecran = taille + "f"; Console($"r.SetRes {taille}wf");
    }

    // ---------------------------------------------------------------- monde
    public void VitesseDuJeu(float x) => Statique("Engine.GameplayStatics.SetGlobalTimeDilation", ("WorldContextObject", Controleur), ("TimeDilation", x));

    ulong Horloge()
    {
        ulong c = Classe("WorldTimeOfDay.WorldTimeOfDayHandlerSubsystem");
        ulong s = Statique("Engine.SubsystemBlueprintLibrary.GetWorldSubsystem", ("ContextObject", Controleur), ("Class", c)).Ptr();
        return s != 0 ? s : throw new ErreurMoteur(Tr("Pas de cycle jour/nuit dans cette zone."));
    }
    /// <summary>Heure du jeu : 0 à 12 le jour, 12 à 24 la nuit.</summary>
    public float Heure() => (float)Appeler(Horloge(), "WorldTimeOfDay.WorldTimeOfDayHandlerSubsystem.GetCurrentTime").Reel();
    public void ReglerHeure(float h) => Appeler(Horloge(), "WorldTimeOfDay.WorldTimeOfDayHandlerSubsystem.SetTime", ("NewTime", h), ("TransitionTimeSpeed", 0f));

    // ---------------------------------------------------------------- acteurs
    readonly Dictionary<string, byte[]> _listes = [];
    /// <summary>Acteurs chargés d'une classe. Le tableau rendu par le jeu est réutilisé pour ne pas consommer sa mémoire.</summary>
    public ulong[] Acteurs(string classe) => Enumerer("Engine.GameplayStatics.GetAllActorsOfClass", "ActorClass", "OutActors", classe);
    ulong[] Enumerer(string fonction, string parametre, string sortie, string classe)
    {
        string cle = Monde + classe; var args = new List<(string, object)> { ("WorldContextObject", Controleur), (parametre, Classe(classe)) };
        if (_listes.TryGetValue(cle, out var t)) args.Add((sortie, t));
        var r = Statique(fonction, [.. args]); _listes[cle] = r.Champ(sortie).ToArray();
        var (a, n) = r.Liste(sortie); if (a == 0 || n is <= 0 or > 20000) return [];
        var d = M.Octets(a, n * 8); var s = new ulong[n]; Buffer.BlockCopy(d, 0, s, 0, d.Length); return s;
    }

    public List<ulong> Ennemis(double rayon = 0)
    {
        var tous = Acteurs("Dungeons.MobCharacter").Where(U.Existe).ToList(); if (tous.Count == 0) return tous;
        if (rayon > 0) { var ici = Position(); tous = tous.Where(a => Position(a).Distance(ici) < rayon).ToList(); }
        var lot = new Lot(this); foreach (var a in tous) lot.Ajouter(a, "Dungeons.BaseCharacter.IsHostileTowards", ("Target", Pion));
        var r = lot.Lancer(); return tous.Where((_, i) => r[i].Vrai()).ToList();
    }

    /// <summary>Coffres encore fermés autour du joueur.</summary>
    public IEnumerable<ulong> Coffres() => Acteurs("Dungeons.LootActor").Where(U.Existe);

    public void RalentirActeurs(IEnumerable<ulong> acteurs, float x) { foreach (var a in acteurs) if (U.Existe(a)) M.Ecrire(a + (ulong)U.Offset(a, "CustomTimeDilation"), x); }

    public int EliminerEnnemis(double rayon)
    {
        var l = Ennemis(rayon); var lot = new Lot(this); foreach (var a in l) lot.Ajouter(a, "Dungeons.BaseCharacter.Kill"); lot.Lancer(); return l.Count;
    }

    static byte[] Transformation(Vec3 v, double lacet)
    {
        var b = new byte[0x60]; var s = b.AsSpan();
        BinaryPrimitives.WriteDoubleLittleEndian(s[0x10..], Math.Sin(lacet / 2)); BinaryPrimitives.WriteDoubleLittleEndian(s[0x18..], Math.Cos(lacet / 2));
        BinaryPrimitives.WriteDoubleLittleEndian(s[0x20..], v.X); BinaryPrimitives.WriteDoubleLittleEndian(s[0x28..], v.Y); BinaryPrimitives.WriteDoubleLittleEndian(s[0x30..], v.Z);
        for (int i = 0; i < 3; i++) BinaryPrimitives.WriteDoubleLittleEndian(s[(0x40 + i * 8)..], 1);
        return b;
    }

    /// <summary>Fait apparaître des monstres en cercle autour du personnage.</summary>
    public int Invoquer(Monstre m, int nombre, double distance)
    {
        var ici = Position(); int faits = 0; double depart = Random.Shared.NextDouble() * Math.Tau;
        for (int i = 0; i < nombre; i++)
        {   // la classe est rechargée à chaque fois : le jeu peut la libérer entre deux apparitions
            ulong c = Statique("Engine.KismetSystemLibrary.LoadClassAsset_Blocking", ("AssetClass", m.Classe)).Ptr();
            if (c == 0) throw new ErreurMoteur(Trf($"« {m.Titre} » n'est pas disponible dans cette version du jeu."));
            double a = depart + Math.Tau * i / nombre; var t = Transformation(new(ici.X + Math.Cos(a) * distance, ici.Y + Math.Sin(a) * distance, ici.Z + 40), a + Math.PI);
            ulong x = Statique("Engine.GameplayStatics.BeginDeferredActorSpawnFromClass", ("WorldContextObject", Controleur), ("ActorClass", c), ("SpawnTransform", t), ("CollisionHandlingOverride", 2)).Ptr();
            if (x == 0) continue;
            ulong tc = U.Champ(x, "SWTypeComponent"); if (tc != 0) Appeler(tc, "SWCoreGameplay.SWTypeComponent.SetTypeTag", ("InTypeTag", U.Etiquette(m.Etiquette)));
            Statique("Engine.GameplayStatics.FinishSpawningActor", ("Actor", x), ("SpawnTransform", t)); faits++;
        }
        return faits;
    }

    /// <summary>Ramasse les objets tombés au sol dans le rayon donné. Un seul objet par appel : le jeu impose un court délai entre deux.</summary>
    public bool Ramasser(double rayon)
    {
        var ici = Position(); ulong a = Acteurs("SpicewoodGAS.SWItemActor").Where(U.Existe).Select(x => (x, d: Position(x).Distance(ici))).Where(x => x.d < rayon).OrderBy(x => x.d).Select(x => x.x).FirstOrDefault();
        if (a == 0) return false;
        Evenement("SW.Event.Item.PickedUp", a); return true;
    }

    // ---------------------------------------------------------------- inventaire
    ulong Sac => U.Champ(Pion, "InventoryManagerComponent");
    const string InvF = "InventorySystem.InventoryManagerComponent.";

    /// <summary>Entrées réelles de l'inventaire en mémoire : emplacement et adresse.</summary>
    IEnumerable<(string Emplacement, ulong Adresse)> Entrees()
    {
        ulong s = Sac; var c = U.Proprietes(U.ClasseDe(s)).Values.FirstOrDefault(p => U.NomStructure(p) == "SlotEntryContainerReplicated") ?? throw new ErreurMoteur(Tr("Inventaire introuvable."));
        var items = U.Proprietes(c.Type).Values.First(p => p.Nom == "Items"); ulong l = s + (ulong)(c.Offset + items.Offset), q = M.Ptr(l); int n = M.Lire<int>(l + 8);
        for (int i = 0; i < n && i < 200; i++)
        {
            ulong e = q + (ulong)i * 0x50, q2 = M.Ptr(e + 0x40); int n2 = M.Lire<int>(e + 0x48); string nom = U.NomA(e + 0xC);
            for (int k = 0; k < n2 && k < 2000; k++) yield return (nom, q2 + (ulong)k * 0xE8);
        }
    }

    static readonly string[] Ignores = ["Cosmetic", "QuestItem", "VillageMerchant", "Currency"];

    public List<ObjetPossede> Inventaire()
    {
        var r = new List<ObjetPossede>(); var vus = new HashSet<ulong>();
        foreach (var (emp, a) in Entrees())
        {
            var d = M.Octets(a, 0xE8); ulong id = BitConverter.ToUInt64(d, 8); string t = U.NomA(d, 0);
            if (id == 0 || t == "None" || Ignores.Any(i => emp.Contains(i, StringComparison.OrdinalIgnoreCase) || t.Contains(i, StringComparison.OrdinalIgnoreCase)) || !vus.Add(id)) continue;
            string slot = U.NomA(d, 0xC4); r.Add(new(t, id, U.NomA(d, 0x14), BitConverter.ToSingle(d, 0x60), BitConverter.ToInt32(d, 0xC0), slot == "None" ? "" : slot));
        }
        return r;
    }

    /// <summary>Ajoute un objet, puis règle sa puissance et sa rareté.</summary>
    public ObjetPossede Ajouter(string etiquette, float puissance, string rarete, bool equiper)
    {
        var avant = Inventaire().Select(o => o.Identifiant).ToHashSet();
        Statique("Dungeons.ActorUtil.SpawnAndAddItem", ("Character", Pion), ("ItemTag", U.Etiquette(etiquette)));
        ObjetPossede? nouveau = null;
        for (int i = 0; i < 40 && nouveau == null; i++) { nouveau = Inventaire().FirstOrDefault(o => !avant.Contains(o.Identifiant)); if (nouveau == null) Thread.Sleep(50); }
        if (nouveau == null) throw new ErreurMoteur(Tr("Le jeu a refusé cet objet (inventaire plein ?)."));
        if (rarete != nouveau.Rarete) ChangerRarete(nouveau.Identifiant, rarete);
        if (puissance > 0) ChangerPuissance(nouveau, puissance);
        if (equiper) Equiper(nouveau.Identifiant);
        return nouveau;
    }

    public void ChangerPuissance(ObjetPossede o, float puissance)
    {
        var slot = o.Emplacement != "" ? U.Etiquette(o.Emplacement) : Statique("InventorySystem.InventoryHelperLibrary.GetItemSlotTag", ("Player", Pion), ("ItemTag", U.Etiquette(o.Etiquette))).Nom();
        if (U.Nommer(slot).Contains("Inventory")) slot = U.Etiquette(U.Nommer(slot).Replace(".Inventory.", ".Equipment."));
        Appeler(Sac, InvF + "UpgradeItemPower", ("TargetSlot", slot), ("UID", BitConverter.GetBytes(o.Identifiant)), ("NewPower", puissance));
    }

    public int PuissanceConseillee() => Statique("SWCoreGameplay.SWPlayerScalingUtil.GetTargetItemPowerForThreatLevel", ("ThreatLevel", (int)Math.Max(1, Math.Max(Lire("Level").Actuel, Lire("ThreatLevelCurrent").Actuel)))).Entier();

    public void ChangerRarete(ulong id, string rarete)
    {
        ulong n = U.Etiquette(rarete);
        foreach (var (_, a) in Entrees()) if (M.Lire<ulong>(a + 8) == id) M.Ecrire(a + 0x14, n);
        Appeler(Sac, InvF + "OnRep_Items");
    }

    public void Equiper(ulong id)
    {
        if (!Appeler(Sac, InvF + "EquipItemInAppropriateSlot", ("UID", BitConverter.GetBytes(id))).Vrai()) throw new ErreurMoteur(Tr("Le jeu refuse d'équiper cet objet (niveau trop bas ?)."));
    }

    public void Recycler(ulong id)
    {
        var t = new byte[16]; BinaryPrimitives.WriteUInt64LittleEndian(t, P!.Deposer(BitConverter.GetBytes(id))); t[8] = t[12] = 1;
        Appeler(Sac, InvF + "Server_TrySalvageItems", ("ItemIDs", t));
    }
}

public sealed record ObjetPossede(string Etiquette, ulong Identifiant, string Rarete, float Puissance, int Quantite, string Emplacement);
