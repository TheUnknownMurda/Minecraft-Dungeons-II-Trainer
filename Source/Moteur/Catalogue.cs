namespace DungeonsTrainer.Moteur;

public sealed record Monstre(string Etiquette, string Titre, string Famille, byte[] Classe, string Variante = "")
{
    public string Detail => Variante == "" ? Tr(Famille) : Variante;
}
public sealed record ObjetJeu(string Etiquette, string Titre, string Type, string Detail, bool Unique);
public sealed record Station(string Titre, string Region, string RegionTitre, Vec3 Position);
public sealed record Lieu(string Titre, string Region, Vec3 Position);

/// <summary>Contenu du jeu lu dans ses propres tables, avec les noms affichés dans sa langue.</summary>
public static class Catalogue
{
    static IEnumerable<(ulong Table, string Ligne, byte[] Donnees)> Lignes(Jeu j, string structure)
    {
        foreach (ulong t in j.U.Instances(c => c.EndsWith("DataTable")))
        {
            ulong rs = j.M.Ptr(t + 0x28); if (rs == 0 || j.U.NomObjet(rs) != structure) continue;
            int taille = j.M.Lire<int>(rs + 0x58), n = j.M.Lire<int>(t + 0x38); ulong q = j.M.Ptr(t + 0x30); if (n is <= 0 or > 20000 || taille is <= 0 or > 0x4000) continue;
            var d = j.M.Bloc(q, n * 24);
            for (int i = 0; i < n; i++) { ulong a = BitConverter.ToUInt64(d, i * 24 + 8); if (a != 0) yield return (t, j.U.NomA(d, i * 24), j.M.Octets(a, taille)); }
        }
    }

    static List<string> Etiquettes(Jeu j, byte[] d, int o)
    {
        int n = BitConverter.ToInt32(d, o + 8); if (n is <= 0 or > 200) return [];
        var b = j.M.Octets(BitConverter.ToUInt64(d, o), n * 8); return Enumerable.Range(0, n).Select(i => j.U.NomA(b, i * 8)).ToList();
    }

    static readonly (string Motif, string Nom)[] TypesObjets =
    [
        ("MeleeWeapon", "Mêlée"), ("RangedWeapon", "À distance"), ("Armor.Helmet", "Casque"), ("Armor.Chest", "Plastron"), ("Armor.Leggings", "Jambières"), ("Armor.Boots", "Bottes"),
        ("Artifact", "Artefact"), ("Talisman", "Talisman"), ("EnchantmentBook", "Enchantement")
    ];

    static readonly (string Motif, string Nom)[] DetailsObjets =
    [
        ("Crossbow", "arbalète"), ("Bow", "arc"), ("LightArmor", "légère"), ("MediumArmor", "moyenne"), ("HeavyArmor", "lourde"),
        ("Elemental.Fire", "feu"), ("Elemental.Ice", "givre"), ("Elemental.Lightning", "foudre"), ("Elemental.Poison", "poison"), ("Elemental.Soul", "âmes")
    ];

    public static List<ObjetJeu> Objets(Jeu j)
    {
        var l = new List<(string Tag, string Type, string Detail, bool Unique)>(); var vus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string s in new[] { "ItemTableRow", "EnchantmentBookTableRow" })
            foreach (var (t, _, d) in Lignes(j, s))
            {
                string table = j.U.NomObjet(t); if (table.Contains("Cape") || table.Contains("Pet") || table.Contains("Quest")) continue;
                string tag = j.U.NomA(d, 8); var tr = Etiquettes(j, d, 0x10); if (!tr.Contains("SW.Property.Spawnable", StringComparer.OrdinalIgnoreCase) || tag.Contains("Cosmetic", StringComparison.OrdinalIgnoreCase) || !vus.Add(tag)) continue;
                string Trait(string m) => tr.FirstOrDefault(x => x.StartsWith("SW.Item.Property." + m, StringComparison.OrdinalIgnoreCase)) ?? "";
                string type = TypesObjets.FirstOrDefault(x => Trait(x.Motif) != "").Nom ?? ""; if (type == "") continue;
                l.Add((tag, type, string.Join(", ", DetailsObjets.Where(x => Trait(x.Motif) != "" && !(x.Motif == "Bow" && Trait("Crossbow") != "")).Select(x => Tr(x.Nom))), Trait("Unique") != ""));
            }
        var titres = j.Titres(l.Select(x => x.Tag).ToList());
        return l.Select((x, i) => new ObjetJeu(x.Tag, titres[i], x.Type, x.Detail, x.Unique)).Where(o => o.Titre.Length > 1).OrderBy(o => o.Titre, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    static string Famille(string table, string tag) =>
        table.Contains("Type3") ? "Boss et élites" : table.Contains("Type2") ? "Costauds" : table.Contains("SoulStated") ? "Corrompus" : table.Contains("Type1") ? "Ennemis" :
        table.Contains("Villager") ? "Habitants" : table.Contains("Unkillable") ? "Animaux et décors" : "";

    public static List<Monstre> Monstres(Jeu j)
    {
        var l = new List<(string Tag, string Famille, byte[] Classe)>(); var vus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (t, _, d) in Lignes(j, "MobTableRow"))
        {
            string tag = j.U.NomA(d, 8), f = Famille(j.U.NomObjet(t), tag);
            if (f == "" || tag.Contains(".Default") || !vus.Add(tag)) continue;
            l.Add((tag, f, d[0x78..0xA0]));
        }
        var titres = j.Titres(l.Select(x => x.Tag).ToList());
        var r = l.Select((x, i) => { string id = x.Tag["SW.Mob.".Length..]; return new Monstre(x.Tag, NomsMonstres.TryGetValue(id, out var nom) ? Tr(nom) : titres[i].Length > 1 ? titres[i] : "", x.Famille, x.Classe); }).Where(m => m.Titre != "").ToList();
        // plusieurs créatures portent le même nom : on précise laquelle
        foreach (var g in r.GroupBy(m => m.Titre).Where(g => g.Count() > 1).ToList())
        {
            int n = 0; foreach (var m in g.ToList()) { string v = Variante(m.Etiquette); n++; r[r.IndexOf(m)] = m with { Variante = v != "" ? v : n == 1 ? "" : Trf($"variante {n}") }; }
        }
        return r.OrderBy(m => m.Titre, StringComparer.CurrentCultureIgnoreCase).ThenBy(m => m.Variante).ToList();
    }

