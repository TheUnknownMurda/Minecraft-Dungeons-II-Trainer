using System.Buffers.Binary;
using System.Text;

namespace DungeonsTrainer.Moteur;

/// <summary>Paramètres d'un appel après son exécution.</summary>
public sealed class Retour(Fonction f, byte[] d)
{
    public byte[] Brut => d;
    public ReadOnlySpan<byte> Champ(string n) => f.Params.TryGetValue(n, out var p) ? d.AsSpan(p.Offset, p.Taille) : throw new ErreurMoteur(Trf($"Paramètre « {n} » absent."));
    public ulong Ptr(string n = "ReturnValue") => BinaryPrimitives.ReadUInt64LittleEndian(Champ(n));
    public int Entier(string n = "ReturnValue") => BinaryPrimitives.ReadInt32LittleEndian(Champ(n));
    public bool Vrai(string n = "ReturnValue") => Champ(n)[0] != 0;
    public double Reel(string n = "ReturnValue") => Champ(n).Length == 8 ? BinaryPrimitives.ReadDoubleLittleEndian(Champ(n)) : BinaryPrimitives.ReadSingleLittleEndian(Champ(n));
    public Vec3 Vecteur(string n = "ReturnValue") { var c = Champ(n); return new(BinaryPrimitives.ReadDoubleLittleEndian(c), BinaryPrimitives.ReadDoubleLittleEndian(c[8..]), BinaryPrimitives.ReadDoubleLittleEndian(c[16..])); }
    public Nom Nom(string n = "ReturnValue") { var c = Champ(n); return new(BinaryPrimitives.ReadUInt32LittleEndian(c), BinaryPrimitives.ReadUInt32LittleEndian(c[4..])); }
    public (ulong Adr, int Nombre) Liste(string n = "ReturnValue") { var c = Champ(n); return (BinaryPrimitives.ReadUInt64LittleEndian(c), BinaryPrimitives.ReadInt32LittleEndian(c[8..])); }
}

/// <summary>Effet actif sur un personnage.</summary>
public readonly record struct Effet(string Nom, ulong Identifiant, float Duree);

/// <summary>Le jeu en cours : personnage, attributs, effets et appels.</summary>
public sealed partial class Jeu : IDisposable
{
    public Memoire M { get; }
    public Unreal U { get; }
    public Pont? P { get; private set; }

    public ulong Instance { get; private set; }
    public ulong Controleur { get; private set; }
    public ulong Pion { get; private set; }
    public ulong Capacites { get; private set; }
    public ulong Camera { get; private set; }
    public ulong Mouvement { get; private set; }
    public ulong Monde { get; private set; }
    public IntPtr Fenetre { get; private set; }

    /// <summary>Change à chaque nouveau personnage chargé.</summary>
    public int Generation { get; private set; }

    public Jeu(int pid)
    {
        M = new Memoire(pid);
        try
        {
            U = new Unreal(M);
            U.LireObjets(); U.Verifier();
            Instance = U.Instances(c => c.EndsWith("GameInstance_C")).FirstOrDefault();
            if (Instance == 0) throw new ErreurMoteur(Tr("Le jeu n'a pas fini de démarrer."));
        }
        catch { M.Dispose(); throw; }
    }

    public string Chemin => M.Chemin();

