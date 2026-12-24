using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DungeonsTrainer.Mods;
using DungeonsTrainer.Moteur;

namespace DungeonsTrainer.Interface;

/// <summary>Famille de repères que l'on montre ou cache d'un clic.</summary>
public sealed class Calque(string cle, string nom, string icone, string teinte, int rang, params Sorte[] sortes) : Observable
{
    public string Cle => cle;
    public string Nom { get; } = Tr(nom);
    public string Icone => icone;
    public Color Teinte { get; } = (Color)ColorConverter.ConvertFromString(teinte);
    public SolidColorBrush Pinceau { get; } = Geler(teinte); static SolidColorBrush Geler(string c) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)); b.Freeze(); return b; }
    /// <summary>Le plus petit passe devant quand la place manque.</summary>
    public int Rang => rang;
    public Sorte[] Sortes => sortes;
    /// <summary>Premier d'un groupe : un filet le sépare du précédent.</summary>
    public bool Debut { get; init; }
    bool _visible = true; public bool Visible { get => _visible; set => Poser(ref _visible, value); }
    string _compte = ""; public string Compte { get => _compte; set => Poser(ref _compte, value); }
    public string Aide { get; init; } = "";
    public string Bulle => sortes.Length == 0 ? Tr("Clic droit sur la carte : ajouter un repère.") : (Aide == "" ? "" : Tr(Aide) + "\n") + Tr("Clic droit : ne montrer que ceux-ci.");
    bool _vide; /// <summary>Rien à montrer sur cette carte.</summary>
    public bool Vide { get => _vide; set => Poser(ref _vide, value); }

    public static Calque[] Tous() =>
    [
        new("stations", "Stations de wagonnet", "wagonnet", "#E09A6E", 3, Sorte.Station), new("passages", "Passages", "porte", "#8F6BE0", 6, Sorte.Passage),
        new("donjons", "Donjons", "donjon", "#C8503F", 9, Sorte.Donjon) { Debut = true }, new("failles", "Failles", "faille", "#A779F2", 10, Sorte.Faille), new("epreuves", "Épreuves", "trophee", "#F2A93C", 5, Sorte.Epreuve),
        new("grottes", "Grottes et intérieurs", "grotte", "#8D97A6", 12, Sorte.Grotte), new("boss", "Boss", "boss", "#FF4B3A", 2, Sorte.Boss), new("tempetes", "Tempêtes d'âmes", "ame", "#5BD3C4", 4, Sorte.Tempete), new("generateurs", "Générateurs de tempête", "eclair", "#3FA79B", 14, Sorte.Generateur) { Aide = "Où ils peuvent apparaître. Ceux de la tempête en cours se montrent d'eux-mêmes." },
        new("coffres", "Coffres", "coffre", "#C88A44", 13, Sorte.Coffre) { Debut = true }, new("caches", "Coffres cachés", "cache", "#6FBF5A", 13, Sorte.Cache), new("possibles", "Coffres possibles", "mystere", "#9A8468", 15, Sorte.Possible) { Aide = "Selon la partie, le jeu y met un coffre ou des pots. Une fois sur place, la carte sait ce qu'il en est." },
        new("talismans", "Coffres à talisman", "talisman", "#62D3E0", 7, Sorte.Talisman), new("golems", "Golems-clés et serrures", "cle", "#FFD75E", 7, Sorte.Golem, Sorte.Serrure),
        new("quetes", "Quêtes", "quete", "#FFD75E", 1, Sorte.Quete) { Debut = true }, new("marchands", "Marchands et artisans", "emeraude", "#62D26F", 8, Sorte.Marchand, Sorte.Forgeron, Sorte.Enchanteur), new("reperes", "Mes repères", "drapeau", "#FF6B5C", 0)
    ];
    /// <summary>Familles cachées au départ : nombreuses, et rarement utiles toutes à la fois.</summary>
    public static readonly string[] Discrets = ["possibles", "generateurs"];
    /// <summary>Ce que le jeu signale lui-même : objectifs, joueurs, portail de retour. Toujours affiché.</summary>
    public static readonly Calque DuJeu = new("jeu", "Signalé par le jeu", "objectif", "#FFE3A3", 0);
}

