using System.Buffers.Binary;
using System.Text.RegularExpressions;

namespace DungeonsTrainer.Moteur;

/// <summary>Un carreau de l'image d'une carte : sa place, et la référence de l'image dans le jeu.</summary>
public sealed record Carreau(string Region, int Colonne, int Ligne, byte[] Image);

/// <summary>
/// Recopie les images des cartes du jeu. Il les charge comme il le fait pour sa propre carte, puis les dessine sur une toile à part,
/// jamais affichée, que le trainer lit. Aucun fichier du jeu n'est ouvert, et chaque étape tient entre deux images de la partie.
/// </summary>
public sealed partial class Copiste
{
    /// <summary>Côté de l'image d'un carreau, en pixels.</summary>
    public const int Cote = 1024;
    const string Dessin = "Engine.KismetRenderingLibrary.";
    ulong _toile; int _cote; byte[] _pixels = new byte[16];                         // tableau rendu par le jeu, réutilisé pour ne pas consommer sa mémoire

    /// <summary>Images de toutes les cartes, telles que le jeu les a découpées.</summary>
    public static List<Carreau> Carreaux(Jeu j)
    {
        const int pas = 0x30; ulong s = j.U.Instances(c => c == "ClientMapsSubsystem").FirstOrDefault(o => j.U.ParentDe(o) == j.Monde); var r = new List<Carreau>(); if (s == 0) return r;
        var p = j.U.Prop(s, "WorldMapTextureData"); ulong a = s + (ulong)p.Offset, q = j.M.Ptr(a); int n = j.M.Lire<int>(a + 8); if (q == 0 || n is <= 0 or > 64) return r;
        var d = j.M.Octets(q, n * pas);
        for (int i = 0; i < n; i++)
        {
            string region = j.U.NomA(d, i * pas); if (!region.StartsWith("SW.Region.", StringComparison.OrdinalIgnoreCase)) continue; region = region[10..];
            ulong q2 = BitConverter.ToUInt64(d, i * pas + 0x18); int n2 = BitConverter.ToInt32(d, i * pas + 0x20); if (q2 == 0 || n2 is <= 0 or > 4096) continue; var e = j.M.Bloc(q2, n2 * pas);
            for (int k = 0; k < n2; k++) if (Place().Match(j.U.NomA(e, k * pas + 0x10)) is { Success: true } m) r.Add(new(region, int.Parse(m.Groups[2].Value), int.Parse(m.Groups[1].Value), e[(k * pas)..(k * pas + 0x28)]));
        }
        return r;
    }
    /// <summary>« Overworld_05_07 » : ligne 5, colonne 7.</summary>
    [GeneratedRegex(@"_(\d+)_(\d+)$")] private static partial Regex Place();

    /// <summary>Images du terrain de chaque carte, un point par bloc : voir <see cref="Relief"/>.</summary>
    public static Dictionary<string, byte[]> Terrains(Jeu j) => Rangee.ToutesLesTables(j)["WorldRegionMapDataRow"].SelectMany(t => Rangee.Lignes(j, t)).DistinctBy(l => l.Nom("RegionTag")).ToDictionary(l => l.Nom("RegionTag").Split('.')[^1], l => l.Sous("RegionData").Brut("MinimapTexture"));

    /// <summary>Charge une image et demande au jeu sa pleine définition.</summary>
    public ulong Charger(Jeu j, byte[] image)
    {
        ulong t = j.Statique("Engine.KismetSystemLibrary.LoadAsset_Blocking", ("Asset", image)).Ptr(); if (t == 0) return 0;
        j.Appeler(t, "Engine.StreamableRenderAsset.SetForceMipLevelsToBeResident", ("Seconds", 60f), ("CinematicLODGroupMask", 0)); return t;
    }

    /// <summary>Vrai quand l'image est là dans sa pleine définition.</summary>
    public bool Prete(Jeu j, ulong texture)
    {
        if (!j.U.Existe(texture)) throw new ObjetDisparu();
        ulong e = j.M.Lire<ulong>(texture + (ulong)j.U.Offset(texture, "NeverStream") + 8); int max = (int)(e >> 24 & 0xFF), la = (int)(e >> 40 & 0xFF); return max is 0 or > 15 || la >= max;
    }

