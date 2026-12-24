using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DungeonsTrainer.Moteur;

namespace DungeonsTrainer.Interface;

public partial class PageVoyage : DockPanel
{
    readonly EtatApp _e = EtatApp.Instance; List<(string Region, string Titre, Vec3 Pos)> _stations = [], _lieux = [];

    public PageVoyage()
    {
        InitializeComponent(); Modes.ItemsSource = new[] { "Stations", "Donjons et lieux", "Mes repères" }.Select(Tr); Modes.SelectedIndex = 0; Retour.SetBinding(IsEnabledProperty, new System.Windows.Data.Binding(nameof(Trajets.PeutRevenir)) { Source = _e.Trajets });
        IsVisibleChanged += (_, _) => { if (IsVisible) ListeReperes.ItemsSource = _e.Preferences.Reperes.ToList(); };                                           // la carte a pu en ajouter
        Contenu.Stations.Suivre(this, Attente, "les destinations", l => { _stations = l.Select(s => (s.RegionTitre, s.Titre, s.Position)).ToList(); Afficher(this, null!); });
        Contenu.Lieux.Suivre(this, Attente, "les destinations", l => { _lieux = l.Select(s => (s.Region, s.Titre, s.Position)).ToList(); Afficher(this, null!); });
    }

    void Afficher(object s, RoutedEventArgs e)
    {
        if (Regions == null) return; bool reperes = Modes.SelectedIndex == 2; Reperes.Visibility = reperes ? Visibility.Visible : Visibility.Collapsed; Regions.Children.Clear(); if (reperes) return;
        foreach (var g in (Modes.SelectedIndex == 0 ? _stations : _lieux).Where(x => Aides.Contient(x.Titre + " " + x.Region, Filtre.Text)).GroupBy(x => x.Region))
        {
            var w = new WrapPanel { Margin = new Thickness(18, 2, 10, 2) };
            foreach (var x in g) { var b = new Button { Content = x.Titre, Margin = new Thickness(0, 0, 8, 8), FontSize = 13, Padding = new Thickness(12, 6, 12, 8) }; b.Click += (_, _) => Aller(x.Titre, x.Pos); w.Children.Add(b); }
            Regions.Children.Add(new Panneau { Header = g.Key, Content = w });
        }
    }

    void Aller(string titre, Vec3 v) => _e.Trajets.Aller(titre, v);
    void Revenir(object s, RoutedEventArgs e) => _e.Trajets.Revenir();

    void ToucheRepere(object s, KeyEventArgs e) { if (e.Key == Key.Enter) Enregistrer(s, e); }
    async void Enregistrer(object s, RoutedEventArgs e)
    {
        if (!_e.Pret()) return;
        try
        {
            var v = await _e.Machine.Demander(j => j.Position()); string n = NomRepere.Text.Trim(); if (n == "") n = Trf($"Repère {_e.Preferences.Reperes.Count + 1}");
            _e.Preferences.Reperes.Add(new Repere { Nom = n, X = v.X, Y = v.Y, Z = v.Z }); NomRepere.Text = ""; Garder(); _e.Dire(n, Tr("Position enregistrée"));
        }
        catch (Exception x) { _e.Dire(Tr("Repère"), x.Message, false); }
    }
    void Garder() { ListeReperes.ItemsSource = _e.Preferences.Reperes.ToList(); _e.Preferences.Ecrire(); }
    static Repere? De(object s) => (s as FrameworkElement)?.DataContext as Repere;
    void AllerRepere(object s, RoutedEventArgs e) { if (De(s) is { } r) _e.Trajets.Aller(r.Nom, new(r.X, r.Y, r.Z)); }
    void Supprimer(object s, RoutedEventArgs e) { if (De(s) is { } r && Aides.Confirme((Button)s)) { _e.Preferences.Reperes.Remove(r); Garder(); } }
}