/// <summary>Un repère posé sur la carte, avec son état du moment.</summary>
public sealed class Epingle
{
    public required string Id { get; init; }
    /// <summary>Un coffre possible rejoint les coffres quand le sort l'y a mis.</summary>
    public required Calque Calque { get; set; }
    public required string Titre { get; set; }
    public required Vec3 Position { get; init; }
    public Vec3? Arrivee { get; init; }
    public string Zone { get; init; } = "";
    public string Detail { get; init; } = "";
    public string Icone { get; init; } = "";
    public Marque? Marque { get; init; }
    public Repere? Repere { get; init; }
    public string Region { get; init; } = "";
    /// <summary>Faux : le joueur n'y est jamais allé. Le jeu ne le dit que pour les stations, les donjons et les failles.</summary>
    public bool Connu { get; set; } = true;
    public bool Ouvert { get; set; }
    public bool Ferme { get; set; }
    public bool Fait { get; set; }
    /// <summary>Rien à y prendre pour cette partie.</summary>
    public bool Vide { get; set; }
    public Aspect Aspect => Ferme ? Aspect.Ferme : Fait ? Aspect.Fait : Vide ? Aspect.Vide : Ouvert ? Aspect.Ouvert : Aspect.Normal;
    internal double X, Y;                                                           // place sur la carte, en blocs
}

public enum Aspect { Normal, Ouvert, Ferme, Fait, Vide }

/// <summary>Jetons d'ardoise de la carte, dessinés point par point à la définition exacte de l'écran.</summary>
static class Jetons
{
    /// <summary>Côté d'un jeton, en points du dessin. Le bord extérieur est réservé au halo.</summary>
    public const int Cote = 20;
    static readonly Dictionary<object, BitmapSource> Faits = [];

    static uint De(Color c, double a = 1) => (uint)(c.A * a) << 24 | (uint)c.R << 16 | (uint)c.G << 8 | c.B;
    static Color Gris(Color k) { double g = 0.3 * k.R + 0.59 * k.G + 0.11 * k.B; return Color.FromRgb((byte)(k.R * .15 + g * .5), (byte)(k.G * .15 + g * .52), (byte)(k.B * .15 + g * .58)); }

    static BitmapSource Agrandir(uint[] p, int l, int h, int k, double ecran)
    {
        var d = new uint[l * k * h * k]; for (int y = 0; y < h * k; y++) for (int x = 0; x < l * k; x++) d[y * l * k + x] = p[y / k * l + x / k];
        var b = BitmapSource.Create(l * k, h * k, 96 * ecran, 96 * ecran, PixelFormats.Bgra32, null, d, l * k * 4); b.Freeze(); return b;
    }

    static void Poser(uint[] p, int l, string[] art, int x0, int y0, Func<Color, Color>? f = null)
    {
        for (int y = 0; y < art.Length; y++) for (int x = 0; x < art[y].Length; x++) if (art[y][x] is not '.' and var c) p[(y0 + y) * l + x0 + x] = De(f == null ? Dessins.Palette[c] : f(Dessins.Palette[c]));
    }

    static readonly string[] Coche = ["......kkk", ".....kvvk", "kkk.kvvk.", "kvvkvvk..", ".kvvvk...", "..kvk....", "...k....."], Cadenas = ["..kkk..", ".kgggk.", ".kgkgk.", "kkkkkkk", "kggkggk", "kgggggk", "kkkkkkk"];

