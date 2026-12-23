using System.Diagnostics;

namespace DungeonsTrainer.Fichiers;

public sealed record Copie(string Chemin, string Nom, DateTime Date, long Octets)
{
    public string Detail => Date.ToString(Tr("d MMMM yyyy 'à' HH'h'mm")) + " · " + Trf($"{Math.Max(1, Octets / 1024):N0} Ko");
}

/// <summary>Copies de sécurité de la sauvegarde du jeu.</summary>
public sealed class Sauvegardes(string source, string dossier)
{
    public static string DossierDuJeu { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages", "Microsoft.MinecraftDungeons2_8wekyb3d8bbwe", "SystemAppData", "wgs");
    public string Dossier => dossier;
    public bool JeuPresent => Directory.Exists(source);
    public static bool JeuOuvert => Process.GetProcessesByName("Dungeons-WinGDK-Shipping").Length > 0;

    static long Taille(string d) => new DirectoryInfo(d).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length);

    public List<Copie> Lister()
    {
        if (!Directory.Exists(dossier)) return [];
        return new DirectoryInfo(dossier).EnumerateDirectories().Where(d => d.EnumerateFiles("*", SearchOption.AllDirectories).Any())
            .Select(d => new Copie(d.FullName, Titre(d.Name), Moment(d), Taille(d.FullName))).OrderByDescending(c => c.Date).ToList();
    }

    // le nom du dossier se termine par la date : 2026-12-23_07h24
    static int Coupe(string nom) { int i = nom.Length - 16; return i >= 1 && nom[i - 1] == '_' && DateTime.TryParseExact(nom[i..], "yyyy-MM-dd_HH'h'mm", null, 0, out _) ? i : -1; }
    static string Titre(string nom) { int i = Coupe(nom); string t = (i > 0 ? nom[..(i - 1)] : nom).Replace('-', ' ').Replace('_', ' ').Trim(); return t is "" or "auto" ? Tr(t == "" ? "Copie" : "Automatique") : char.ToUpper(t[0]) + t[1..]; }
    static DateTime Moment(DirectoryInfo d) { int i = Coupe(d.Name); return i > 0 ? DateTime.ParseExact(d.Name[i..], "yyyy-MM-dd_HH'h'mm", null) : d.CreationTime; }

    static void Copier(string de, string vers)
    {
        Directory.CreateDirectory(vers);
        foreach (var f in Directory.EnumerateFiles(de, "*", SearchOption.AllDirectories))
        {
            string c = Path.Combine(vers, Path.GetRelativePath(de, f)); Directory.CreateDirectory(Path.GetDirectoryName(c)!); File.Copy(f, c, true);
            if (new FileInfo(c).Length != new FileInfo(f).Length) throw new IOException(Trf($"Copie incomplète : {Path.GetFileName(f)}"));
        }
    }

    public Copie Creer(string nom)
    {
        if (!JeuPresent) throw new IOException(Tr("Sauvegarde du jeu introuvable."));
        string propre = string.Join('-', string.Concat(nom.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? ' ' : c)).Split([' ', '-', '.'], StringSplitOptions.RemoveEmptyEntries)); if (propre == "") propre = Tr("copie");
        string b = Path.Combine(dossier, $"{propre}_{DateTime.Now:yyyy-MM-dd_HH'h'mm}"), d = b; for (int i = 2; Directory.Exists(d); i++) d = Path.Combine(dossier, $"{propre}-{i}_{DateTime.Now:yyyy-MM-dd_HH'h'mm}");
        try { Copier(source, d); } catch { if (Directory.Exists(d)) Directory.Delete(d, true); throw; }
        return Lister().First(c => c.Chemin == d);
    }

    /// <summary>Copie faite d'office au premier lancement de la journée. Les dix dernières sont gardées.</summary>
    public bool Quotidienne()
    {
        if (!JeuPresent) return false;
        var faites = Lister().Where(c => Path.GetFileName(c.Chemin).StartsWith("auto_")).ToList(); if (faites.Count > 0 && faites[0].Date.Date == DateTime.Today) return false;
        Creer("auto"); foreach (var c in faites.Skip(9)) Jeter(c); return true;
    }

    /// <summary>Remet une copie en place. L'état actuel est d'abord mis de côté, et rendu si quelque chose échoue.</summary>
    public void Restaurer(Copie c)
    {
        if (source == DossierDuJeu && JeuOuvert) throw new IOException(Tr("Ferme le jeu avant de restaurer une copie."));
        if (!Directory.Exists(c.Chemin)) throw new IOException(Tr("Cette copie n'existe plus."));
        if (JeuPresent) Creer(Tr("avant restauration"));
        string neuf = source + ".trainer-neuf", vieux = source + ".trainer-ancien";
        if (Directory.Exists(neuf)) Directory.Delete(neuf, true);
        if (Directory.Exists(vieux)) throw new IOException(Trf($"Une restauration précédente a été interrompue : vérifie le dossier {vieux}."));
        try { Copier(c.Chemin, neuf); if (Directory.Exists(source)) Directory.Move(source, vieux); Directory.Move(neuf, source); }
        catch
        {
            if (Directory.Exists(vieux) && !Directory.Exists(source)) Directory.Move(vieux, source);
            if (Directory.Exists(neuf)) Directory.Delete(neuf, true); throw;
        }
        if (Directory.Exists(vieux)) Directory.Delete(vieux, true);
    }

    /// <summary>Envoie une copie à la corbeille.</summary>
    public void Jeter(Copie c) => Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(c.Chemin, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
}