    /// <summary>Relit la chaîne partie → joueur → personnage. Faux au menu ou pendant un chargement.</summary>
    public bool Actualiser()
    {
        ulong joueurs = U.Champ(Instance, "LocalPlayers"), joueur = joueurs == 0 ? 0 : M.Ptr(joueurs);
        ulong pc = joueur == 0 ? 0 : U.Champ(joueur, "PlayerController"), pion = pc == 0 ? 0 : U.Champ(pc, "Pawn");
        if (pion == 0 || !U.Proprietes(U.ClasseDe(pion)).ContainsKey("CameraSpringArm") || !U.Existe(pion)) { Pion = 0; return false; }
        ulong asc = U.Champ(pion, "AbilitySystemComponent"), cam = U.Champ(pc, "PlayerCameraManager"), mv = U.Champ(pion, "CharacterMovement");
        if (asc == 0 || cam == 0 || mv == 0 || M.Lire<int>(asc + (ulong)U.Offset(asc, "SpawnedAttributes") + 8) == 0) { Pion = 0; return false; }
        if (pion != _dernierPion || asc != Capacites) { Generation++; _attributs = null; _surcharges.Clear(); _dernierPion = pion; }
        Controleur = pc; Pion = pion; Capacites = asc; Camera = cam; Mouvement = mv;
        ulong niveau = U.ParentDe(pion); Monde = niveau == 0 ? 0 : U.ParentDe(niveau);
        return Monde != 0;
    }
    ulong _dernierPion;

#if ESSAIS
    /// <summary>Pour les essais : se croire en ligne.</summary>
    public static volatile bool SimulerServeur;
#endif
    /// <summary>
    /// Vrai si ce jeu fait autorité sur la partie : seul hors ligne, en écran partagé, ou quand d'autres sont reliés à lui.
    /// En ligne, c'est un serveur qui la détient, même quand on y joue seul : il ignore ce qu'on change ici.
    /// </summary>
    public bool EstHote()
    {
#if ESSAIS
        if (SimulerServeur) return false;
#endif
        ulong reseau = U.Champ(Monde, "NetDriver");
        return (reseau == 0 || U.Champ(reseau, "ServerConnection") == 0) && M.Lire<byte>(Pion + (ulong)U.Offset(Pion, "Role")) == 3;
    }

    /// <summary>Nombre de joueurs présents, celui-ci compris.</summary>
    public int Joueurs() { ulong etat = U.Champ(Monde, "GameState"); return etat == 0 ? 1 : Math.Clamp(M.Lire<int>(etat + (ulong)U.Offset(etat, "PlayerArray") + 8), 1, 99); }

    public void PreparerPont()
    {
        if (P == null)
        {
            var (f, t) = Natif.FenetreDuJeu(M.Pid); if (t == 0) throw new JeuOccupe();
            Fenetre = f; P = new Pont(M, U, t);
        }
        P.Accrocher(Camera);
    }

    // ---------------------------------------------------------------- appels
    readonly Dictionary<string, ulong> _modeles = [];
    public ulong Modele(string classe)
    {
        if (!_modeles.TryGetValue(classe, out ulong a)) _modeles[classe] = a = U.Modele(classe);
        return a != 0 ? a : throw new ErreurMoteur(Trf($"« {classe} » absent de cette version du jeu."));
    }

    readonly Dictionary<string, ulong> _classes = [];
    public ulong Classe(string classe)
    {
        if (!_classes.TryGetValue(classe, out ulong a)) _classes[classe] = a = U.Trouver(classe);
        return a != 0 ? a : throw new ErreurMoteur(Trf($"« {classe} » absent de cette version du jeu."));
    }

    /// <summary>Lot d'appels préparés, exécutés d'un seul trait par le jeu.</summary>
    public sealed class Lot(Jeu j)
    {
        readonly List<Appel> _appels = []; readonly List<Fonction> _f = [];
        public int Nombre => _f.Count;

        public Lot Ajouter(ulong objet, string fonction, params (string Nom, object Valeur)[] args)
        {
            var f = j.U.Fonction(fonction); int ix = j.U.IndexDe(objet); if (ix < 0) throw new ObjetDisparu();
            var b = new byte[Math.Max(f.TailleParams, 1)];
            foreach (var (nom, v) in args)
            {
                if (!f.Params.TryGetValue(nom, out var p)) throw new ErreurMoteur(Trf($"Paramètre « {nom} » absent de {fonction}."));
                ulong o = Ranger(b.AsSpan(p.Offset), p, v);
                if (o != 0) { int k = j.U.IndexDe(o); if (k < 0) throw new ObjetDisparu(); _appels.Add(new(o, k, 0, null)); }
            }
            _appels.Add(new(objet, ix, f.Adresse, b)); _f.Add(f); return this;
        }

        /// <summary>Rien de la suite n'est exécuté si l'un de ces objets a disparu.</summary>
        public Lot Exiger(params ulong[] objets) { foreach (ulong o in objets) { int k = j.U.IndexDe(o); if (k < 0) throw new ObjetDisparu(); _appels.Add(new(o, k, 0, null)); } return this; }

