using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using DungeonsTrainer.Moteur;

namespace DungeonsTrainer.Interface;

public partial class Fenetre : Window
{
    readonly EtatApp _e = EtatApp.Instance; readonly Dictionary<string, FrameworkElement> _pages = []; readonly PageRecherche _resultats = new();
    Raccourcis? _raccourcis; readonly Surimpression? _dessus; readonly Radar? _radar; readonly Boussole? _boussole; readonly bool _essai;

    public Fenetre(bool essai = false)
    {
        _essai = essai; Language = System.Windows.Markup.XmlLanguage.GetLanguage(System.Globalization.CultureInfo.CurrentCulture.IetfLanguageTag); InitializeComponent();
        NavTexture.Background = Ardoise.Creer("#09FFFFFF", "#30000000", 7); FondTexture.Background = Ardoise.Creer("#05FFFFFF", "#16000000", 21, 12);
        Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/Ressources/icone.ico"));
        Width = Math.Min(_e.Preferences.Largeur, SystemParameters.WorkArea.Width); Height = Math.Min(_e.Preferences.Hauteur, SystemParameters.WorkArea.Height);
        foreach (var poignee in new FrameworkElement[] { Tete, Logo, Boutons }) poignee.MouseLeftButtonDown += Saisir;
        _e.PropertyChanged += Suivre; _e.Message += Bulle; Afficher(); Astuces();
        if (!essai) { _dessus = new Surimpression(); _radar = new Radar(); _boussole = new Boussole(); }
        PreviewKeyDown += Touche;
    }

    protected override void OnSourceInitialized(EventArgs a)
    {
        base.OnSourceInitialized(a); var s = (HwndSource)PresentationSource.FromVisual(this)!; int rond = 2, sombre = 1; Natif.DwmSetWindowAttribute(s.Handle, 33, ref rond, 4); Natif.DwmSetWindowAttribute(s.Handle, 20, ref sombre, 4);
        if (_essai) return;
        if (_e.Preferences.Coin is [int x, int y] && Natif.MonitorFromPoint((uint)(x + 300) | (long)(y + 30) << 32, 0) != 0) Natif.SetWindowPos(s.Handle, 0, x, y, 0, 0, 0x15);
        _raccourcis = new Raccourcis(s); _raccourcis.Fenetre += MontrerOuCacher; _raccourcis.Carte += MontrerCarte;
    }
    public Raccourcis? Touches => _raccourcis;

    void Astuces() => Astuce.Text = _e.Preferences.ToucheFenetre == "" ? "" : Trf($"{LigneTouche.Lisible(_e.Preferences.ToucheFenetre)} montre ou cache le trainer pendant que tu joues.");

    void Suivre(object? s, PropertyChangedEventArgs e) { if (e.PropertyName is nameof(EtatApp.Page) or nameof(EtatApp.Recherche)) Dispatcher.Invoke(Afficher); else if (e.PropertyName == nameof(EtatApp.Preferences)) Astuces(); }

    void Afficher()
    {
        if (_e.Recherche.Trim() is { Length: > 0 } r) { Liaison.Visibility = Visibility.Visible; Titre.Texte = Tr("Recherche"); int n = _resultats.Chercher(r); SousTitre.Text = n switch { 0 => Tr("Aucun mod ne correspond. Essaie un autre mot, comme « vie » ou « caméra »."), 1 => Tr("1 mod trouvé."), _ => Trf($"{n} mods trouvés.") }; Poser(_resultats); return; }
        var p = _e.Page; Titre.Texte = p.Titre; SousTitre.Text = p.Aide; bool carte = p.Nom == "Carte"; Liaison.Visibility = carte ? Visibility.Collapsed : Visibility.Visible; if (!carte) PleinCadre = false;
        if (!_pages.TryGetValue(p.Nom, out var v)) _pages[p.Nom] = v = Creer(p.Nom);
        Poser(v);
    }

