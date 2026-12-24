using System.Globalization;
using System.Text.RegularExpressions;

namespace DungeonsTrainer.Moteur;

/// <summary>Ce que désigne un repère de la carte.</summary>
public enum Sorte { Station, Passage, Donjon, Faille, Epreuve, Grotte, Boss, Tempete, Coffre, Talisman, Golem, Marchand, Forgeron, Enchanteur, Quete, Cache, Possible, Serrure, Generateur }

/// <summary>
/// Endroit fixe de la carte. « Arrivee » est le point où déposer le joueur quand ce n'est pas l'endroit même.
/// Une entrée a un point de téléportation, et une zone derrière elle si elle mène toujours au même endroit. « Lien » est le repère qui va avec : un golem et sa serrure.
/// </summary>
public sealed record Marque(string Id, Sorte Sorte, string Titre, string Detail, string Zone, Vec3 Position, Vec3? Arrivee = null, string Point = "", string Derriere = "", string Lien = "")
{
    public Vec3 Depot => Arrivee ?? Position;
}

/// <summary>Contrée du jeu, avec le nom qu'il lui donne et l'endroit où l'écrire. Certaines demandent une extension payante.</summary>
public sealed record Zone(string Nom, string Titre, Vec3 Position, bool Extension = false);

/// <summary>Une carte du jeu : un carré de blocs dont l'image est découpée en carreaux. Le nord du jeu (+X) est en haut.</summary>
public sealed record Region(string Nom, string Titre, int Cote, double MinX, double MinY, double MaxX, double MaxY, double Bas, double Haut)
{
    /// <summary>Côté d'un carreau de l'image du jeu, en blocs.</summary>
    public const int Carreau = 200;
    public int Carreaux => (Cote + Carreau - 1) / Carreau;
    /// <summary>Les carreaux sont posés depuis le bas de la carte : la première rangée la dépasse d'autant de blocs.</summary>
    public int Debord => Carreaux * Carreau - Cote;

    /// <summary>Position en blocs depuis le coin haut gauche de la carte.</summary>
    public (double X, double Y) Projeter(Vec3 p) => (p.Y / 100 - MinY, MinX + Cote - p.X / 100);
    public Vec3 Situer(double x, double y, double z = 0) => new((MinX + Cote - y) * 100, (x + MinY) * 100, z);

    /// <summary>Où déposer le joueur près d'un endroit, debout sur le sol. Rien si l'on ne peut marcher nulle part autour.</summary>
    public Vec3? Poser(Relief t, Vec3 v) { var (x, y) = Projeter(v); return t.Pres(x, y) is { } b ? Situer(b.X + .5, b.Y + .5, (t.Sol(b.X, b.Y) + Bas + 2) * 100) : null; }
    public bool Contient(Vec3 p, double marge = 0) => p.X / 100 >= MinX - marge && p.X / 100 <= MaxX + marge && p.Y / 100 >= MinY - marge && p.Y / 100 <= MaxY + marge;

    /// <summary>Carte où se trouve une zone. Leurs étendues se chevauchent : la position seule ne suffit pas.</summary>
    public static string De(string zone) => zone.Split('.')[0] switch
    {
        "Camp" => "Camp", "Town" or "Plains" or "Forest" or "Desert" => "Overworld", "Meadow" when !zone.StartsWith("Meadow.R") => "Sift", "Carapace" or "Fungus" => "Sift", _ => ""
    };
}

/// <summary>Horaire des tempêtes d'âmes : une à la fois, zone après zone, à heures fixes.</summary>
public sealed record Cadence(DateTime Debut, int Duree, int Pas, string[] Zones)
{
    /// <summary>Prochain passage dans une zone : déjà commencé si « Dans » est négatif ou nul.</summary>
    public (TimeSpan Dans, TimeSpan Reste)? Prochaine(string zone, DateTime maintenant)
    {
        int k = Array.IndexOf(Zones, zone); if (k < 0 || Pas <= 0) return null;
        double t = (maintenant - Debut).TotalSeconds; long tour = (long)Math.Floor(t / Pas); int n = Zones.Length;
        for (long i = tour; i < tour + n + 1; i++)
        {
            if (((i % n) + n) % n != k) continue; double debut = (double)i * Pas - t, fin = debut + Duree;
            if (fin > 0) return (TimeSpan.FromSeconds(debut), TimeSpan.FromSeconds(fin));
        }
        return null;
    }
}

