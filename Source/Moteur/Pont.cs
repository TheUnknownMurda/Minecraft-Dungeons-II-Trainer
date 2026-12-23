using System.Buffers.Binary;
using System.Diagnostics;

namespace DungeonsTrainer.Moteur;

/// <summary>Un appel à exécuter dans le jeu. Sans fonction, c'est un simple contrôle d'existence de l'objet.</summary>
public readonly record struct Appel(ulong Objet, int Index, ulong Fonction, byte[]? Params);

/// <summary>
/// Pont vers les fonctions du jeu. Le gestionnaire de caméra passe par une copie de sa table virtuelle ;
/// à chaque image, le jeu exécute lui-même les appels déposés, sur son propre thread.
/// Aucun fichier ni code du jeu n'est modifié, et tout est rendu à la fermeture.
/// </summary>
public sealed class Pont
{
    const int Arene = 0x20000, Fiches = 0x40, Tables = 0x2000, Brouillon = 0x9000, FinBrouillon = 0xC000, MaxFiches = 240;
    const string Programme =
        "48B88877665544332211F048FF40188338010F85CE00000065448B142548000000443B50040F85BB0000004C8BD0B80100000041BB02000000F0450FB11A0F85A2000000" +
        "5356574883EC4048894C242048895424284C894424304C894C2438498BDA33F6488D7B403B73087358488B0FF7471C0100000074298B57180FB7C2C1EA104C8B43204D8B" +
        "004D8B04D0488D044049390CC0752E41F744C008000020007523488B57084885D2740F4C8B4710488B014C8B531042FF1410FF430C4883C720FFC6EBA3C7030300000048" +
        "8B4C2420488B5424284C8B4424304C8B4C24384883C4405F5E5B48B81122334455667788FFE0";

    readonly Memoire _m; readonly Unreal _u;
    readonly ulong _data, _code; readonly int _slot;
    readonly Dictionary<ulong, ulong> _copies = [];                 // table d'origine -> copie
    readonly Dictionary<ulong, ulong> _accroches = [];              // objet -> table d'origine
    int _brouillon = Brouillon;

    public Pont(Memoire m, Unreal u, uint thread)
    {
        _m = m; _u = u; _slot = TrouverProcessEvent() * 8;
        _data = m.Allouer(Arene); _code = m.Allouer(0x1000);
        var d = new byte[0x28];
        BinaryPrimitives.WriteUInt32LittleEndian(d.AsSpan(4), thread);
        BinaryPrimitives.WriteUInt64LittleEndian(d.AsSpan(0x10), (ulong)_slot);
        BinaryPrimitives.WriteUInt64LittleEndian(d.AsSpan(0x20), u.AdresseObjets);
        m.Ecrire(_data, d);
    }

    public ulong Battements => _m.Ptr(_data + 0x18);

    int TrouverProcessEvent()
    {
        ulong t = _m.Ptr(_u.Modele("CoreUObject.Object")); var bons = new List<int>();
        for (int i = 40; i < 130; i++)
        {
            ulong f = _m.Ptr(t + (ulong)i * 8); if (f < _u.Code.Debut || f >= _u.Code.Fin) break;
            var c = _m.Octets(f, 0x900); int fin = c.AsSpan().IndexOf(new byte[] { 0xCC, 0xCC, 0xCC }); if (fin < 0) fin = c.Length;
            int b0 = 0, b6 = 0;
            for (int k = 1; k + 4 <= fin; k++) if (c[k + 1] == 0 && c[k + 2] == 0 && c[k + 3] == 0) { if (c[k] == 0xB0 && c[k - 1] is >= 0x80 and < 0xC0) b0++; else if (c[k] == 0xB6) b6++; }
            if (b0 >= 3 && b6 >= 2) bons.Add(i);
        }
        return bons.Count == 1 ? bons[0] : 76;
    }

    bool DansImage(ulong a) => a >= _m.Base && a < _m.Base + _m.Taille;

    /// <summary>Accroche le pont à un objet appelé à chaque image. Sans effet si c'est déjà fait.</summary>
    public void Accrocher(ulong objet)
    {
        ulong t = _m.Ptr(objet);
        if (_copies.ContainsValue(t)) return;
        if (!DansImage(t))
        {   // copie laissée par une session précédente du trainer : on repart de la table du modèle
            t = _m.Ptr(_u.PremierNomme("Default__" + _u.NomClasse(objet)));
            if (!DansImage(t)) throw new ErreurMoteur(Tr("Le jeu est déjà modifié par un autre outil. Relance le jeu."));
        }
        if (!_copies.TryGetValue(t, out ulong copie)) _copies[t] = copie = Copier(t);
        if (!_m.Ecrire(objet, copie)) throw new JeuOccupe();
        _accroches[objet] = t;
    }