    void Poser(FrameworkElement v)
    {
        if (ReferenceEquals(Contenu.Content, v)) return;
        Contenu.Content = v; if (_essai || !SystemParameters.ClientAreaAnimation) return;
        var t = new TranslateTransform(0, 10); v.RenderTransform = t; var d = TimeSpan.FromMilliseconds(170);
        t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, d) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }); v.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, d));
    }

    FrameworkElement Creer(string nom) => nom switch
    {
        "Accueil" => new PageAccueil(), "Carte" => new PageCarte(this), "Objets" => new PageObjets(), "Ennemis" => new PageMods(nom, new PanneauInvocation()), "Voyage" => new PageVoyage(), "Sauvegardes" => new PageSauvegardes(), "Labo" => new PageLabo(), "Réglages" => new PageReglages(this), _ => new PageMods(nom)
    };

    PageCarte? Carte => Contenu.Content as PageCarte;
    bool _plein; /// <summary>La carte prend toute la fenêtre : menu, titre et barre rapide s'effacent.</summary>
    public bool PleinCadre
    {
        get => _plein;
        set
        {
            if (_plein == value) return; _plein = value; ColonneNav.Width = new GridLength(value ? 0 : 212); foreach (var x in new UIElement[] { Nav, NavTexture, NavTrait, Menu, Tete, BarreRapide }) x.Visibility = value ? Visibility.Collapsed : Visibility.Visible;
            Poignee.Visibility = value ? Visibility.Visible : Visibility.Collapsed; Boutons.Background = value ? new SolidColorBrush(Color.FromArgb(0xE6, 0x15, 0x17, 0x1C)) : Brushes.Transparent; foreach (var c in _pages.Values.OfType<PageCarte>()) c.Encadrer(value);
        }
    }

    // ---------------------------------------------------------------- messages
    void Bulle(string titre, string detail, bool bon)
    {
        _dessus?.Montrer(titre, detail, bon); if (!IsVisible || WindowState == WindowState.Minimized) return;
        var b = Surimpression.Creer(titre, detail, bon); b.Margin = new Thickness(0, 6, 0, 0); Bulles.Items.Add(b); while (Bulles.Items.Count > 3) Bulles.Items.RemoveAt(0);
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(bon ? 2.4 : 4.5) }; t.Tick += (_, _) => { t.Stop(); Bulles.Items.Remove(b); }; t.Start();
    }

    // ---------------------------------------------------------------- fenêtre
    void Saisir(object s, MouseButtonEventArgs e) { if (e.OriginalSource is TextBox) return; if (e.ClickCount == 2) Agrandir(s, e); else if (e.ButtonState == MouseButtonState.Pressed) DragMove(); }
    void Reduire(object s, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    void Agrandir(object s, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    void Fermer(object s, RoutedEventArgs e) => Close();
    void ViderRecherche(object s, RoutedEventArgs e) { _e.Recherche = ""; Recherche.Focus(); }
    void RetirerDeLaBarre(object s, MouseButtonEventArgs e) { if ((s as FrameworkElement)?.DataContext is Emplacement { Mod: { } m }) _e.Epingler(m); }

    void Touche(object s, KeyEventArgs e)
    {
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control && Carte is { } c) { c.Focaliser(); e.Handled = true; }
        else if (e.Key == Key.Escape && Carte?.Echap() == true) e.Handled = true;
        else if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) { Recherche.Focus(); Recherche.SelectAll(); e.Handled = true; }
        else if (e.Key == Key.Escape && _e.Recherche != "") { _e.Recherche = ""; e.Handled = true; }
    }

    /// <summary>Fait passer le trainer par-dessus le jeu, ou rend la main au jeu.</summary>
    void MontrerOuCacher()
    {
        var h = new WindowInteropHelper(this).Handle;
        if (Natif.GetForegroundWindow() == h) { Topmost = false; WindowState = WindowState.Minimized; if (_e.Machine.FenetreDuJeu is var j and not 0) Natif.SetForegroundWindow(j); return; }
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Topmost = true; Show(); Activate(); Natif.SetForegroundWindow(h); Topmost = false;
    }

    /// <summary>Ouvre la carte par-dessus le jeu. La même touche rend ensuite la main au jeu.</summary>
    void MontrerCarte()
    {
        bool devant = Natif.GetForegroundWindow() == new WindowInteropHelper(this).Handle; if (devant && _e is { Page.Nom: "Carte", Recherche: "" }) { MontrerOuCacher(); return; }
        _e.Recherche = ""; Commandes.Aller.Execute("Carte"); if (!devant) MontrerOuCacher();
    }

    protected override void OnStateChanged(EventArgs e) { base.OnStateChanged(e); if (Content is Grid g) g.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0); }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e); if (_essai) return;
        if (WindowState == WindowState.Normal) { _e.Preferences.Largeur = Width; _e.Preferences.Hauteur = Height; if (Natif.GetWindowRect(new WindowInteropHelper(this).Handle, out var r)) _e.Preferences.Coin = [r.G, r.H]; }
        if (_pages.ContainsKey("Carte")) Atlas.Instance.Garder(); _e.Garder(); Hide(); _dessus?.Close(); _radar?.Close(); _boussole?.Close();
    }
}