/// <summary>
/// Tout ce que la carte a de fixe. Gardé sur le disque : elle s'ouvre aussi sans le jeu.
/// « Quetes » donne le titre de chaque quête, « Interieurs » le nom de ce que cachent les entrées de donjons et de failles.
/// </summary>
public sealed record Plan(int Format, string Langue, Region[] Regions, Zone[] Zones, Marque[] Marques, Cadence? Tempetes, Dictionary<string, string> Quetes, Dictionary<string, string> Interieurs)
{
    public const int FormatActuel = 2;

    /// <summary>Nom d'un intérieur : « Ravines.T1.Dungeon.9 » → « Ravins ».</summary>
    public string Interieur(string zone)
    {
        for (string z = zone; z != ""; z = z.LastIndexOf('.') is > 0 and var k ? z[..k] : "") if (Interieurs.TryGetValue(z, out var t)) return t;
        return "";
    }
    /// <summary>Titre de la quête d'un objectif : « CA02_E04_Destination_2576_0 » → celui de « CA02 ».</summary>
    public string TitreDeQuete(string cle) => Quetes.Where(q => cle.StartsWith(q.Key + "_", StringComparison.OrdinalIgnoreCase)).MaxBy(q => q.Key.Length).Value ?? "";
}

/// <summary>Repère que le jeu tient à jour lui-même : objectif, joueur, tempête…</summary>
public sealed record Vif(string Cle, GenreVif Genre, Vec3 Position, double Cap, string Region);
public enum GenreVif : byte { Aucun, DonneurDeQuete, Objectif, ObjectifSuivi, Ennemi, Boss, Joueur, Porte, Donjon, Faille, Portail, Station, Retour, Marchand, Forgeron, Enchanteur, Coffre, Signal, Zone, Compagnon, Acteur, Tempete, EpreuveDuJour, EpreuveDeLaSemaine }

/// <summary>État du monde à l'instant. « Ouverts » donne, pour chaque entrée, la zone qui s'y trouve en ce moment.</summary>
public sealed record Situation(string Region, string Zone, bool Dedans, HashSet<string> Decouverts, Dictionary<string, string> Ouverts, HashSet<string> Fermes, Dictionary<string, EtatQuete> Quetes, List<Vif> Vifs, List<Butin> Reserve, ulong Monde);
/// <summary>Coffre ou pots que le jeu a placés dans une zone chargée. « Sort » : cet endroit pourrait contenir autre chose une autre fois.</summary>
public sealed record Butin(string Etiquette, Vec3 Position, bool Sort);
public enum EtatQuete : byte { Aucun, Verrouillee, EnCours, Offerte, Terminee, Echouee, Indisponible }

/// <summary>Zones explorées d'une carte : une case par 32 blocs, de 0 (jamais vue) à 255.</summary>
public sealed record Brume(string Region, int Colonnes, int Lignes, double X1, double Y0, byte[] Cases)
{
    public const int Pas = 32;
}

/// <summary>Lit les cartes du jeu et tout ce qu'il y place, dans ses propres tables.</summary>
public static partial class Cartographe
{
    const string Zones = "SW.Area.", Portes = "SW.Doorway.";
    static string Court(string etiquette, string prefixe) => etiquette.StartsWith(prefixe, StringComparison.OrdinalIgnoreCase) ? etiquette[prefixe.Length..] : etiquette;

