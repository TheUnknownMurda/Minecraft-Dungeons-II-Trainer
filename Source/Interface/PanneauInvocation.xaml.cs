using System.Windows;
using System.Windows.Controls;
using DungeonsTrainer.Mods;
using DungeonsTrainer.Moteur;

namespace DungeonsTrainer.Interface;

public partial class PanneauInvocation : Panneau
{
    readonly Reglage _combien = new() { Id = "combien", Nom = "Combien", Min = 1, Max = 20, Pas = 1, Repos = 1, Format = v => v.ToString("0"), Appliquer = (_, _) => { } };
    static readonly string[] Filtres = ["Tous", "Ennemis", "Costauds", "Corrompus", "Boss et élites", "Habitants", "Animaux et décors"];
    List<Monstre> _tous = [];

    public PanneauInvocation()
    {
        InitializeComponent(); Combien.Cible = _combien; Nombre.Text = "1"; _combien.PropertyChanged += (_, _) => Nombre.Text = _combien.Affichage;
        Familles.ItemsSource = Filtres.Select(Tr); Familles.SelectedIndex = 0;
        Contenu.Monstres.Suivre(this, Attente, "les créatures", l => { _tous = l; Filtrer(this, null!); });
    }

    void Filtrer(object s, RoutedEventArgs e)
    {
        if (Liste == null) return; string f = Filtres[Math.Max(0, Familles.SelectedIndex)]; var garde = Liste.SelectedItem;
        Liste.ItemsSource = _tous.Where(m => (f == "Tous" || m.Famille == f) && Aides.Contient(m.Titre + " " + m.Etiquette, Filtre.Text)).ToList(); Liste.SelectedItem = garde;
        Liste.Visibility = _tous.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }
    void Choisir(object s, SelectionChangedEventArgs e) => Bouton.IsEnabled = Liste.SelectedItem != null;
    void Invoquer(object s, RoutedEventArgs e)
    {
        if (Liste.SelectedItem is not Monstre m) return; int n = (int)_combien.Valeur;
        EtatApp.Instance.Faire(m.Titre, j => { int k = j.Invoquer(m, n, 450); return k == 0 ? Tr("Pas de place ici") : k == 1 ? Tr("1 créature apparue") : Trf($"{k} créatures apparues"); });
    }
}
