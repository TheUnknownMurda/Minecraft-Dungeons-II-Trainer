using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using DungeonsTrainer.Mods;
using DungeonsTrainer.Moteur;

namespace DungeonsTrainer.Interface;

public partial class PageLabo : Grid
{
    readonly EtatApp _e = EtatApp.Instance; readonly DispatcherTimer _t; Dictionary<string, Valeur> _valeurs = []; bool _lit;

    public PageLabo()
    {
        InitializeComponent(); Attente.Text = Tr("Entre dans le jeu pour voir les valeurs.");
        _t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) }; _t.Tick += (_, _) => Lire(); IsVisibleChanged += (_, _) => { if (IsVisible) { _t.Start(); Lire(); } else _t.Stop(); };
        _e.Liste.Labo.Change += _ => EtatApp.EnUi(() => { foreach (var v in _valeurs.Values) v.Bloque = _e.Liste.Labo.EstBloque(v.Id); });
    }

    async void Lire()
    {
        if (_lit || !_e.Relie) return; _lit = true;
        try
        {
            var d = await _e.Machine.Demander(j => j.NomsAttributs.ToDictionary(n => n, n => j.Lire(n).Actuel));
            if (_valeurs.Count == 0) { _valeurs = d.Keys.ToDictionary(n => n, n => new Valeur(n, Laboratoire.Titre(n)) { Bloque = _e.Liste.Labo.EstBloque(n) }); Attente.Visibility = Visibility.Collapsed; Filtrer(this, null!); }
            foreach (var (n, v) in d) if (_valeurs.TryGetValue(n, out var x)) x.Actuel = v;
        }
        catch { }
        finally { _lit = false; }
    }

    void Filtrer(object s, RoutedEventArgs e)
    {
        if (Liste == null) return; bool cherche = Filtre.Text.Trim() != "";
        Liste.ItemsSource = _valeurs.Values.Where(v => (cherche || Toutes.IsChecked == true || Laboratoire.Connue(v.Id) || v.Bloque) && Aides.Contient(v.Titre + " " + v.Id, Filtre.Text)).OrderByDescending(v => Laboratoire.Connue(v.Id)).ThenBy(v => v.Titre, StringComparer.CurrentCulture).ToList();
    }

    static float? Nombre(string t) => float.TryParse(t.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out float f) && float.IsFinite(f) ? f : null;

    void Valider(object s, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || (s as FrameworkElement)?.DataContext is not Valeur v) return; e.Handled = true;
        if (Nombre(v.Saisie) is not { } f) { _e.Dire(v.Titre, Tr("Écris un nombre."), false); return; }
        if (_e.Liste.Labo.EstBloque(v.Id)) { _e.Liste.Labo.Bloquer(v.Id, f); v.Saisie = ""; return; }
        _e.Faire(v.Titre, j => { j.Ecrire(v.Id, f); return Trf($"Nouvelle valeur : {f:0.###}"); }, () => v.Saisie = "");
    }

    void Bloquer(object s, RoutedEventArgs e)
    {
        if ((s as FrameworkElement)?.DataContext is not Valeur v || !_e.Pret(_e.Liste.Labo) || !_e.Pret()) return;
        if (v.Bloque) _e.Liste.Labo.Liberer(v.Id); else { _e.Liste.Labo.Bloquer(v.Id, Nombre(v.Saisie) ?? v.Actuel); v.Saisie = ""; }
    }
}