    // ---------------------------------------------------------------- ce qui ne bouge pas
    /// <summary>« appris » : coffres que le trainer a vus en jeu et que son relevé ne connaît pas.</summary>
    public static Plan Lire(Jeu j, Func<IReadOnlyList<byte[]>, string[]> textes, Func<IReadOnlyList<string>, string[]> titres, IEnumerable<(string Etiquette, Vec3 Position)>? appris = null)
    {
        var t0 = Rangee.ToutesLesTables(j); IEnumerable<Rangee> Lignes(string structure) => t0[structure].SelectMany(t => Rangee.Lignes(j, t)); var points = new Dictionary<string, (string Zone, Vec3 Pos)>(StringComparer.OrdinalIgnoreCase);
        foreach (var l in Lignes("TeleportPointRow")) if (l.Nom("Level") == "Overworld") points.TryAdd(l.Nom("IdTag"), (Court(l.Nom("AreaTag"), Zones), l.Vecteur("Location")));

        var brouillon = new List<(string Id, Sorte Sorte, string Titre, string Detail, string Zone, Vec3 Pos, Vec3? Arrivee, string Point, string Derriere)>(); var noms = new List<(int Rang, bool Detail, byte[] Texte)>(); var extensions = new HashSet<string>();
        void Poser(string id, Sorte s, string titre, string zone, Vec3 p, Vec3? arrivee = null, string detail = "", string point = "", string derriere = "") => brouillon.Add((id, s, titre, detail, zone, p, arrivee, point, derriere));

        // stations
        foreach (var l in Lignes("MinecartStationRow"))
        {
            if (!l.Vrai("bVisibleOnMap")) continue; string point = l.Nom("TeleportPointTag"); var p = l.Vecteur("StationLocation"); bool connu = points.TryGetValue(point, out var a);
            string zone = connu && Region.De(a.Zone) != "" ? Principale(a.Zone) : ZoneVoisine(points.Values, p); if (Region.De(zone) == "") continue;
            if (l.Nom("IdentifyAsTypeTag").Contains("DLC", StringComparison.OrdinalIgnoreCase)) extensions.Add(zone);
            noms.Add((brouillon.Count, false, l.Texte("StationName"))); Poser(l.Nom("IdTag"), Sorte.Station, "", zone, p, connu ? a.Pos : null);
        }

        // entrées : un côté dehors, l'autre dans la zone qui dit ce qu'on y trouve
        var portes = new Dictionary<string, (string Zone, string Point)>(StringComparer.OrdinalIgnoreCase); var vers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var l in Lignes("AreaBondRow"))
        {
            foreach (var d in l.Liste("Doorways")) portes.TryAdd(d.Nom("ID"), (Court(d.Nom("Area"), Zones), d.Nom("TeleportPoint")));
            foreach (var p in l.Liste("Passages")) { vers.TryAdd(p.Nom("A"), p.Nom("B")); vers.TryAdd(p.Nom("B"), p.Nom("A")); }
        }
        foreach (var (id, (zone, point)) in portes)
        {
            string s = Court(id, Portes); if (!Dehors(zone) || !points.TryGetValue(point, out var p) || SansInteret.IsMatch(s)) continue;
            string derriere = vers.TryGetValue(id, out var autre) && portes.TryGetValue(autre, out var q) ? q.Zone : "";
            if (Numero(s, "Dungeons?") is int n) Porte(Sorte.Donjon, Trf($"Donjon {n}"));
            else if (Numero(s, "Rifts?") is int f) Porte(Sorte.Faille, Trf($"Faille {f}"));
            else if (s.StartsWith("WeeklyTrials.")) Porte(Sorte.Epreuve, s.EndsWith("Daily") ? Tr("Épreuve du jour") : Tr("Épreuve de la semaine"));
            else if (Dehors(derriere) || derriere.StartsWith("Meadow.R") || derriere.StartsWith("DeepDark")) Porte(Sorte.Passage, "→" + derriere);
            else if (derriere != "") Porte(derriere is "Lush.Boss" or "Ravines.Boss" or "Plains.A2.BossTower" ? Sorte.Boss : Sorte.Grotte, "·" + derriere);
            void Porte(Sorte sorte, string titre) => Poser(id, sorte, titre, zone, p.Pos, point: point, derriere: derriere);
        }

        // marchands
        foreach (var l in Lignes("MerchantLocationTableRow"))
        {
            var sorte = (GenreVif)l.Octet("MarkerType") switch { GenreVif.Forgeron => Sorte.Forgeron, GenreVif.Enchanteur => Sorte.Enchanteur, _ => Sorte.Marchand }; var p = l.Vecteur("Location"); string zone = ZoneVoisine(points.Values, p); if (zone == "") continue;
            noms.Add((brouillon.Count, false, l.Texte("MerchantName"))); noms.Add((brouillon.Count, true, l.Texte("MerchantDescription"))); Poser(l.Nom("GameStateTypeTag"), sorte, "", zone, p);
        }

        // tempêtes d'âmes
        foreach (var l in Lignes("AreaTableRow"))
        {
            var p = l.Sous("AreaDefinition").Sous("SoulstormDef").Vecteur("Location"); string zone = Court(l.Nom("TypeTag"), Zones); if (p == default || Region.De(zone) == "") continue;
            Poser("Tempete." + zone, Sorte.Tempete, Tr("Tempête d'âmes"), zone, p);
        }

        // contrées ouvertes : celles où le jeu a une station. Les autres ne sont pas encore jouables.
        var ouvertes = brouillon.Where(m => m.Sorte == Sorte.Station).Select(m => m.Zone).ToHashSet(); var labels = Etiquettes(j); foreach (var z in labels.Keys) ouvertes.Add(z);

