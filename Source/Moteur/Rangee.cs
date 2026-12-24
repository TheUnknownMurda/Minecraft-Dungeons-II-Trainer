using System.Buffers.Binary;

namespace DungeonsTrainer.Moteur;

/// <summary>Une structure du jeu copiée ici et lue champ par champ : les décalages viennent du jeu, pas du trainer.</summary>
public readonly struct Rangee(Jeu j, ulong structure, byte[] d, int o = 0)
{
    readonly Jeu _j = j; readonly ulong _s = structure; readonly byte[] _d = d; readonly int _o = o;

    Propriete P(string n) => _j.U.Proprietes(_s).TryGetValue(n, out var p) ? p : throw new ErreurMoteur(Trf($"« {n} » introuvable dans {_j.U.NomObjet(_s)}."));
    ReadOnlySpan<byte> A(string n) => _d.AsSpan(_o + P(n).Offset);

    public bool Connait(string n) => _j.U.Proprietes(_s).ContainsKey(n);
    public string Nom(string n) => _j.U.NomA(_d, _o + P(n).Offset);
    public int Entier(string n, int rang = 0) => BinaryPrimitives.ReadInt32LittleEndian(A(n)[(rang * 4)..]);
    public byte Octet(string n) => A(n)[0];
    public bool Vrai(string n) { var p = P(n); return (_d[_o + p.Offset + p.OctetBool] & p.MasqueBool) != 0; }
    public Vec3 Vecteur(string n) { var a = A(n); return new(BinaryPrimitives.ReadDoubleLittleEndian(a), BinaryPrimitives.ReadDoubleLittleEndian(a[8..]), BinaryPrimitives.ReadDoubleLittleEndian(a[16..])); }
    /// <summary>Texte traduit du jeu, tel quel : à passer à <see cref="Jeu.Textes"/>.</summary>
    public byte[] Texte(string n) => A(n)[..16].ToArray();
    public string Chaine(string n) => _j.LireTexte(A(n));
    public byte[] Brut(string n) => A(n)[..P(n).Taille].ToArray();
    public Rangee Sous(string n) { var p = P(n); return new(_j, p.Type, _d, _o + p.Offset); }

    /// <summary>Éléments d'un tableau de structures.</summary>
    public IEnumerable<Rangee> Liste(string n)
    {
        var p = P(n); ulong a = BinaryPrimitives.ReadUInt64LittleEndian(A(n)); int k = BinaryPrimitives.ReadInt32LittleEndian(A(n)[8..]); return Elements(_j, p, a, k);
    }

    /// <summary>Étiquettes d'un tableau ou d'un ensemble d'étiquettes.</summary>
    public List<string> Etiquettes(string n) { ulong a = BinaryPrimitives.ReadUInt64LittleEndian(A(n)); int k = BinaryPrimitives.ReadInt32LittleEndian(A(n)[8..]); return Etiquettes(_j, a, k); }

    internal static List<string> Etiquettes(Jeu j, ulong a, int k)
    {
        if (a == 0 || k is <= 0 or > 5000) return []; var b = j.M.Octets(a, k * 8); return Enumerable.Range(0, k).Select(i => j.U.NomA(b, i * 8)).ToList();
    }

    static IEnumerable<Rangee> Elements(Jeu j, Propriete tableau, ulong a, int k)
    {
        if (a == 0 || k is <= 0 or > 100000) yield break;
        int pas = j.M.Lire<int>(tableau.Type2 + 0x34); ulong type = j.M.Ptr(tableau.Type2 + 0x78); if (pas is <= 0 or > 0x4000 || type == 0) yield break;
        var b = j.M.Bloc(a, k * pas); for (int i = 0; i < k; i++) yield return new(j, type, b, i * pas);
    }

    /// <summary>Champ d'un objet du jeu qui contient un tableau de structures.</summary>
    public static IEnumerable<Rangee> Tableau(Jeu j, ulong objet, string champ)
    {
        var p = j.U.Prop(objet, champ); ulong a = objet + (ulong)p.Offset; return Elements(j, p, j.M.Ptr(a), j.M.Lire<int>(a + 8));
    }

    /// <summary>Structure rangée à même un objet du jeu.</summary>
    public static Rangee Dans(Jeu j, ulong objet, string champ) { var p = j.U.Prop(objet, champ); return new(j, p.Type, j.M.Octets(objet + (ulong)p.Offset, p.Taille)); }

    /// <summary>Tables du jeu, rangées par structure de leurs lignes.</summary>
    public static ILookup<string, ulong> ToutesLesTables(Jeu j) => j.U.Instances(c => c.EndsWith("DataTable")).Where(t => j.M.Ptr(t + 0x28) != 0).ToLookup(t => j.U.NomObjet(j.M.Ptr(t + 0x28)));

    /// <summary>Lignes d'une table. Celles d'une table composée sont aussi dans ses parties : à dédoubler sur leur identifiant.</summary>
    public static IEnumerable<Rangee> Lignes(Jeu j, ulong table)
    {
        ulong rs = j.M.Ptr(table + 0x28), q = j.M.Ptr(table + 0x30); int taille = j.M.Lire<int>(rs + 0x58), n = j.M.Lire<int>(table + 0x38); if (q == 0 || n is <= 0 or > 20000 || taille is <= 0 or > 0x4000) yield break;
        var d = j.M.Bloc(q, n * 24); for (int i = 0; i < n; i++) if (BitConverter.ToUInt64(d, i * 24 + 8) is var a and not 0) yield return new(j, rs, j.M.Octets(a, taille));
    }
}