    ulong Copier(ulong table)
    {
        int slot = _copies.Count; if (slot >= 4) throw new ErreurMoteur(Tr("Trop de changements de caméra. Relance le trainer."));
        const int max = 760; var brut = _m.Octets(table - 8, 8 * (max + 1)); int n = 1;
        while (n <= max && BitConverter.ToUInt64(brut, n * 8) is var f && f >= _u.Code.Debut && f < _u.Code.Fin) n++;
        if (n * 8 <= _slot + 8) throw new ErreurMoteur(Tr("Structure du jeu inattendue."));
        ulong origine = BitConverter.ToUInt64(brut, 8 + _slot), code = _code + (ulong)slot * 0x100;
        var p = Convert.FromHexString(Programme);
        Remplacer(p, 0x1122334455667788, _data); Remplacer(p, 0x8877665544332211, origine);
        _m.EcrireCode(_code, code, p);
        BinaryPrimitives.WriteUInt64LittleEndian(brut.AsSpan(8 + _slot), code);
        ulong copie = _data + Tables + (ulong)slot * 0x1800; int l = Math.Min(n * 8, 0x1800);
        if (!_m.Ecrire(copie, brut.AsSpan(0, l))) throw new JeuOccupe();
        return copie + 8;
    }

    static void Remplacer(byte[] p, ulong motif, ulong v)
    {
        Span<byte> m = stackalloc byte[8]; BinaryPrimitives.WriteUInt64LittleEndian(m, motif);
        int i = p.AsSpan().IndexOf(m); if (i < 0) throw new ErreurMoteur(Tr("Pont corrompu.")); BinaryPrimitives.WriteUInt64LittleEndian(p.AsSpan(i), v);
    }

    /// <summary>Rend au jeu ses tables d'origine.</summary>
    public void Decrocher()
    {
        foreach (var (objet, table) in _accroches) if (_copies.TryGetValue(table, out ulong c) && _m.Ptr(objet) == c) _m.Ecrire(objet, table);
        _accroches.Clear();
    }

    /// <summary>Dépose un tableau ou un texte dont l'adresse sera passée au prochain appel.</summary>
    public ulong Deposer(ReadOnlySpan<byte> b)
    {
        if (_brouillon + b.Length > FinBrouillon) throw new ErreurMoteur(Tr("Demande trop volumineuse."));
        ulong a = _data + (ulong)_brouillon; _m.Ecrire(a, b); _brouillon += b.Length + 15 & ~15; return a;
    }

    /// <summary>Exécute les appels dans l'ordre, sur le thread du jeu, et rend leurs paramètres après exécution.</summary>
    public List<byte[]> Lancer(IReadOnlyList<Appel> appels, int delai = 1500)
    {
        var r = new List<byte[]>(appels.Count);
        try
        {
            for (int i = 0; i < appels.Count;)
            {
                int n = 0, place = 0;
                while (i + n < appels.Count && n < MaxFiches) { int l = Math.Max(16, appels[i + n].Params?.Length ?? 0) + 15 & ~15; if (place + l > Arene - FinBrouillon) break; place += l; n++; }
                if (n == 0) throw new ErreurMoteur(Tr("Demande trop volumineuse."));
                Paquet(appels, i, n, place, r, delai); i += n;
            }
        }
        finally { _brouillon = Brouillon; }
        return r;
    }

    void Paquet(IReadOnlyList<Appel> appels, int debut, int n, int place, List<byte[]> sortie, int delai)
    {
        var fiches = new byte[n * 0x20]; var args = new byte[place]; var pos = new int[n]; int o = 0;
        for (int i = 0; i < n; i++)
        {
            var a = appels[debut + i]; var f = fiches.AsSpan(i * 0x20); pos[i] = o;
            BinaryPrimitives.WriteUInt64LittleEndian(f, a.Objet); BinaryPrimitives.WriteUInt64LittleEndian(f[8..], a.Fonction);
            BinaryPrimitives.WriteUInt64LittleEndian(f[16..], _data + FinBrouillon + (ulong)o);
            BinaryPrimitives.WriteInt32LittleEndian(f[24..], a.Index); BinaryPrimitives.WriteInt32LittleEndian(f[28..], 1);
            a.Params?.CopyTo(args, o); o += Math.Max(16, a.Params?.Length ?? 0) + 15 & ~15;
        }
        if (_m.Lire<uint>(_data) != 0) throw new JeuOccupe();
        _m.Ecrire(_data + FinBrouillon, args); _m.Ecrire(_data + Fiches, fiches); _m.Ecrire(_data + 8, (ulong)n);
        _m.Ecrire(_data, 1u);
        var t = Stopwatch.StartNew();
        while (true)
        {
            uint e = _m.Lire<uint>(_data);
            if (e == 3) break;
            if (e == 1 && t.ElapsedMilliseconds > delai)
            {   // personne n'a pris la demande : on la retire, en laissant sa chance à un départ simultané
                _m.Ecrire(_data, 0u); Thread.Sleep(60);
                if (_m.Lire<uint>(_data) == 3) break;
                throw new JeuOccupe();
            }
            if (e == 2 && t.ElapsedMilliseconds > 20000 || !_m.Vivant) throw new JeuOccupe();
            if (t.ElapsedMilliseconds < 2) Thread.SpinWait(200); else Thread.Sleep(1);
        }
        int faits = _m.Lire<int>(_data + 0xC); args = _m.Octets(_data + FinBrouillon, place);
        _m.Ecrire(_data, 0u);
        if (faits < n) throw new ObjetDisparu();
        for (int i = 0; i < n; i++) if (appels[debut + i].Fonction != 0) sortie.Add(args[pos[i]..(pos[i] + (appels[debut + i].Params?.Length ?? 0))]);
    }
}