    /// <summary>k : points d'écran par point du dessin.</summary>
    public static BitmapSource Jeton(string icone, Color teinte, Aspect a, int k, double ecran)
    {
        object cle = (icone, teinte, a, k, ecran); if (Faits.TryGetValue(cle, out var b)) return b;
        var p = new uint[Cote * Cote]; Color noir = Dessins.Palette['k'], haut = Color.FromRgb(0x2B, 0x30, 0x3A), bas = Color.FromRgb(0x1C, 0x1F, 0x26), bord = a switch { Aspect.Ouvert => Teintes.Lueur.Color, Aspect.Ferme or Aspect.Fait or Aspect.Vide => Gris(teinte), _ => teinte };
        bool Dans(int x, int y, int m, int coin) { int i = Math.Min(x - 1 - m, Cote - 2 - m - x), j = Math.Min(y - 1 - m, Cote - 2 - m - y); return i >= 0 && j >= 0 && !(i < coin && j < coin); }
        for (int y = 0; y < Cote; y++)
            for (int x = 0; x < Cote; x++)
                p[y * Cote + x] = Dans(x, y, 2, 1) ? De(y < 9 ? haut : bas) : Dans(x, y, 1, 2) ? De(bord) : Dans(x, y, 0, 2) ? De(noir) : a == Aspect.Ouvert && Dans(x, y, -1, 2) ? De(bord, .55) : De(noir, 0);
        if (Dessins.Icones.TryGetValue(icone, out var art)) Poser(p, Cote, art, 4, 4, a is Aspect.Ferme or Aspect.Fait or Aspect.Vide ? Gris : null);
        if (a == Aspect.Fait) Poser(p, Cote, Coche, Cote - 10, Cote - 8); else if (a == Aspect.Ferme) Poser(p, Cote, Cadenas, Cote - 8, Cote - 8);
        return Faits[cle] = Agrandir(p, Cote, Cote, k, ecran);
    }

    /// <summary>Repère vu de loin.</summary>
    public static BitmapSource Point(Color teinte, Aspect a, int k, double ecran)
    {
        object cle = (teinte, a, k, ecran); if (Faits.TryGetValue(cle, out var b)) return b;
        string[] m = [".kkkkk.", "kbttttk", "kttttTk", "kttttTk", "kttttTk", "kTTTTTk", ".kkkkk."]; var p = new uint[49]; var t = a is Aspect.Ferme or Aspect.Fait or Aspect.Vide ? Gris(teinte) : teinte;
        Color Melange(Color c, Color v, double x) => Color.FromRgb((byte)(c.R + (v.R - c.R) * x), (byte)(c.G + (v.G - c.G) * x), (byte)(c.B + (v.B - c.B) * x));
        for (int y = 0; y < 7; y++) for (int x = 0; x < 7; x++) p[y * 7 + x] = m[y][x] switch { 'k' => De(a == Aspect.Ouvert ? Teintes.Lueur.Color : Dessins.Palette['k']), 't' => De(t), 'T' => De(Melange(t, Colors.Black, .3)), 'b' => De(Melange(t, Colors.White, .45)), _ => 0 };
        return Faits[cle] = Agrandir(p, 7, 7, k, ecran);
    }

    /// <summary>Nom d'une contrée, dans la police du trainer, cerné de noir pour rester lisible partout.</summary>
    public static BitmapSource Titre(string texte, Color couleur, int k, double ecran)
    {
        object cle = (texte, couleur, k, ecran); if (Faits.TryGetValue(cle, out var b)) return b;
        var (points, largeur) = Dessins.Tracer(texte); int l = largeur + 4, h = 15; var p = new uint[l * h]; uint noir = De(Dessins.Palette['k'], .88), c = De(couleur);
        foreach (var (x, y, n) in points) for (int i = 0; i < n; i++) for (int dy = -1; dy <= 2; dy++) for (int dx = -1; dx <= 1; dx++) p[(y + 1 + dy) * l + x + i + 2 + dx] = noir;
        foreach (var (x, y, n) in points) for (int i = 0; i < n; i++) p[(y + 1) * l + x + i + 2] = c;
        return Faits[cle] = Agrandir(p, l, h, k, ecran);
    }
}
