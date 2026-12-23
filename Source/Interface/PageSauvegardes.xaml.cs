using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using DungeonsTrainer.Fichiers;

namespace DungeonsTrainer.Interface;

public partial class PageSauvegardes : ScrollViewer
{
    static readonly Sauvegardes _s = new(Sauvegardes.DossierDuJeu, Path.Combine(Preferences.Dossier, "Backups"));
    /// <summary>Copie du jour, sans jamais gêner le lancement.</summary>
    public static Task CopieDuJour() => Task.Run(() => { try { _s.Quotidienne(); } catch (Exception e) { EtatApp.EnUi(() => EtatApp.Instance.Dire(Tr("Copie du jour"), e.Message, false)); } });
    public PageSauvegardes() { InitializeComponent(); IsVisibleChanged += (_, _) => { if (IsVisible) Lister(); }; Lister(); }

    void Lister() { var l = _s.Lister(); Liste.ItemsSource = l; Vide.Visibility = l.Count == 0 ? Visibility.Visible : Visibility.Collapsed; }

    async void Agir(string titre, string resultat, Action f)
    {
        try { await Task.Run(f); EtatApp.Instance.Dire(titre, resultat); } catch (Exception e) { EtatApp.Instance.Dire(titre, e.Message, false); }
        Lister();
    }
    void Creer(object s, RoutedEventArgs e) { string n = Nom.Text; Nom.Text = ""; Agir(Tr("Copie de sécurité"), Tr("Copie créée"), () => _s.Creer(n)); }
    static Copie? De(object s) => (s as FrameworkElement)?.DataContext as Copie;
    void Restaurer(object s, RoutedEventArgs e)
    {
        if (De(s) is not { } c) return; if (Sauvegardes.JeuOuvert) { EtatApp.Instance.Dire(Tr("Restaurer"), Tr("Ferme d'abord le jeu."), false); return; }
        if (Aides.Confirme((Button)s)) Agir(c.Nom, Tr("Sauvegarde restaurée"), () => _s.Restaurer(c));
    }
    void Jeter(object s, RoutedEventArgs e) { if (De(s) is { } c && Aides.Confirme((Button)s)) Agir(c.Nom, Tr("Envoyée à la corbeille"), () => _s.Jeter(c)); }
    void Ouvrir(object s, RoutedEventArgs e) { Directory.CreateDirectory(_s.Dossier); Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_s.Dossier}\"")); }
}