        static ulong Ranger(Span<byte> d, Propriete p, object v)
        {
            switch (v)
            {
                case bool x: d[0] = x ? (byte)1 : (byte)0; break;
                case byte[] x: x.CopyTo(d); break;
                case Nom x: BinaryPrimitives.WriteUInt64LittleEndian(d, x); break;
                case Vec3 x: BinaryPrimitives.WriteDoubleLittleEndian(d, x.X); BinaryPrimitives.WriteDoubleLittleEndian(d[8..], x.Y); BinaryPrimitives.WriteDoubleLittleEndian(d[16..], x.Z); break;
                case ulong x:
                    BinaryPrimitives.WriteUInt64LittleEndian(d, x);
                    return p.Genre is "ObjectProperty" or "ObjectPtrProperty" or "ClassProperty" or "ClassPtrProperty" ? x : 0;
                default:
                    if (p.Genre == "FloatProperty") BinaryPrimitives.WriteSingleLittleEndian(d, Convert.ToSingle(v));
                    else if (p.Genre == "DoubleProperty") BinaryPrimitives.WriteDoubleLittleEndian(d, Convert.ToDouble(v));
                    else if (p.Taille == 1) d[0] = Convert.ToByte(v);
                    else BinaryPrimitives.WriteInt32LittleEndian(d, Convert.ToInt32(v));
                    break;
            }
            return 0;
        }

        public List<Retour> Lancer()
        {
            if (_f.Count == 0) return [];
            if (j.P == null) throw new JeuOccupe();
            var r = j.P.Lancer(_appels); return r.Select((d, i) => new Retour(_f[i], d)).ToList();
        }
    }

    public Retour Appeler(ulong objet, string fonction, params (string Nom, object Valeur)[] args) => new Lot(this).Ajouter(objet, fonction, args).Lancer()[0];
    /// <summary>Appel d'une fonction statique : l'objet est le modèle de sa classe.</summary>
    public Retour Statique(string fonction, params (string Nom, object Valeur)[] args) => Appeler(Modele(fonction[..fonction.LastIndexOf('.')]), fonction, args);

