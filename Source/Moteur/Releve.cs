using System.Globalization;

namespace DungeonsTrainer.Moteur;

/// <summary>
/// Positions que le jeu ne range dans aucune table : coffres, golems-clés et leurs serrures, générateurs de tempête, donneurs de quêtes.
/// Elles viennent d'un relevé fait une fois dans le monde entier ; la carte y ajoute les coffres qu'elle croise et qu'il ignore, au cas où le jeu en gagne.
/// </summary>
public static class Releve
{
    const string Coffres = "SW.LootActor.", Pots = "SW.LootActor.Pot."; static readonly string[] Suivis = ["Fancy", "Wooden", "Wellspring", "CampWooden", "Talismans"];

    /// <summary>Coffre que la carte montre ; pas ceux des donjons, tirés au sort eux aussi.</summary>
    public static bool Coffre(string etiquette) => etiquette.StartsWith(Coffres, StringComparison.OrdinalIgnoreCase) && Suivis.Any(s => etiquette.AsSpan(Coffres.Length).StartsWith(s + "Chest", StringComparison.OrdinalIgnoreCase)) && !etiquette.EndsWith(".Procedural", StringComparison.OrdinalIgnoreCase);
    /// <summary>Vrai pour ce qui dit quelque chose d'un endroit : un coffre, ou les pots qui ont pris sa place.</summary>
    public static bool Utile(string etiquette) => Coffre(etiquette) || etiquette.StartsWith(Pots, StringComparison.OrdinalIgnoreCase);

    public static bool EstCoffre(Sorte s) => s is Sorte.Coffre or Sorte.Cache or Sorte.Possible or Sorte.Talisman;
    /// <summary>Même coffre, à un bloc près : le jeu le décale parfois un peu.</summary>
    public static bool Meme(Vec3 a, Vec3 b) => Math.Abs(a.X - b.X) < 160 && Math.Abs(a.Y - b.Y) < 160 && Math.Abs(a.Z - b.Z) < 400;

    /// <summary>Quête donnée à cet endroit : « SW.Quest.PLa1_S04_A » → « PLa1_S04_A ».</summary>
    public static string Quete(string etiquette) => etiquette.StartsWith("SW.Quest.") ? etiquette[9..].Split('#')[0] : "";
    /// <summary>Ce que le relevé précise à la fin d'une étiquette : « cache », « arene », « tard », « hasard », « dedans ».</summary>
    public static string Precision(string etiquette) => etiquette.IndexOf('#') is >= 0 and var k ? etiquette[(k + 1)..] : "";

    public static Sorte Classer(string e) => Precision(e) == "hasard" ? Sorte.Possible : e.Contains("Talisman", StringComparison.OrdinalIgnoreCase) ? Sorte.Talisman : e.StartsWith("SW.Mob.KeyGolem") ? Sorte.Golem : e.StartsWith("SW.KeyLock.") ? Sorte.Serrure
        : e.EndsWith(".Storminator") ? Sorte.Generateur : Quete(e) != "" ? Sorte.Quete : Precision(e) == "cache" ? Sorte.Cache : Sorte.Coffre;

    public static string Nom(string e)
    {
        bool A(string mot) => e.Contains(mot, StringComparison.OrdinalIgnoreCase);
        return Classer(e) switch
        {
            Sorte.Possible => Tr("Coffre possible"), Sorte.Talisman => Tr("Coffre à talisman"), Sorte.Golem => A("Gold") ? Tr("Golem-clé en or") : Tr("Golem-clé en argent"), Sorte.Serrure => A("Gold") ? Tr("Serrure en or") : Tr("Serrure en argent"), Sorte.Generateur => Tr("Générateur de tempête"),
            _ => A("Wooden") ? Tr("Coffre en bois") : A("Fancy") ? Tr("Coffre orné") : A("Wellspring") ? Tr("Coffre du Sift") : Tr("Coffre")
        };
    }

    static string Dire(string e) => Classer(e) switch
    {
        Sorte.Possible => Tr("Un coffre ou des pots : le jeu tire au sort à chaque partie."), Sorte.Golem => Tr("Il porte la clé d'une serrure."), Sorte.Serrure => Tr("Elle s'ouvre avec la clé d'un golem."),
        Sorte.Generateur => Tr("Pendant la tempête d'âmes, un générateur peut apparaître ici. Il y en a trois à détruire."),
        _ => Precision(e) switch { "cache" => Tr("Il est caché : il apparaît quand tu passes tout près."), "arene" => Tr("Il apparaît quand tu as battu les ennemis de l'endroit."), "tard" => Tr("Il n'apparaît que sous certaines conditions."), _ => "" }
    };

    /// <summary>Repère de ce que le relevé donne, sauf une quête. Le contenu d'un coffre à talisman n'est nommé que par le jeu.</summary>
    public static Marque? Placer(string etiquette, Vec3 p, string zone) => Classer(etiquette) is not Sorte.Quete and var s ? new(Cle(etiquette, p), s, Nom(etiquette), Dire(etiquette), zone, p) : null;

    /// <summary>Chaque golem-clé avec la serrure qu'il ouvre, dans les deux sens : le relevé les donne dans le même ordre.</summary>
    public static Dictionary<string, string> Paires(IReadOnlyList<(string Etiquette, Vec3 Position)> releve)
    {
        var r = new Dictionary<string, string>(); List<string> Tous(string e) => [.. releve.Where(x => x.Etiquette == e).Select(x => Cle(e, x.Position))];
        foreach (string m in new[] { "Gold", "Silver" }) foreach (var (g, s) in Tous("SW.Mob.KeyGolem" + m).Zip(Tous("SW.KeyLock." + m))) { r[g] = s; r[s] = g; }
        return r;
    }
    public static string Ligne(string etiquette, Vec3 p) => string.Create(CultureInfo.InvariantCulture, $"{etiquette} {Math.Round(p.X)},{Math.Round(p.Y)},{Math.Round(p.Z)}");

    /// <summary>Identité d'un endroit : l'étiquette et le bloc où il est, pour le reconnaître d'une partie à l'autre.</summary>
    public static string Cle(string etiquette, Vec3 p) => string.Create(CultureInfo.InvariantCulture, $"{etiquette["SW.".Length..]}@{Math.Round(p.X / 100)},{Math.Round(p.Y / 100)}");

    /// <summary>Relevé livré avec le trainer.</summary>
    public static List<(string Etiquette, Vec3 Position)> Livre()
    {
        using var s = typeof(Releve).Assembly.GetManifestResourceStream("releve.txt"); if (s == null) return []; using var t = new StreamReader(s); return Lire(t);
    }

    /// <summary>Une étiquette par ligne, suivie de ses positions.</summary>
    public static List<(string Etiquette, Vec3 Position)> Lire(TextReader t)
    {
        var r = new List<(string, Vec3)>();
        while (t.ReadLine() is { } l)
        {
            var p = l.Split(' ', StringSplitOptions.RemoveEmptyEntries); if (p.Length < 2 || p[0].StartsWith('#')) continue;
            foreach (var x in p.Skip(1)) if (x.Split(',') is [var a, var b, var c] && int.TryParse(a, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int i) && int.TryParse(b, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int k) && int.TryParse(c, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int z)) r.Add((p[0], new(i, k, z)));
        }
        return r;
    }
}
