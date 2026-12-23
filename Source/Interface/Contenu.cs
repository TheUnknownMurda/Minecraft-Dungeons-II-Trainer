using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using DungeonsTrainer.Moteur;

namespace DungeonsTrainer.Interface;

/// <summary>Contenu du jeu chargé une fois par session, à la première page qui en a besoin.</summary>
public sealed class Contenu<T>(Func<Jeu, List<T>> lire)
{
    Task<List<T>>? _tache; int _session = -1;
    public Task<List<T>> Charger()
    {
        var m = EtatApp.Instance.Machine; if (_session != m.Session || _tache is { IsFaulted: true }) { _session = m.Session; _tache = m.Demander(lire); }
        return _tache!;
    }

    /// <summary>Remplit une page dès que le jeu est relié et qu'elle est visible, et à nouveau si le jeu a redémarré.</summary>
    public void Suivre(FrameworkElement page, TextBlock attente, string quoi, Action<List<T>> remplir)
    {
        var e = EtatApp.Instance; int faite = -1; bool encours = false;
        async void Essayer()
        {
            if (!page.IsVisible || encours) return;
            if (!e.Relie) { if (faite < 0) { attente.Text = Trf($"Entre dans le jeu pour voir {Tr(quoi)}."); attente.Visibility = Visibility.Visible; } return; }
            int s = e.Machine.Session; if (faite == s) return;
            encours = true; attente.Text = Tr("Lecture du jeu…"); attente.Visibility = Visibility.Visible;
            try { remplir(await Charger()); faite = s; attente.Visibility = Visibility.Collapsed; }
            catch (JeuOccupe) { attente.Text = Tr("Le jeu est en pause : la liste arrivera à la reprise."); await Task.Delay(1500); encours = false; Essayer(); }
            catch (Exception x) { attente.Text = x.Message; }
            finally { encours = false; }
        }
        page.IsVisibleChanged += (_, _) => Essayer(); PropertyChangedEventManager.AddHandler(e, (_, a) => { if (a.PropertyName is nameof(EtatApp.Relie)) Essayer(); }, "");
        page.Loaded += (_, _) => Essayer(); Essayer();
    }
}

public static class Contenu
{
    public static readonly Contenu<ObjetJeu> Objets = new(Catalogue.Objets);
    public static readonly Contenu<Monstre> Monstres = new(Catalogue.Monstres);
    public static readonly Contenu<Station> Stations = new(Catalogue.Stations);
    public static readonly Contenu<Lieu> Lieux = new(Catalogue.Lieux);
}