    /// <summary>Tableau d'étiquettes prêt à passer en paramètre.</summary>
    public byte[] TableauEtiquettes(params string[] noms)
    {
        var r = new byte[16]; if (noms.Length == 0) return r;
        var b = noms.SelectMany(n => U.Etiquette(n).Octets()).ToArray();
        BinaryPrimitives.WriteUInt64LittleEndian(r, P!.Deposer(b)); BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(8), noms.Length); BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(12), noms.Length);
        return r;
    }

    public byte[] Texte(string s)
    {
        var r = new byte[16]; BinaryPrimitives.WriteUInt64LittleEndian(r, P!.Deposer(Encoding.Unicode.GetBytes(s + "\0")));
        BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(8), s.Length + 1); BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(12), s.Length + 1); return r;
    }

    public string LireTexte(ReadOnlySpan<byte> chaine)
    {
        ulong a = BinaryPrimitives.ReadUInt64LittleEndian(chaine); int n = BinaryPrimitives.ReadInt32LittleEndian(chaine[8..]);
        return n is <= 1 or > 4000 ? "" : Encoding.Unicode.GetString(M.Octets(a, (n - 1) * 2));
    }

    /// <summary>Traduit des étiquettes en noms affichés par le jeu, dans sa langue.</summary>
    public string[] Titres(IReadOnlyList<string> etiquettes)
    {
        const string f1 = "InventorySystem.InventoryHelperLibrary.GetTypeTitle";
        var a = new Lot(this); ulong ih = Modele("InventorySystem.InventoryHelperLibrary");
        foreach (var e in etiquettes) a.Ajouter(ih, f1, ("ContextObject", Controleur), ("TypeTag", U.Etiquette(e)), ("IsTiered", false));
        return Textes(a.Lancer().Select(r => r.Champ("ReturnValue").ToArray()).ToList());
    }

    public string[] Textes(IReadOnlyList<byte[]> textes)
    {
        var b = new Lot(this); ulong kt = Modele("Engine.KismetTextLibrary");
        foreach (var t in textes) b.Ajouter(kt, "Engine.KismetTextLibrary.Conv_TextToString", ("InText", t));
        return b.Lancer().Select(r => LireTexte(r.Champ("ReturnValue"))).ToArray();
    }

    // ---------------------------------------------------------------- attributs
    readonly record struct Attribut(ulong Jeu, int Offset, ulong Champ, string Classe);
    Dictionary<string, Attribut>? _attributs;
    readonly Dictionary<string, (float Base, float Voulu)> _surcharges = [];

    Dictionary<string, Attribut> Attributs()
    {
        if (_attributs != null) return _attributs;
        var r = new Dictionary<string, Attribut>(); ulong l = Capacites + (ulong)U.Offset(Capacites, "SpawnedAttributes"), q = M.Ptr(l); int n = M.Lire<int>(l + 8);
        for (int i = 0; i < n && i < 64; i++)
        {
            ulong s = M.Ptr(q + (ulong)i * 8); if (s == 0) continue;
            string c = U.NomClasse(s);
            foreach (var p in U.Proprietes(U.ClasseDe(s)).Values) if (U.NomStructure(p) == "GameplayAttributeData") r[p.Nom] = new(s, p.Offset, p.Adresse, c);
        }
        return _attributs = r;
    }

    public IEnumerable<string> NomsAttributs => Attributs().Keys;
    public bool AttributExiste(string n) => Attributs().ContainsKey(n);

    public (float Base, float Actuel) Lire(string n)
    {
        if (!Attributs().TryGetValue(n, out var a)) throw new ErreurMoteur(Trf($"Attribut « {n} » absent de cette version du jeu."));
        ulong v = M.Lire<ulong>(a.Jeu + (ulong)a.Offset + 8); return (BitConverter.Int32BitsToSingle((int)v), BitConverter.Int32BitsToSingle((int)(v >> 32)));
    }

    /// <summary>Écrit un attribut : valeur de base, valeur actuelle, puis agrégateur du jeu, et prévient l'interface du jeu.</summary>
    public void Ecrire(string n, float v, float? actuel = null, bool prevenir = true)
    {
        if (!Attributs().TryGetValue(n, out var a)) throw new ErreurMoteur(Trf($"Attribut « {n} » absent de cette version du jeu."));
        ulong d = a.Jeu + (ulong)a.Offset; var ancien = M.Octets(d, 16);
        M.Ecrire(d + 8, (uint)BitConverter.SingleToInt32Bits(v) | (ulong)(uint)BitConverter.SingleToInt32Bits(actuel ?? v) << 32);
        ulong g = Agregateur(a.Champ); if (g != 0) M.Ecrire(g + 0x4C, v);
        if (!prevenir) return;
        string f = $"SpicewoodGAS.{a.Classe}.OnRep_{n}";
        if (P != null && U.ConnaitFonction(f) && U.Fonction(f) is { Params.Count: 1 } fo) Appeler(a.Jeu, f, (fo.Params.Keys.First(), ancien));
    }

    ulong Agregateur(ulong champ)
    {
        ulong l = Capacites + (ulong)U.Offset(Capacites, "ActiveGameplayEffects") + 0x148, q = M.Ptr(l); int n = M.Lire<int>(l + 8);
        if (q == 0 || n is <= 0 or > 1000) return 0;
        var d = M.Octets(q, n * 0x50);
        for (int i = 0; i < n; i++) if (BitConverter.ToUInt64(d, i * 0x50 + 0x10) == champ) return BitConverter.ToUInt64(d, i * 0x50 + 0x38);
        return 0;
    }

    /// <summary>Valeur finale attendue : l'équipement du joueur continue de s'ajouter à la nouvelle base.</summary>
    static float Final(float voulu, float baseActuelle, float actuel) => Math.Abs(baseActuelle) > 1e-6f ? voulu * (actuel / baseActuelle) : voulu + (actuel - baseActuelle);

    /// <summary>Impose une valeur en gardant l'originale en mémoire. À rappeler régulièrement : ne réécrit que si le jeu l'a changée.</summary>
    public void Imposer(string n, float v)
    {
        var (b, c) = Lire(n);
        if (_surcharges.TryGetValue(n, out var s)) { if (s.Voulu == v && Math.Abs(b - v) <= Math.Abs(v) * 1e-4f) return; _surcharges[n] = s with { Voulu = v }; }
        else _surcharges[n] = (b, v);
        Ecrire(n, v, Final(v, b, c));
    }

    /// <summary>Multiplie la valeur d'origine.</summary>
    public void Multiplier(string n, float x)
    {
        float origine = _surcharges.TryGetValue(n, out var s) ? s.Base : Lire(n).Base; Imposer(n, origine * x);
    }

    public void Rendre(string n) { if (_surcharges.Remove(n, out var s)) { var (b, c) = Lire(n); Ecrire(n, s.Base, Final(s.Base, b, c)); } }

    // ---------------------------------------------------------------- suites différées
    readonly List<(long Quand, Action Quoi)> _suites = [];
    public void PlusTard(int ms, Action quoi) => _suites.Add((Environment.TickCount64 + ms, quoi));
    public void FaireLesSuites(bool toutes = false)
    {
        for (int i = _suites.Count - 1; i >= 0; i--) if (toutes || Environment.TickCount64 >= _suites[i].Quand) { var a = _suites[i].Quoi; _suites.RemoveAt(i); a(); }
    }

    // ---------------------------------------------------------------- effets et statuts
    public List<Effet> Effets(ulong asc)
    {
        ulong l = asc + (ulong)U.Offset(asc, "ActiveGameplayEffects") + 0x130, q = M.Ptr(l); int n = M.Lire<int>(l + 8); var r = new List<Effet>();
        if (q == 0 || n is <= 0 or > 400) return r;
        for (int i = 0; i < n; i++)
        {
            var d = M.Octets(q + (ulong)i * 0x360, 0x70); ulong def = BitConverter.ToUInt64(d, 0x18);
            if (def != 0) r.Add(new(U.NomObjet(def), BitConverter.ToUInt64(d, 0xC), BitConverter.ToSingle(d, 0x68)));
        }
        return r;
    }

    public bool AEffet(string nom) => Effets(Capacites).Any(e => e.Nom == nom);

    public void AppliquerStatut(string etiquette, ulong cible = 0) => Statique("SpicewoodGAS.SWGameplayEffectLibrary.ApplyStatusEffectFromTag",
        ("StatusEffectTag", U.Etiquette(etiquette)), ("Target", cible == 0 ? Pion : cible), ("ApplyToPlayers", true), ("ApplyToMobs", true));

    readonly Dictionary<string, ulong> _definitions = [];
    /// <summary>
    /// Applique un effet du jeu comme si le personnage se l'était donné lui-même : ses propres valeurs servent au calcul.
    /// Sans auteur, certains effets valent zéro ; le voile d'ombre, par exemple, immobiliserait le joueur.
    /// </summary>
    public void SeDonner(string effet)
    {
        if (!_definitions.TryGetValue(effet, out ulong d) || !U.Existe(d)) { U.LireObjets(); d = U.PremierNomme(effet); if (d == 0) throw new ErreurMoteur(Trf($"Effet « {effet} » absent de cette version du jeu.")); _definitions[effet] = d; }
        var fiche = Statique("GameplayAbilities.AbilitySystemBlueprintLibrary.MakeSpecHandle", ("InGameplayEffect", d), ("InInstigator", Pion), ("InEffectCauser", Pion), ("InLevel", 1f)).Champ("ReturnValue").ToArray();
        if (BitConverter.ToUInt64(fiche) == 0) throw new ErreurMoteur(Tr("Le jeu a refusé cet effet."));
        Appeler(Capacites, "GameplayAbilities.AbilitySystemComponent.BP_ApplyGameplayEffectSpecToSelf", ("SpecHandle", fiche));
    }

    public void RetirerEffet(string nom)
    {
        var lot = new Lot(this);
        foreach (var e in Effets(Capacites).Where(e => e.Nom == nom))
            lot.Ajouter(Capacites, "GameplayAbilities.AbilitySystemComponent.RemoveActiveGameplayEffect", ("Handle", BitConverter.GetBytes(e.Identifiant)), ("StacksToRemove", -1));
        lot.Lancer();
    }

    /// <summary>Envoie un événement de jeu au personnage.</summary>
    public void Evenement(string etiquette, ulong cible = 0, byte[]? donnees = null)
    {
        var ev = new byte[0xB0]; BinaryPrimitives.WriteUInt64LittleEndian(ev, U.Etiquette(etiquette));
        BinaryPrimitives.WriteUInt64LittleEndian(ev.AsSpan(8), Pion); BinaryPrimitives.WriteUInt64LittleEndian(ev.AsSpan(16), cible);
        donnees?.CopyTo(ev, 0x88);
        if (cible != 0 && !U.Existe(cible)) throw new ObjetDisparu();
        Statique("GameplayAbilities.AbilitySystemBlueprintLibrary.SendGameplayEventToActor", ("Actor", Pion), ("EventTag", U.Etiquette(etiquette)), ("Payload", ev));
    }

    public void Dispose() { try { P?.Decrocher(); } catch { } M.Dispose(); }
}
