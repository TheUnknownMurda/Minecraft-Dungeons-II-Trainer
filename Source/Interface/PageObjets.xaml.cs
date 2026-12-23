using System.Windows;
using System.Windows.Controls;
using DungeonsTrainer.Mods;
using DungeonsTrainer.Moteur;

namespace DungeonsTrainer.Interface;

/// <summary>Ligne de la liste : un objet du catalogue, ou un objet possédé.</summary>
public sealed record LigneObjet(string Titre, string Type, string Droite, bool Unique, string Etiquette, ObjetPossede? Possede)
{
    public string Icone => Aides.IconeObjet(Type);
}

public partial class PageObjets : Grid
{
    static readonly (string Nom, string Tag)[] Raretes = [("Commun", "SW.Rarity.Common"), ("Rare", "SW.Rarity.Rare"), ("Unique", "SW.Rarity.Unique"), ("Spécial", "SW.Rarity.Special")];
    static readonly string[] Armures = ["Casque", "Plastron", "Jambières", "Bottes"], Filtres = ["Tout", "Mêlée", "À distance", "Armures", "Artefacts", "Talismans", "Enchantements"];
    readonly Reglage _puissance = new() { Id = "puissance", Nom = "Puissance", Min = 1, Max = 750, Pas = 1, Repos = 1, Format = v => v.ToString("0"), Appliquer = (_, _) => { } };
    List<ObjetJeu> _catalogue = []; List<LigneObjet> _lignes = []; Dictionary<string, ObjetJeu> _connus = [];

    bool Sac => ModeSac.IsChecked == true;

    public PageObjets()
    {
        InitializeComponent(); Puissance.Cible = _puissance; PuissanceTexte.Text = "1"; _puissance.PropertyChanged += (_, _) => PuissanceTexte.Text = _puissance.Affichage;
        Rarete.ItemsSource = Raretes.Select(r => Tr(r.Nom)); Rarete.SelectedIndex = 0; Types.ItemsSource = Filtres.Select(Tr); Types.SelectedIndex = 0;
        Contenu.Objets.Suivre(this, Attente, "les objets", l => { _catalogue = l; _connus = l.ToDictionary(o => o.Etiquette); Remplir(); });
        IsVisibleChanged += (_, _) => { if (IsVisible && Sac && _catalogue.Count > 0) Remplir(); };
    }

    void Changer(object s, RoutedEventArgs e) { if (Uniques == null) return; Gauche.Header = Sac ? Tr("Inventaire") : Tr("Catalogue"); Uniques.Visibility = Sac ? Visibility.Collapsed : Visibility.Visible; if (_catalogue.Count > 0) Remplir(); }

    static string NomRarete(string t) => Raretes.FirstOrDefault(r => r.Tag == t).Nom is { } n ? Tr(n).ToLower() : "";
    static string NomType(string t) => Tr(t).ToLower();

    async void Remplir()
    {
        if (!Sac) { _lignes = _catalogue.Select(o => new LigneObjet(o.Titre, o.Type, o.Detail == "" ? NomType(o.Type) : $"{NomType(o.Type)}, {o.Detail}", o.Unique, o.Etiquette, null)).ToList(); Filtrer(this, null!); return; }
        try
        {
            var (sac, titres) = await EtatApp.Instance.Machine.Demander(j => { var i = j.Inventaire(); return (i, j.Titres(i.Select(o => o.Etiquette).ToList())); });
            _lignes = sac.Select((o, i) =>
            {
                var c = _connus.GetValueOrDefault(o.Etiquette); string type = c?.Type ?? (o.Etiquette.Contains(".Artifact.") ? "Artefact" : o.Etiquette.Contains(".Talisman.") ? "Talisman" : "Enchantement");
                string droite = string.Join(" · ", new[] { o.Emplacement != "" ? Tr("équipé") : "", NomRarete(o.Rarete), o.Puissance > 0 ? Trf($"puissance {o.Puissance:0}") : "" }.Where(x => x != ""));
                return new LigneObjet(titres[i].Length > 1 ? titres[i] : Catalogue.Lisible(o.Etiquette.Replace("SW.Item.", "")), type, droite == "" ? NomType(type) : droite, c?.Unique ?? false, o.Etiquette, o);
            }).OrderByDescending(l => l.Possede!.Emplacement != "").ThenBy(l => l.Titre, StringComparer.CurrentCulture).ToList();
            Attente.Visibility = _lignes.Count == 0 ? Visibility.Visible : Visibility.Collapsed; Attente.Text = Tr("Ton inventaire est vide."); Filtrer(this, null!);
        }
        catch (Exception x) { Attente.Text = x.Message; Attente.Visibility = Visibility.Visible; }
    }