        // ce que donne le relevé : coffres, golems, générateurs et quêtes
        var quetes = new Dictionary<string, (byte[] Titre, int Genre)>(StringComparer.OrdinalIgnoreCase);
        foreach (ulong q in j.U.Instances(c => c == "QuestDescriptor")) quetes.TryAdd(j.LireTexte(j.M.Octets(q + (ulong)j.U.Offset(q, "ID"), 16)), (j.M.Octets(q + (ulong)j.U.Offset(q, "UiLabel"), 16), j.M.Lire<byte>(q + (ulong)j.U.Offset(q, "QuestType"))));
        var talismans = new List<(int Rang, string Etiquette)>(); var releve = Releve.Livre(); var liens = Releve.Paires(releve); var dehors = points.Values.Where(x => ouvertes.Contains(Principale(x.Zone))).ToList();
        foreach (var (etiquette, p) in releve.Concat((appris ?? []).Where(x => Releve.Coffre(x.Etiquette) && !releve.Any(y => y.Etiquette.StartsWith("SW.LootActor.") && Releve.Meme(x.Position, y.Position)))))
        {
            string zone = ZoneVoisine(dehors, p); if (Region.De(zone) == "") continue;
            if (Releve.Quete(etiquette) is { Length: > 0 } id)
            {
                if (!quetes.TryGetValue(id, out var q)) continue; bool refaire = id.Contains("_BR", StringComparison.OrdinalIgnoreCase); string genre = refaire ? Tr("Boss à affronter de nouveau") : q.Genre == 0 ? Tr("Quête principale") : Tr("Quête secondaire"); if (Releve.Precision(etiquette) == "dedans") genre += ". " + Tr("À l'intérieur : passe par ici.");
                var place = p; while (brouillon.Any(m => m.Pos.Distance(place) < 300)) place = place with { Y = place.Y + 600 };                                  // un même personnage donne parfois deux quêtes : côte à côte, on peut choisir
                noms.Add((brouillon.Count, false, q.Titre)); Poser("Quete." + id, refaire ? Sorte.Boss : Sorte.Quete, "", zone, place, p, genre); continue;
            }
            if (Releve.Placer(etiquette, p, zone) is not { } r) continue; string talisman = "SW.Item.Talisman." + etiquette.Split('#')[0].Split('.')[^1];
            if (r.Sorte == Sorte.Talisman && j.U.ConnaitEtiquette(talisman)) talismans.Add((brouillon.Count, talisman)); Poser(r.Id, r.Sorte, r.Titre, zone, p, detail: r.Detail);
        }

        // noms, dans la langue du jeu
        var ids = quetes.Keys.ToList(); var lus = textes([.. noms.Select(x => x.Texte), .. ids.Select(q => quetes[q].Titre)]); var titresQuetes = ids.Select((q, i) => (q, t: lus[noms.Count + i].Trim())).Where(x => x.t != "" && !x.t.Contains(".csv,")).ToDictionary(x => x.q, x => x.t); for (int i = 0; i < noms.Count; i++) { var (r, detail, _) = noms[i]; brouillon[r] = detail ? brouillon[r] with { Detail = lus[i] } : brouillon[r] with { Titre = lus[i] }; }
        var nt = titres(talismans.Select(t => t.Etiquette).ToList()); for (int i = 0; i < talismans.Count; i++) if (nt[i].Length > 1) brouillon[talismans[i].Rang] = brouillon[talismans[i].Rang] with { Detail = $"{nt[i]}. {brouillon[talismans[i].Rang].Detail}".TrimEnd() };
        var zones = ouvertes.Concat(brouillon.Where(m => m.Titre is ['→' or '·', ..]).Select(m => m.Titre[1..])).Distinct().Where(z => j.U.ConnaitEtiquette(Zones + z)).ToList();
        var nz = titres(zones.Select(z => Zones + z).ToList()); var nom = zones.Select((z, i) => (z, t: nz[i].Trim())).Where(x => x.t.Length > 1 && !x.t.StartsWith("SW.")).ToDictionary(x => x.z, x => x.t);
        // ce que cachent les entrées : le jeu ne nomme pas toutes les zones d'un même genre
        static string Genre(string z) => z.StartsWith("Meadow") ? "Meadow.T1" : z.Split('.')[0]; var genres = Lignes("AreaTableRow").Select(l => Court(l.Nom("TypeTag"), Zones)).Where(z => z.Contains("Dungeon") || z is "DeepDark.A1" or "Meadow.T1" || z.StartsWith("Burrows")).GroupBy(Genre).Where(g => g.Key != "Test").SelectMany(g => g.OrderBy(z => z is "DeepDark.A1" or "Meadow.T1" ? 0 : 1).Take(12)).ToList();
        var ng = titres(genres.Select(z => Zones + z).ToList()); var interieurs = genres.Select((z, i) => (g: Genre(z), t: ng[i].Trim())).Where(x => x.t.Length > 1 && !x.t.StartsWith("SW.")).DistinctBy(x => x.g).ToDictionary(x => x.g, x => x.t);
        string Nom(string z) => NomsZones.TryGetValue(z, out var t) ? Tr(t) : nom.GetValueOrDefault(z, "") is { Length: > 0 } v ? v : Catalogue.Lisible(z);