    /// <summary>Créatures que le jeu ne nomme pas.</summary>
    static readonly Dictionary<string, string> NomsMonstres = new(StringComparer.OrdinalIgnoreCase)
    {
        ["TargetDummy"] = "Mannequin d'entraînement", ["TargetDummy.Player"] = "", ["FlatCritter"] = "", ["Cat.Town"] = "Chat du village", ["Camo.Fungus"] = "Baveur des champignons", ["Herd.Baby"] = "Bébé fouineur", ["Herd.Fungus"] = "Fouineur des champignons",
        ["Mite.Larva"] = "Larve d'acarien", ["Mite.Mama"] = "Mère acarien", ["CaretakerGolemBroken"] = "Golem d'écho brisé", ["Monstrosity"] = "Monstruosité", ["Monstrosity.Storm"] = "Monstruosité", ["Monstrosity.Moss.Storm"] = "Monstruosité de mousse",
        ["Villager"] = "Villageois", ["Villager.Camp"] = "Villageois du camp", ["Villager.Town"] = "Villageois de la ville", ["VillagerOld"] = "Vieux villageois", ["VillagerBaby"] = "Enfant villageois", ["VillagerBaby.Desert"] = "Enfant du désert", ["VillagerBaby.Forest"] = "Enfant de la forêt", ["VillagerBaby.Town"] = "Enfant de la ville", ["VillagerBaby.Town2"] = "Enfant de la ville"
    };

    static readonly (string Motif, string Nom)[] Variantes =
    [
        (".Storm", "tempête"), (".Big", "grosse"), ("SlimeMedium", "moyen"), ("SlimeSmall", "petit"), ("WitchSlime", "de sorcière"), (".Carapace", "à carapace"), (".Fungus", "des champignons"), (".Meadow", "des prairies"), (".Ravine", "des ravins"), ("SoulEngorged", "gorgé d'âmes"),
        ("LongRange", "longue portée"), (".Ambush", "en embuscade"), (".WithRider", "avec cavalier"), ("Gold", "en or"), ("Silver", "en argent"), ("Backpack", "à sac à dos"), (".Type3", "élite")
    ];
    static string Variante(string tag) => Tr(Variantes.FirstOrDefault(v => tag.Contains(v.Motif, StringComparison.OrdinalIgnoreCase)).Nom ?? "");