    void Filtrer(object s, RoutedEventArgs e)
    {
        if (Liste == null) return; string t = Filtres[Math.Max(0, Types.SelectedIndex)]; var garde = Liste.SelectedItem as LigneObjet;
        var l = _lignes.Where(o => (t == "Tout" || (t == "Armures" ? Armures.Contains(o.Type) : o.Type == t || o.Type + "s" == t)) && (Sac || Uniques.IsChecked != true || o.Unique) && Aides.Contient(o.Titre + " " + o.Droite + " " + o.Etiquette, Filtre.Text)).ToList();
        Liste.ItemsSource = l; Liste.SelectedItem = garde == null ? null : l.FirstOrDefault(o => garde.Possede == null ? o.Etiquette == garde.Etiquette : o.Possede?.Identifiant == garde.Possede.Identifiant);
    }

    LigneObjet? Choix => Liste.SelectedItem as LigneObjet;
    void Choisir(object s, SelectionChangedEventArgs e)
    {
        var o = Choix; Fiche.Visibility = o == null ? Visibility.Collapsed : Visibility.Visible; Vide.Visibility = o == null ? Visibility.Visible : Visibility.Collapsed; if (o == null) return;
        Image.Nom = o.Icone; Titre.Text = o.Titre; Titre.Foreground = o.Unique ? Teintes.Ambre : Teintes.Texte; Detail.Text = char.ToUpper(o.Droite[0]) + o.Droite[1..] + (o.Unique ? Tr(", unique") : "");
        Creation.Visibility = o.Possede == null ? Visibility.Visible : Visibility.Collapsed; Modification.Visibility = o.Possede == null ? Visibility.Collapsed : Visibility.Visible;
        Puissance.IsEnabled = o.Possede is not { Puissance: < 0 }; Puissance.Opacity = Puissance.IsEnabled ? 1 : 0.4;
        if (o.Possede is { } p) { _puissance.Valeur = p.Puissance; Rarete.SelectedIndex = Math.Max(0, Array.FindIndex(Raretes, r => r.Tag == p.Rarete)); BoutonPorter.IsEnabled = BoutonRecycler.IsEnabled = p.Emplacement == ""; }
        else { Rarete.SelectedIndex = o.Unique ? 2 : Rarete.SelectedIndex == 2 ? 0 : Rarete.SelectedIndex; BoutonEquiper.IsEnabled = o.Type != "Enchantement"; }
    }

    /// <summary>Puissance que le jeu attend à l'endroit où se trouve le joueur.</summary>
    async void Conseiller(object s, RoutedEventArgs e)
    {
        if (!EtatApp.Instance.Pret()) return;
        try { _puissance.Valeur = await EtatApp.Instance.Machine.Demander(j => j.PuissanceConseillee()); } catch (Exception x) { EtatApp.Instance.Dire(Tr("Puissance"), x.Message, false); }
    }

    void Ajouter(object s, RoutedEventArgs e) => Creer(false);
    void AjouterEquiper(object s, RoutedEventArgs e) => Creer(true);
    void Creer(bool equiper)
    {
        if (Choix is not { } o) return; float p = (float)_puissance.Valeur; string r = Raretes[Math.Max(0, Rarete.SelectedIndex)].Tag;
        EtatApp.Instance.Faire(o.Titre, j => { j.Ajouter(o.Etiquette, p, r, equiper); return equiper ? Tr("Ajouté et équipé") : Tr("Ajouté à ton inventaire"); });
    }

    void Agir(string resultat, Action<Jeu, ObjetPossede> f)
    {
        if (Choix is not { Possede: { } p } o) return;
        EtatApp.Instance.Faire(o.Titre, j => { f(j, p); return resultat; }, async () => { await Task.Delay(250); Remplir(); });
    }
    void Modifier(object s, RoutedEventArgs e)
    {
        float v = (float)_puissance.Valeur; string r = Raretes[Math.Max(0, Rarete.SelectedIndex)].Tag;
        Agir(Tr("Objet modifié"), (j, p) => { if (r != p.Rarete) j.ChangerRarete(p.Identifiant, r); if (p.Puissance > 0 && v != p.Puissance) j.ChangerPuissance(p, v); });
    }
    void Porter(object s, RoutedEventArgs e) => Agir(Tr("Équipé"), (j, p) => j.Equiper(p.Identifiant));
    void Recycler(object s, RoutedEventArgs e) { if (Aides.Confirme(BoutonRecycler)) Agir(Tr("Recyclé contre des émeraudes"), (j, p) => j.Recycler(p.Identifiant)); }
}
