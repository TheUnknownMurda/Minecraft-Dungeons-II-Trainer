using System.Buffers.Binary;
using System.Text;

namespace DungeonsTrainer.Moteur;

/// <summary>Propriété d'une classe ou d'une structure du jeu.</summary>
public sealed record Propriete(string Nom, string Genre, int Offset, int Taille, ulong Type, ulong Type2, byte OctetBool, byte MasqueBool, ulong Adresse);

/// <summary>Fonction du jeu, avec ses paramètres.</summary>
public sealed record Fonction(ulong Adresse, int Index, int TailleParams, Dictionary<string, Propriete> Params);

/// <summary>Nom interne du jeu (index dans la table des noms).</summary>
public readonly record struct Nom(uint Index, uint Numero)
{
    public static implicit operator ulong(Nom n) => n.Index | (ulong)n.Numero << 32;
    public byte[] Octets() { var b = new byte[8]; BinaryPrimitives.WriteUInt64LittleEndian(b, this); return b; }
}

public readonly record struct Vec3(double X, double Y, double Z)
{
    public static Vec3 operator +(Vec3 a, Vec3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vec3 operator -(Vec3 a, Vec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public double Distance(Vec3 b) => Math.Sqrt((X - b.X) * (X - b.X) + (Y - b.Y) * (Y - b.Y) + (Z - b.Z) * (Z - b.Z));
}

/// <summary>
/// Lecture des structures d'Unreal Engine 5.6 : table des noms, table des objets, classes et fonctions.
/// Tout est retrouvé par balayage puis par nom, pour rester valable après une mise à jour du jeu.
/// </summary>
public sealed class Unreal
{
    struct Objet { public ulong Adr, Classe, Parent; public uint Nom, Num, Drapeaux; }

    readonly Memoire _m;
    readonly List<byte[]?> _noms = [];
    readonly Dictionary<ulong, Dictionary<string, Propriete>> _props = [];
    readonly Dictionary<string, Fonction?> _fonctions = [];
    readonly Dictionary<string, uint> _etiquettes = new(StringComparer.OrdinalIgnoreCase);
    Objet[] _obj = [];
    int[] _suivant = [];
    Dictionary<string, int> _tete = new(StringComparer.OrdinalIgnoreCase);
    Dictionary<ulong, int> _parAdresse = [];
    ulong _table, _pool;

    public (ulong Debut, ulong Fin) Code { get; }
    public ulong AdresseObjets => _table;
    public int NombreObjets => _m.Lire<int>(_table + 0x14);

    public Unreal(Memoire m)
    {
        _m = m;
        var (code, data) = Sections();
        Code = code;
        Localiser(data, true);
        if (_pool == 0) Localiser(data, false);
        if (_table == 0 || _pool == 0) throw new ErreurMoteur(Tr("Le jeu n'a pas fini de démarrer."));
        if (Nommer(0) != "None") throw new ErreurMoteur(Tr("Table des noms introuvable : version du jeu non reconnue."));
    }

    ((ulong, ulong) Code, (ulong Debut, ulong Fin) Data) Sections()
    {
        var h = _m.Octets(_m.Base, 0x1000);
        int pe = BitConverter.ToInt32(h, 0x3C), n = BitConverter.ToUInt16(h, pe + 6), o = pe + 24 + BitConverter.ToUInt16(h, pe + 20);
        (ulong, ulong) code = default, data = default;
        for (int i = 0; i < n; i++, o += 40)
        {
            string nom = Encoding.ASCII.GetString(h, o, 8).TrimEnd('\0');
            ulong debut = _m.Base + BitConverter.ToUInt32(h, o + 12), fin = debut + BitConverter.ToUInt32(h, o + 8);
            if (nom == ".text") code = (debut, fin);
            if (nom == ".data") data = (debut, fin);
        }
        if (code.Item1 == 0 || data.Item1 == 0) throw new ErreurMoteur(Tr("Le jeu n'a pas fini de démarrer."));
        return (code, data);
    }

    void Localiser((ulong Debut, ulong Fin) data, bool aligne)
    {
        var d = _m.Bloc(data.Debut, (int)(data.Fin - data.Debut));
        for (int o = 8; o + 0x20 <= d.Length; o += 8)
        {
            ulong p = BitConverter.ToUInt64(d, o);
            if (p < 0x10000 || p > 0x7FFFFFFFFFFF) continue;
            if (_table == 0)
            {
                int max = BitConverter.ToInt32(d, o + 0x10), num = BitConverter.ToInt32(d, o + 0x14), mc = BitConverter.ToInt32(d, o + 0x18), nc = BitConverter.ToInt32(d, o + 0x1C);
                if (max is > 0x10000 and <= 0x8000000 && num > 5000 && num <= max && nc == (num + 65535) / 65536 && mc >= nc && mc <= max / 65536 + 1 && TableValide(p)) _table = data.Debut + (ulong)o;
            }
            if (_pool == 0 && (!aligne || (p & 0xFFF) == 0))
            {
                uint bloc = BitConverter.ToUInt32(d, o - 8), curseur = BitConverter.ToUInt32(d, o - 4);
                if (bloc is > 0 and < 8192 && curseur <= 0x20000)
                {
                    var t = _m.Octets(p, 32);
                    if (t[2] == 'N' && t[3] == 'o' && t[4] == 'n' && t[5] == 'e' && Encoding.ASCII.GetString(t, 8, 12) == "ByteProperty") _pool = data.Debut + (ulong)o;
                }
            }
            if (_table != 0 && _pool != 0) return;
        }
    }

    bool TableValide(ulong blocs)
    {
        ulong b = _m.Ptr(blocs); if (b == 0) return false;
        int bons = 0;
        for (uint i = 1; i < 6; i++)
        {
            ulong a = _m.Ptr(b + i * 0x18);
            if (a != 0 && _m.Lire<uint>(a + 0xC) == i) bons++;
        }
        return bons >= 4;
    }

    // ---------------------------------------------------------------- noms
    public string Nommer(uint index, uint numero = 0)
    {
        int b = (int)(index >> 16), o = (int)(index & 0xFFFF) * 2;
        if (b > 8192) return "?";
        for (int essai = 0; essai < 2; essai++)
        {
            while (_noms.Count <= b) _noms.Add(null);
            var d = _noms[b];
            if (d == null || essai == 1)
            {
                ulong a = _m.Ptr(_pool + (ulong)b * 8);
                if (a == 0) return "?";
                _noms[b] = d = _m.Bloc(a, 0x20000);
            }
            int e = BitConverter.ToUInt16(d, o), l = e >> 6;
            if (l == 0 || o + 2 + l * ((e & 1) + 1) > d.Length) continue;
            string s = (e & 1) == 1 ? Encoding.Unicode.GetString(d, o + 2, l * 2) : Encoding.Latin1.GetString(d, o + 2, l);
            return numero == 0 ? s : s + "_" + (numero - 1);
        }
        return "?";
    }

    public string Nommer(Nom n) => Nommer(n.Index, n.Numero);
    public string NomA(ulong a) { var n = _m.Lire<Nom>(a); return Nommer(n.Index, n.Numero); }
    public string NomA(ReadOnlySpan<byte> d, int o) => Nommer(BinaryPrimitives.ReadUInt32LittleEndian(d[o..]), BinaryPrimitives.ReadUInt32LittleEndian(d[(o + 4)..]));

    /// <summary>Étiquettes « SW.* » du jeu (statuts, objets, monstres, événements).</summary>
    public Nom Etiquette(string nom)
    {
        if (_etiquettes.Count == 0) LireEtiquettes();
        if (Reperer(nom) is { } n) return n;
        LireEtiquettes();
        return Reperer(nom) ?? throw new ErreurMoteur(Trf($"Le jeu ne connaît pas « {nom} »."));
    }

    /// <summary>« Dungeon_0 » : le jeu range à part le numéro qui termine un nom.</summary>
    Nom? Reperer(string nom)
    {
        if (_etiquettes.TryGetValue(nom, out var i)) return new(i, 0);
        int t = nom.LastIndexOf('_'); string fin = nom[(t + 1)..];
        return t > 0 && fin.Length is > 0 and < 9 && fin.All(char.IsAsciiDigit) && (fin == "0" || fin[0] != '0') && _etiquettes.TryGetValue(nom[..t], out i) ? new(i, uint.Parse(fin) + 1) : null;
    }

    public bool ConnaitEtiquette(string nom) { if (_etiquettes.Count == 0) LireEtiquettes(); return Reperer(nom) != null; }

    void LireEtiquettes()
    {
        int blocs = _m.Lire<int>(_pool - 8), fin = _m.Lire<int>(_pool - 4);
        for (int b = 0; b <= blocs && b < 8192; b++)
        {
            var d = _m.Bloc(_m.Ptr(_pool + (ulong)b * 8), 0x20000); int o = 0, max = b == blocs ? fin : d.Length;
            while (o + 5 <= max)
            {
                int e = BitConverter.ToUInt16(d, o), l = e >> 6; if (l == 0) break;
                if ((e & 1) == 0 && l > 3 && (d[o + 2] | 32) == 's' && (d[o + 3] | 32) == 'w' && d[o + 4] == '.') _etiquettes[Encoding.Latin1.GetString(d, o + 2, l)] = (uint)(b << 16 | o >> 1);
                o += 2 + ((e & 1) == 1 ? l * 2 : l); o = o + 1 & ~1;
            }
        }
    }

    // ---------------------------------------------------------------- objets
    /// <summary>Relit toute la table des objets du jeu.</summary>
    public void LireObjets()
    {
        int n = NombreObjets; ulong blocs = _m.Ptr(_table); var ptrs = new ulong[n];
        Parallel.For(0, (n + 65535) / 65536, c =>
        {
            int l = Math.Min(65536, n - c * 65536); var d = _m.Bloc(_m.Ptr(blocs + (ulong)c * 8), l * 0x18);
            for (int i = 0; i < l; i++) ptrs[c * 65536 + i] = BitConverter.ToUInt64(d, i * 0x18);
        });
        var obj = new Objet[n];
        Parallel.For(0, (n + 4095) / 4096, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount / 2) }, t =>
        {
            Span<byte> d = stackalloc byte[0x28];
            for (int i = t * 4096, f = Math.Min(n, i + 4096); i < f; i++)
            {
                ulong a = ptrs[i];
                if (a == 0 || !_m.Lire(a, d) || BinaryPrimitives.ReadInt32LittleEndian(d[0xC..]) != i) continue;
                obj[i] = new Objet
                {
                    Adr = a, Drapeaux = BinaryPrimitives.ReadUInt32LittleEndian(d[8..]), Classe = BinaryPrimitives.ReadUInt64LittleEndian(d[0x10..]),
                    Nom = BinaryPrimitives.ReadUInt32LittleEndian(d[0x18..]), Num = BinaryPrimitives.ReadUInt32LittleEndian(d[0x1C..]), Parent = BinaryPrimitives.ReadUInt64LittleEndian(d[0x20..])
                };
            }
        });
        var tete = new Dictionary<string, int>(200_000, StringComparer.OrdinalIgnoreCase); var suiv = new int[n]; var adr = new Dictionary<ulong, int>(n);
        var dernier = new Dictionary<uint, int>(200_000);
        for (int i = 0; i < n; i++)
        {
            suiv[i] = -1; if (obj[i].Adr == 0) continue;
            adr[obj[i].Adr] = i;
            if (dernier.TryGetValue(obj[i].Nom, out int d)) suiv[d] = i; else tete.TryAdd(Nommer(obj[i].Nom), i);
            dernier[obj[i].Nom] = i;
        }
        _obj = obj; _suivant = suiv; _tete = tete; _parAdresse = adr;
    }

    public string NomObjet(ulong a) => a == 0 ? "None" : NomA(a + 0x18);
    public ulong ClasseDe(ulong a) => _m.Ptr(a + 0x10);
    public string NomClasse(ulong a) => a == 0 ? "None" : NomObjet(ClasseDe(a));
    public ulong ParentDe(ulong a) => _m.Ptr(a + 0x20);

    /// <summary>Vrai si l'adresse est toujours celle d'un objet vivant.</summary>
    public bool Existe(ulong a) => a != 0 && IndexDe(a) >= 0;

    public int IndexDe(ulong a)
    {
        int i = _m.Lire<int>(a + 0xC);
        if (i < 0 || i >= NombreObjets) return -1;
        ulong bloc = _m.Ptr(_m.Ptr(_table) + (ulong)(i >> 16) * 8);
        return _m.Ptr(bloc + (ulong)(i & 0xFFFF) * 0x18) == a ? i : -1;
    }

    IEnumerable<int> ParNom(string nom) { if (_tete.TryGetValue(nom, out int i)) for (; i >= 0; i = _suivant[i]) yield return i; }

    /// <summary>Objet natif par chemin, par exemple « Engine.Actor.K2_GetActorLocation ».</summary>
    public ulong Trouver(string chemin)
    {
        var p = chemin.Split('.');
        foreach (int i in ParNom(p[^1]))
        {
            ulong a = _obj[i].Parent; int k = p.Length - 2;
            for (; k > 0 && a != 0 && _parAdresse.TryGetValue(a, out int j) && Nommer(_obj[j].Nom).Equals(p[k], StringComparison.OrdinalIgnoreCase); k--) a = _obj[j].Parent;
            if (k == 0 && a != 0 && _parAdresse.TryGetValue(a, out int q) && _obj[q].Parent == 0 && Nommer(_obj[q].Nom).Equals("/Script/" + p[0], StringComparison.OrdinalIgnoreCase)) return _obj[i].Adr;
        }
        return 0;
    }

    /// <summary>Objet modèle (« Default__ ») d'une classe native, utilisé pour appeler ses fonctions statiques.</summary>
    public ulong Modele(string classe) { int k = classe.IndexOf('.'); return Trouver(classe[..k] + ".Default__" + classe[(k + 1)..]); }

    /// <summary>Premier objet portant exactement ce nom, tous paquets confondus.</summary>
    public ulong PremierNomme(string nom) { foreach (int i in ParNom(nom)) if (_obj[i].Num == 0) return _obj[i].Adr; return 0; }

    /// <summary>Objets vivants dont la classe porte ce nom (hors modèles).</summary>
    /// <summary>Noms des classes chargées qui descendent d'une classe.</summary>
    public IEnumerable<string> ClassesFilles(string classe) => _obj.Where(o => o.Adr != 0 && _parAdresse.TryGetValue(o.Classe, out int c) && Nommer(_obj[c].Nom).EndsWith("Class")).Select(o => o.Adr)
        .Where(a => { ulong x = a; for (int i = 0; x != 0 && i < 30; i++, x = _m.Ptr(x + 0x40)) if (NomObjet(x) == classe) return true; return false; }).Select(NomObjet);

    public IEnumerable<ulong> Instances(Func<string, bool> classe)
    {
        var cache = new Dictionary<ulong, bool>();
        foreach (var o in _obj)
        {
            if (o.Adr == 0 || (o.Drapeaux & 0x10) != 0 || !_parAdresse.TryGetValue(o.Classe, out int c)) continue;
            if (!cache.TryGetValue(o.Classe, out bool ok)) cache[o.Classe] = ok = classe(Nommer(_obj[c].Nom, _obj[c].Num));
            if (ok) yield return o.Adr;
        }
    }

    public bool ParentAppelle(ulong a, string classe)
    {
        for (int k = 0; a != 0 && k < 12; k++, a = ParentDe(a)) if (NomClasse(a) == classe) return true;
        return false;
    }

    public bool EstUn(ulong objet, string classe)
    {
        ulong c = ClasseDe(objet);
        for (int k = 0; c != 0 && k < 40; k++, c = _m.Ptr(c + 0x40)) if (NomObjet(c) == classe) return true;
        return false;
    }

    // ---------------------------------------------------------------- propriétés et fonctions
    public Dictionary<string, Propriete> Proprietes(ulong structure)
    {
        if (_props.TryGetValue(structure, out var r)) return r;
        r = [];
        for (ulong s = structure; s != 0; s = _m.Ptr(s + 0x40))
        {
            int garde = 0;
            for (ulong f = _m.Ptr(s + 0x50); f != 0 && garde++ < 4000;)
            {
                var d = _m.Octets(f, 0x90); string nom = NomA(d, 0x20), genre = NomA(BitConverter.ToUInt64(d, 8));
                r.TryAdd(nom, new(nom, genre, BitConverter.ToInt32(d, 0x48), BitConverter.ToInt32(d, 0x34), BitConverter.ToUInt64(d, 0x78), BitConverter.ToUInt64(d, 0x80), d[0x79], d[0x7B], f));
                f = BitConverter.ToUInt64(d, 0x18);
            }
        }
        if (r.Count > 0) _props[structure] = r;
        return r;
    }

    public string NomStructure(Propriete p) => p.Genre == "StructProperty" ? NomObjet(p.Type) : "";

    public Propriete Prop(ulong objet, string nom) =>
        Proprietes(ClasseDe(objet)).TryGetValue(nom, out var p) ? p : throw new ErreurMoteur(Trf($"« {nom} » introuvable dans {NomClasse(objet)}."));

    public int Offset(ulong objet, string nom) => Prop(objet, nom).Offset;
    public ulong Champ(ulong objet, string nom) => objet == 0 ? 0 : _m.Ptr(objet + (ulong)Offset(objet, nom));

    public Fonction Fonction(string chemin)
    {
        if (!_fonctions.TryGetValue(chemin, out var f))
        {
            ulong a = Trouver(chemin);
            _fonctions[chemin] = f = a == 0 ? null : new(a, _m.Lire<int>(a + 0xC), _m.Lire<ushort>(a + 0xB6), Proprietes(a));
        }
        return f ?? throw new ErreurMoteur(Trf($"Fonction « {chemin} » absente de cette version du jeu."));
    }

    public bool ConnaitFonction(string chemin) { try { Fonction(chemin); return true; } catch (ErreurMoteur) { return false; } }

    /// <summary>Contrôle que la disposition mémoire est bien celle attendue.</summary>
    public void Verifier()
    {
        ulong v = Trouver("CoreUObject.Vector"); var p = v == 0 ? [] : Proprietes(v);
        if (!(p.TryGetValue("X", out var x) && x.Offset == 0 && p.TryGetValue("Y", out var y) && y.Offset == 8 && p.TryGetValue("Z", out var z) && z.Offset == 16))
            throw new JeuInconnu();
    }
}