    public static string Lisible(string s)
    {
        var r = new System.Text.StringBuilder();
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i]; if (c is '.' or '_' or '-') { r.Append(' '); continue; }
            if (i > 0 && char.IsUpper(c) && char.IsLower(s[i - 1])) r.Append(' ');
            r.Append(c);
        }
        return r.ToString().Trim();
    }

    public static List<Station> Stations(Jeu j)
    {
        var l = new List<(string Region, Vec3 Pos, byte[] Nom)>();
        foreach (var (_, _, d) in Lignes(j, "MinecartStationRow"))
        {
            if (d[0x80] == 0) continue;
            string[] p = j.U.NomA(d, 0x30).Split('.'); string r = p.Length > 3 && p[2] == "Forest" ? "Forest.A1" : p.Length > 2 ? p[2] : "";
            if (!r.Contains('.') && r.Length > 2 && r[^2] is 'A' or 'R') r = r[..^2] + "." + r[^2..];
            l.Add((r, Vecteur(d, 0x58), d[0x70..0x80]));
        }
        var noms = j.Textes(l.Select(x => x.Nom).ToList()); var regions = l.Select(x => x.Region).Distinct().ToList();
        var titres = Regions(j, regions);
        return l.Select((x, i) => new Station(noms[i], x.Region, titres[x.Region], x.Pos)).Where(s => s.Titre != "").OrderBy(s => s.RegionTitre).ThenBy(s => s.Titre).ToList();
    }

    static Vec3 Vecteur(byte[] d, int o) => new(BitConverter.ToDouble(d, o), BitConverter.ToDouble(d, o + 8), BitConverter.ToDouble(d, o + 16));

    static Dictionary<string, string> Regions(Jeu j, List<string> regions)
    {
        var connues = regions.Where(r => j.U.ConnaitEtiquette("SW.Area." + r)).ToList(); var t = j.Titres(connues.Select(r => "SW.Area." + r).ToList());
        return regions.ToDictionary(r => r, r => connues.IndexOf(r) is var i and >= 0 && t[i].Length > 1 ? t[i] : Lisible(r));
    }

    /// <summary>Lieux remarquables ; les autres points de la table sont des repères internes sans intérêt pour le joueur.</summary>
    static readonly Dictionary<string, string> NomsLieux = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Boulder Crossroads"] = "Carrefour du rocher", ["Mosstrosity Entrance"] = "Antre de mousse", ["Shady Forest"] = "Forêt sombre", ["Spider Cave Entrance OW"] = "Grotte aux araignées", ["Waterfall Zone"] = "Cascade", ["Well"] = "Puits", ["Witch Hut Ext"] = "Hutte de la sorcière",
        ["Crossroads"] = "Carrefour", ["Farm"] = "Ferme", ["Honeycomb Fields"] = "Champs d'alvéoles", ["Mill"] = "Moulin", ["Scout Point"] = "Poste d'éclaireur", ["Spooky Barn"] = "Grange hantée", ["Burrow Badlands"] = "Terres des terriers", ["Fungalith Canyon"] = "Canyon de fongalite",
        ["Illager Camp 1 Entrance"] = "Camp illageois 1", ["Illager Camp 2 Entrance"] = "Camp illageois 2", ["Illager Camp 3 Entrance"] = "Camp illageois 3", ["Ravines"] = "Ravins", ["Boss"] = "Arène du boss", ["Boss Arena"] = "Arène du boss", ["Fortress Entrance"] = "Entrée de la forteresse",
        ["Fortress Exterior"] = "Abords de la forteresse", ["Musical Gate"] = "Porte musicale", ["Portal"] = "Portail", ["Ramparts Start"] = "Remparts", ["Docks"] = "Quais", ["Gate"] = "Porte de la ville", ["Cliffs"] = "Falaises", ["Boat"] = "Bateau", ["Fortress"] = "Forteresse", ["Tower"] = "Tour",
        ["Tower Top"] = "Sommet de la tour", ["Village"] = "Village", ["Ice Lagoon Cave Entrance"] = "Lagon gelé", ["Lake Area"] = "Lac", ["Noteblock Tower"] = "Tour musicale", ["Overgrown Tower"] = "Tour envahie", ["Ravager Tower"] = "Tour du ravageur", ["Encampment Tower"] = "Tour du campement", ["Vista"] = "Belvédère", ["Monarch Entrance"] = "Antre du monarque"
    };

    /// <summary>Donjons, failles et lieux remarquables, dans les régions où le jeu a une station.</summary>
    public static List<Lieu> Lieux(Jeu j)
    {
        var ouvertes = Stations(j).Select(s => s.RegionTitre).ToHashSet(); var l = new List<(string Region, string Nom, int Ordre, Vec3 Pos)>();
        foreach (var (_, _, d) in Lignes(j, "TeleportPointRow"))
        {
            string niveau = j.U.NomA(d, 0x60), zone = j.U.NomA(d, 0x10), id = j.U.NomA(d, 0x20); int k = id.IndexOf("TeleportPoint.", StringComparison.OrdinalIgnoreCase);
            if (niveau != "Overworld" || zone == "None" || k < 0) continue;
            var (nom, ordre) = NomLieu(id[(k + 14)..]); if (nom == "") continue;
            l.Add((string.Join('.', zone.Split('.').Skip(2).Take(2)), nom, ordre, Vecteur(d, 0x30)));
        }
        var titres = Regions(j, l.Select(x => x.Region).Distinct().ToList());
        return l.Where(x => ouvertes.Contains(titres[x.Region])).OrderBy(x => titres[x.Region]).ThenBy(x => x.Ordre).ThenBy(x => x.Nom, StringComparer.CurrentCulture).Select(x => new Lieu(x.Nom, titres[x.Region], x.Pos)).DistinctBy(x => (x.Region, x.Titre)).ToList();
    }

    static (string Nom, int Ordre) NomLieu(string s)
    {
        var p = s.Split('.').SkipWhile((x, i) => i == 0 || x is "A1" or "A2" or "FungusA1" or "MeadowA1").ToList(); if (p.Count == 0) p = [s];
        if (p.Count > 1 && p[0] is "Dungeon" or "Dungeons" or "Rift" or "Rifts") { int n = int.TryParse(new string(p[^1].Where(char.IsDigit).ToArray()), out int x) ? x : 1; bool donjon = p[0][0] == 'D'; return ($"{(donjon ? Tr("Donjon") : Tr("Faille"))} {n}", (donjon ? 1000 : 2000) + n); }
        return (Tr(NomsLieux.GetValueOrDefault(Lisible(string.Join('.', p)), "")), 0);
    }
}