    static byte[] V2(double x, double y) { var b = new byte[16]; BinaryPrimitives.WriteDoubleLittleEndian(b, x); BinaryPrimitives.WriteDoubleLittleEndian(b.AsSpan(8), y); return b; }
    static readonly byte[] Blanc = [.. Enumerable.Repeat(BitConverter.GetBytes(1f), 4).SelectMany(b => b)], Rien = new byte[16];

    /// <summary>Dessine des images côte à côte et rend les pixels de la toile : bleu, vert, rouge, opacité.</summary>
    public byte[] Dessiner(Jeu j, IReadOnlyList<(ulong Texture, int X, int Y, int Largeur, int Hauteur)> images, int cote)
    {
        if (_toile != 0 && _cote != cote) Rendre(j);
        if (_toile == 0 || !j.U.Existe(_toile))
        {   // 2 : huit bits par couleur, sans correction, pour recevoir les images telles quelles
            _toile = j.Statique(Dessin + "CreateRenderTarget2D", ("WorldContextObject", j.Controleur), ("Width", cote), ("Height", cote), ("Format", 2), ("ClearColor", Rien), ("bAutoGenerateMipMaps", false), ("bSupportUAVs", false)).Ptr(); _cote = cote;
            if (_toile == 0) throw new ErreurMoteur(Tr("Le jeu a refusé de dessiner sa carte."));
        }
        ulong k = j.Modele("Engine.KismetRenderingLibrary"), pinceau = j.U.Champ(j.Monde, "CanvasForRenderingToTarget"); var fin = BitConverter.GetBytes(_toile);
        Jeu.Lot Lot() => new Jeu.Lot(j).Exiger([_toile, .. images.Select(i => i.Texture)]).Ajouter(k, Dessin + "BeginDrawCanvasToRenderTarget", ("WorldContextObject", j.Controleur), ("TextureRenderTarget", _toile));
        void Finir(Jeu.Lot l) => l.Ajouter(k, Dessin + "EndDrawCanvasToRenderTarget", ("WorldContextObject", j.Controleur), ("Context", fin)).Lancer();
        if (pinceau == 0) { Finir(Lot()); pinceau = j.U.Champ(j.Monde, "CanvasForRenderingToTarget"); if (pinceau == 0) throw new ErreurMoteur(Tr("Le jeu a refusé de dessiner sa carte.")); }
        var lot = Lot();
        foreach (var i in images) lot.Ajouter(pinceau, "Engine.Canvas.K2_DrawTexture", ("RenderTexture", i.Texture), ("ScreenPosition", V2(i.X, i.Y)), ("ScreenSize", V2(i.Largeur, i.Hauteur)), ("CoordinatePosition", V2(0, 0)), ("CoordinateSize", V2(1, 1)), ("RenderColor", Blanc), ("BlendMode", 0), ("Rotation", 0f), ("PivotPoint", V2(.5, .5)));
        Finir(lot); return Lire(j, cote * cote);
    }

    byte[] Lire(Jeu j, int n)
    {
        var r = j.Statique(Dessin + "ReadRenderTarget", ("WorldContextObject", j.Controleur), ("TextureRenderTarget", _toile), ("OutSamples", _pixels), ("bNormalize", true)); _pixels = r.Champ("OutSamples").ToArray();
        var (a, lus) = r.Liste("OutSamples"); if (!r.Vrai() || a == 0 || lus != n) throw new ErreurMoteur(Tr("Le jeu a refusé de dessiner sa carte.")); return j.M.Bloc(a, n * 4);
    }

    void Rendre(Jeu j) { if (_toile != 0 && j.U.Existe(_toile)) j.Statique(Dessin + "ReleaseRenderTarget2D", ("TextureRenderTarget", _toile)); _toile = 0; }

    /// <summary>Rend au jeu la mémoire empruntée : une lecture minuscule réduit le tableau, puis la toile est libérée.</summary>
    public void Terminer(Jeu j)
    {
        if (BitConverter.ToUInt64(_pixels) != 0) Dessiner(j, [], 8);
        Rendre(j);
    }
}