        var marques = new List<Marque>();
        foreach (var m in brouillon.Where(m => ouvertes.Contains(m.Zone)))
        {
            string t = m.Titre switch { ['→', .. var z] => z.StartsWith("DeepDark") ? Nom(z) : Trf($"Vers : {Nom(z)}"), ['·', .. var z] => Nom(z), _ => m.Titre.Trim() }; if (t == "" || t.Contains(".csv,")) continue;
            if (m.Point != "" && marques.Any(x => x.Sorte == m.Sorte && x.Titre == t && x.Position.Distance(m.Pos) < 400)) continue;          // deux portes pour une même entrée
            marques.Add(new(m.Id, m.Sorte, t, m.Detail, m.Zone, m.Pos, m.Arrivee, m.Point, m.Derriere, liens.GetValueOrDefault(m.Id, "")));
        }

        var regions = new List<Region>();
        foreach (var l in Lignes("WorldRegionMapDataRow"))
        {
            var b = l.Sous("RegionData").Sous("Bounds"); string n = l.Nom("RegionTag").Split('.')[^1];
            regions.Add(new(n, NomsRegions.TryGetValue(n, out var t) ? Tr(t) : n == "Camp" ? Nom("Camp.A1") : Catalogue.Lisible(n), b.Entier("MapDims"), b.Entier("MinPos"), b.Entier("MinPos", 1), b.Entier("MaxPos"), b.Entier("MaxPos", 1), b.Entier("FullZRange"), b.Entier("FullZRange", 1)));
        }
        if (regions.Count == 0) throw new ErreurMoteur(Tr("Le jeu ne donne pas ses cartes."));
        int Rang(string n) => n switch { "Overworld" => 0, "Sift" => 1, _ => 2 };
        return new(Plan.FormatActuel, CultureInfo.CurrentCulture.TwoLetterISOLanguageName, [.. regions.OrderBy(r => Rang(r.Nom))],
            [.. ouvertes.Where(z => Region.De(z) != "").Select(z => new Zone(z, Nom(z), labels.TryGetValue(z, out var p) ? p : Milieu(marques.Where(m => m.Zone == z)), extensions.Contains(z))).OrderBy(z => z.Titre, StringComparer.CurrentCultureIgnoreCase)], [.. marques], Horaire(Lignes), titresQuetes, interieurs);
    }

    /// <summary>Ajoute des coffres que le jeu vient de montrer et que la carte ignorait.</summary>
    public static Plan Completer(Plan plan, IEnumerable<(string Etiquette, Vec3 Position)> vus)
    {
        var l = plan.Marques.ToList();
        foreach (var (e, p) in vus)
        {
            if (!Releve.Coffre(e) || l.Any(m => Releve.EstCoffre(m.Sorte) && Releve.Meme(m.Position, p)) || l.Where(m => m.Sorte != Sorte.Tempete).MinBy(m => m.Position.Distance(p)) is not { } voisine || voisine.Position.Distance(p) > 30000 || Releve.Placer(e, p, voisine.Zone) is not { } r) continue; l.Add(r);
        }
        return l.Count == plan.Marques.Length ? plan : plan with { Marques = [.. l] };
    }

    static Vec3 Milieu(IEnumerable<Marque> l) { var t = l.ToList(); return t.Count == 0 ? default : new(t.Average(m => m.Position.X), t.Average(m => m.Position.Y), t.Average(m => m.Position.Z)); }

    /// <summary>Zone du point de téléportation le plus proche : il y en a partout où l'on peut aller.</summary>
    static string ZoneVoisine(IEnumerable<(string Zone, Vec3 Pos)> points, Vec3 p)
    {
        string z = ""; double d = 30000; foreach (var x in points) if (Region.De(x.Zone) != "" && x.Pos.Distance(p) is var k && k < d) { d = k; z = Principale(x.Zone); }
        return z;
    }
    /// <summary>« Forest.A1.SpiderCaves » est un intérieur de « Forest.A1 ».</summary>
    static string Principale(string zone) { var p = zone.Split('.'); return p.Length > 2 ? p[0] + "." + p[1] : zone; }
    static bool Dehors(string zone) => Region.De(zone) != "" && Principale(zone) == zone;

    static int? Numero(string s, string mot) { var m = Regex.Match(s, $@"\.{mot}\.(\d+)$", RegexOptions.IgnoreCase); return m.Success ? int.Parse(m.Groups[1].Value) : null; }

    /// <summary>Portes de service du jeu : sorties, essais, passages intérieurs et doublons.</summary>
    static readonly Regex SansInteret = new(@"Debug|Test|\.Gimmick\.|\.Exit$|FortressExit|\.Temp$|OldPortal|Tutorial|\.Interior\.(?!Mosstrosity)|\.Tower1\.(Top|SecretWall)$|SQTower|Junction|Courtyard\.MainHall|Stair\.", RegexOptions.IgnoreCase);

    static readonly Dictionary<string, string> NomsRegions = new() { ["Overworld"] = "Surface", ["Sift"] = "Le Sift" };

    /// <summary>Zones que le jeu ne nomme pas, ou à qui il donne le nom de toute la contrée.</summary>
    static readonly Dictionary<string, string> NomsZones = new()
    {
        ["Plains.A1.ScoutPoint"] = "Poste d'éclaireur", ["Plains.A2.NatInteriors"] = "Grotte cachée", ["Meadow.A1.NatInteriors"] = "Grotte cachée", ["Desert.A1.QuestTowers"] = "Tour de la forteresse", ["Desert.A1.Watchtower"] = "Tour de guet", ["Desert.A1.TinyTower1"] = "Tour de la forteresse",
        ["Desert.A1.TinyTower2"] = "Tour de la forteresse", ["Desert.A1.TinyTower3"] = "Tour de la forteresse", ["Desert.A1.Tower"] = "Tour de la forteresse", ["Lush.Boss"] = "Antre de la monstruosité de mousse", ["Ravines.Boss"] = "Antre du monarque"
    };

    /// <summary>Noms de contrées écrits sur la carte du jeu, avec leur place.</summary>
    static Dictionary<string, Vec3> Etiquettes(Jeu j)
    {
        try { return Marqueurs(j, Sous(j, "MapMarkerSubsystem")).Where(v => v.Genre == GenreVif.Zone).DistinctBy(v => v.Cle).ToDictionary(v => Court(v.Cle, Zones), v => v.Position); }
        catch (ErreurMoteur) { return []; }
    }

    static Cadence? Horaire(Func<string, IEnumerable<Rangee>> lignes)
    {
        foreach (var t in lignes("SoulStormScheduleTimeTableRow"))
            foreach (var r in lignes("SoulStormScheduleAreaRotationTableRow"))
                if (DateTime.TryParseExact(t.Chaine("Timestamp"), "yyyy.MM.dd-HH.mm.ss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var d) && t.Entier("CadenceInSeconds") is > 0 and var pas && r.Etiquettes("AreaTags") is { Count: > 0 } z)
                    return new(d, t.Entier("DurationInSeconds"), pas, [.. z.Select(x => Court(x, Zones))]);
        return null;
    }

    // ---------------------------------------------------------------- ce qui change
    static ulong Sous(Jeu j, string classe) => j.U.Instances(c => c == classe).FirstOrDefault(o => j.U.ParentDe(o) == j.Monde) is var a and not 0 ? a : throw new ErreurMoteur(Trf($"« {classe} » absent de cette version du jeu."));

    /// <summary>Repères affichés par le jeu en ce moment. Sa liste n'a pas de nom : on la reconnaît à sa forme.</summary>
    static List<Vif> Marqueurs(Jeu j, ulong s)
    {
        const int pas = 0x70; ulong q = j.M.Ptr(s + 0x70); int n = j.M.Lire<int>(s + 0x78); var r = new List<Vif>(); if (q == 0 || n is <= 0 or > 5000) return r;
        var d = j.M.Bloc(q, n * pas);
        for (int i = 0; i < n; i++)
        {
            int o = i * pas; byte g = d[o + 0x20]; if (g is 0 or > (byte)GenreVif.EpreuveDeLaSemaine) continue;
            var p = new Vec3(BitConverter.ToDouble(d, o + 0x28), BitConverter.ToDouble(d, o + 0x30), BitConverter.ToDouble(d, o + 0x38)); if (!(Math.Abs(p.X) < 1e7 && Math.Abs(p.Y) < 1e7 && Math.Abs(p.Z) < 1e6)) continue;
            r.Add(new(j.LireTexte(d.AsSpan(o, 16)), (GenreVif)g, p, BitConverter.ToSingle(d, o + 0x40), Court(j.U.NomA(d, o + 0x44), "SW.Region.")));
        }
        return r;
    }

    /// <summary>Suit le monde du jeu sans rien lui demander : tout est lu dans sa mémoire.</summary>
    public sealed class Observateur(Jeu j)
    {
        ulong _monde, _controleur, _regions, _marqueurs, _liens, _reserve, _etat, _quetes; List<ulong> _aires = []; long _prochain;

        /// <summary>Retrouve les objets du monde quand il a changé. Au plus une fois toutes les quelques secondes : la recherche prend un dixième de seconde.</summary>
        bool Pret()
        {
            if (_monde == j.Monde && _controleur == j.Controleur && j.U.Existe(_regions) && j.U.Existe(_etat) && (_aires.Count == 0 || j.U.Existe(_aires[0]))) return true;
            if (Environment.TickCount64 < _prochain) return _monde == j.Monde && _regions != 0; _prochain = Environment.TickCount64 + 5000;
            j.U.LireObjets(); var par = new Dictionary<string, List<ulong>>();
            foreach (ulong a in j.U.Instances(c => c is "ClientMapsSubsystem" or "MapMarkerSubsystem" or "AreaBondSubsystem" or "SWActorStreamingSubsystem" or "WorldStateObject" or "ProceduralAreaImpl" or "QuestPlayerProgress"))
            {
                ulong p = j.U.ParentDe(a); if (p != j.Monde && j.U.ParentDe(p) != j.Monde) continue; string c = j.U.NomClasse(a); if (!par.TryGetValue(c, out var l)) par[c] = l = []; l.Add(a);
            }
            ulong Un(string c) => par.TryGetValue(c, out var l) ? l[0] : 0;
            _regions = Un("ClientMapsSubsystem"); _marqueurs = Un("MapMarkerSubsystem"); _liens = Un("AreaBondSubsystem"); _reserve = Un("SWActorStreamingSubsystem"); _etat = Un("WorldStateObject"); _quetes = Un("QuestPlayerProgress"); _aires = par.GetValueOrDefault("ProceduralAreaImpl") ?? [];
            _monde = j.Monde; _controleur = j.Controleur; return _regions != 0;
        }

        public Situation? Lire()
        {
            if (!Pret()) return null; var (region, zone, dedans) = Endroit();
            return new(region, zone, dedans, Decouverts(), Ouverts(), Fermes(), Quetes(), _marqueurs == 0 ? [] : Marqueurs(j, _marqueurs), Reserve(), _monde);
        }

        /// <summary>Carte où est le joueur, et si c'est à l'intérieur : donjon, grotte, bâtiment.</summary>
        (string, string, bool) Endroit()
        {
            const int pas = 0x28; ulong a = _regions + (ulong)j.U.Offset(_regions, "PlayerRegions"), q = j.M.Ptr(a); int n = j.M.Lire<int>(a + 8);
            for (int i = 0; q != 0 && i < n && i < 64; i++)
            {
                var d = j.M.Octets(q + (ulong)(i * pas), pas); if (BitConverter.ToUInt64(d) != j.Pion) continue;
                string r = j.U.NomA(d, 8), o = j.U.NomA(d, 16); bool carte = r.StartsWith("SW.Region.", StringComparison.OrdinalIgnoreCase);
                return (carte ? Court(r, "SW.Region.") : "", Court(o == "None" ? carte ? "" : r : o, Zones), !carte || d[24] != 0);
            }
            return ("", "", false);
        }

        HashSet<string> Decouverts()
        {
            var r = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void De(ulong objet, string stations)
            {
                if (objet == 0) return; ulong a = objet + (ulong)j.U.Offset(objet, stations); foreach (string s in Rangee.Etiquettes(j, j.M.Ptr(a), j.M.Lire<int>(a + 8))) r.Add(s);
                foreach (var d in Rangee.Tableau(j, objet, "DiscoveredDungeonDoors")) r.Add(d.Nom("DoorId"));
            }
            De(_etat, "MinecartStations"); De(j.U.Champ(j.Controleur, "WorldExplorationComponent"), "DiscoveredMinecartStations"); return r;
        }

        /// <summary>Entrées de donjons et de failles actives : point de téléportation → zone tirée au sort derrière.</summary>
        Dictionary<string, string> Ouverts()
        {
            var r = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); if (_aires.Count == 0) return r; int o = j.U.Offset(_aires[0], "OverworldEntranceTeleportPoint");
            foreach (ulong a in _aires) { var d = j.M.Octets(a + (ulong)o, 0x98); if (d[0x90] == 1 && j.U.NomA(d, 0x20) is var p && p.StartsWith("SW.", StringComparison.OrdinalIgnoreCase)) r[p] = Court(j.U.NomA(a + 0x40), Zones); }
            return r;
        }

        /// <summary>Portes que l'histoire garde fermées pour l'instant.</summary>
        HashSet<string> Fermes()
        {
            const int pas = 0x24; var r = new HashSet<string>(StringComparer.OrdinalIgnoreCase); if (_liens == 0) return r;
            ulong q = j.M.Ptr(_liens + 0x30); int n = j.M.Lire<int>(_liens + 0x38); if (q == 0 || n is <= 0 or > 20000) return r; var d = j.M.Bloc(q, n * pas);
            if (!j.U.NomA(d, 0).StartsWith(Portes, StringComparison.OrdinalIgnoreCase)) return r;
            for (int i = 0; i < n; i++) if (BitConverter.ToInt32(d, i * pas + 0x20) == 0) r.Add(j.U.NomA(d, i * pas)); return r;
        }

        /// <summary>Où en est ce joueur dans chaque quête. Le jeu les range par joueur : deux en écran partagé.</summary>
        Dictionary<string, EtatQuete> Quetes()
        {
            var r = new Dictionary<string, EtatQuete>(StringComparer.OrdinalIgnoreCase); if (_quetes == 0) return r;
            ulong type = j.U.Trouver("QuestsFeature.QuestProgressContainer"), a = _quetes + (ulong)j.U.Offset(_quetes, "PermanentQuestProgress"), q = j.M.Ptr(a); int n = j.M.Lire<int>(a + 8), taille = j.M.Lire<int>(type + 0x58), pas = 8 + taille + 8;
            for (int i = 0; q != 0 && i < n && i < 8; i++)
            {
                var d = j.M.Octets(q + (ulong)(i * pas), pas); if (BitConverter.ToUInt64(d) != j.Controleur) continue;
                foreach (var x in new Rangee(j, type, d, 8).Liste("QuestProgress")) r[x.Chaine("QuestId")] = (EtatQuete)x.Octet("State");
            }
            return r;
        }

        /// <summary>Coffres et pots que le jeu garde prêts dans les zones chargées.</summary>
        List<Butin> Reserve()
        {
            const int pas = 0x1A0; var r = new List<Butin>(); if (_reserve == 0) return r;
            ulong q = j.M.Ptr(_reserve + 0xA8); int n = j.M.Lire<int>(_reserve + 0xB0); if (q == 0 || n is <= 0 or > 20000) return r; var d = j.M.Bloc(q, n * pas);
            for (int i = 0; i < n; i++)
            {
                string t = j.U.NomA(d, i * pas); if (!Releve.Utile(t)) continue; int o = i * pas + 0x40; var p = new Vec3(BitConverter.ToDouble(d, o), BitConverter.ToDouble(d, o + 8), BitConverter.ToDouble(d, o + 16));
                if (Math.Abs(p.X) < 1e7 && Math.Abs(p.Y) < 1e7 && p != default) r.Add(new(t, p, Releve.Coffre(t) && AuSort(d, i * pas)));
            }
            return r;
        }
        /// <summary>Endroit où le jeu tire au sort un coffre ou des pots : son mécanisme lié est là, mais ne mène à rien.</summary>
        bool AuSort(byte[] d, int e)
        {
            ulong q = BitConverter.ToUInt64(d, e + 0x148); int n = BitConverter.ToInt32(d, e + 0x150);
            for (int i = 0; q != 0 && i < n && i < 12; i++) if (j.U.NomA(q + (ulong)(i * 0x20)) == "SW.InstanceData.LinkedGimmickData") { ulong m = j.M.Ptr(q + (ulong)(i * 0x20) + 16); return m != 0 && j.U.NomA(m + 8) == "None"; }
            return false;
        }

        /// <summary>Zones explorées de chaque carte.</summary>
        public List<Brume> Explorees()
        {
            var r = new List<Brume>(); ulong f = j.U.Champ(j.Controleur, "FogOfWarComponent"); if (f == 0) return r;
            var c = Rangee.Dans(j, f, "AreaDataCollection");
            foreach (var x in c.Liste("Items"))
            {
                int colonnes = x.Entier("Size"), lignes = x.Entier("Size", 1); if (colonnes is <= 0 or > 2000 || lignes is <= 0 or > 2000) continue;
                var brut = x.Brut("Data"); ulong q = BitConverter.ToUInt64(brut); int n = BitConverter.ToInt32(brut, 8); if (q == 0 || n != colonnes * lignes) continue;
                r.Add(new(Court(x.Nom("Tag"), "SW.Region."), colonnes, lignes, x.Entier("WorldPosition") + colonnes * Brume.Pas, x.Entier("WorldPosition", 1), j.M.Bloc(q, n)));
            }
            return r;
        }
    }
}
