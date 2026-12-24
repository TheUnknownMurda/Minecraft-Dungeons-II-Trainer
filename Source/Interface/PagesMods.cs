using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DungeonsTrainer.Mods;

namespace DungeonsTrainer.Interface;

static class Aides
{
    static readonly Dictionary<string, string> Notes = new()
    {
        ["Effets permanents"] = "Des effets du jeu, normalement temporaires.", ["Ressources"] = "Ces quantités restent dans ta sauvegarde.", ["Performances"] = "Rendus à leur valeur d'origine quand tu les éteins."
    };
    public static Panneau Panneau(string titre, IEnumerable<Mod> mods) => new() { Header = Tr(titre), Note = Notes.TryGetValue(titre, out var n) ? Tr(n) : "", Content = new ItemsControl { ItemsSource = mods.ToList(), Focusable = false } };

    /// <summary>Minuscules sans accents, pour chercher sans se soucier de l'orthographe.</summary>
    public static string Simple(string s)
    {
        var r = new StringBuilder(s.Length); foreach (char c in s.Normalize(NormalizationForm.FormD)) if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) r.Append(char.ToLowerInvariant(c));
        return r.ToString().Replace("œ", "oe");
    }
    public static bool Contient(string texte, string recherche) { string t = Simple(texte); return Simple(recherche).Split(' ', StringSplitOptions.RemoveEmptyEntries).All(t.Contains); }

    /// <summary>Oublie une confirmation en attente.</summary>
    public static void Renoncer(Button b) { if (b.Tag is DispatcherTimer t) { t.Stop(); b.Content = t.Tag; b.Tag = null; } }

    /// <summary>Premier clic : demande confirmation. Second clic dans les trois secondes : agit.</summary>
    public static bool Confirme(Button b)
    {
        if (b.Tag is DispatcherTimer t) { t.Stop(); b.Content = t.Tag; b.Tag = null; return true; }
        t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3), Tag = b.Content }; b.Content = Tr("Confirmer ?"); b.Tag = t;
        t.Tick += (_, _) => { t.Stop(); if (b.Tag == t) { b.Content = t.Tag; b.Tag = null; } }; t.Start(); return false;
    }

    public static string IconeObjet(string type) => type switch { "Mêlée" => "epee", "À distance" => "arc", "Casque" => "casque", "Plastron" => "armure", "Jambières" => "jambieres", "Bottes" => "botte", "Artefact" => "artefact", "Talisman" => "talisman", _ => "livre" };
}

/// <summary>Page de mods : un panneau par groupe, plus d'éventuels panneaux propres à la page.</summary>
public sealed class PageMods : ScrollViewer
{
    public PageMods(string section, params UIElement[] suite)
    {
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto; Focusable = false; var c = new Colonnes { Margin = new Thickness(24, 0, 18, 22) };
        foreach (var g in EtatApp.Instance.Liste.Tous.Where(m => m.Section == section).GroupBy(m => m.Groupe)) c.Children.Add(Aides.Panneau(g.Key, g));
        foreach (var u in suite) c.Children.Add(u);
        Content = c;
    }
}

public sealed class PageRecherche : ScrollViewer
{
    public PageRecherche() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto; Focusable = false; }
    public int Chercher(string texte)
    {
        var l = EtatApp.Instance.Liste.Tous.Where(m => m is not Laboratoire && Aides.Contient($"{m.Nom} {m.Aide} {m.Mots} {Tr(m.Section)} {Tr(m.Groupe)}", texte)).ToList();
        var c = new Colonnes { Margin = new Thickness(24, 0, 18, 22) }; foreach (var g in l.GroupBy(m => m.Section)) c.Children.Add(Aides.Panneau(g.Key, g));
        Content = c; return l.Count;
    }
}
