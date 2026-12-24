using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DungeonsTrainer.Mods;

namespace DungeonsTrainer.Interface;

/// <summary>Une touche modifiable.</summary>
public sealed class LigneTouche(string nom, string icone, Func<string> lire, Action<string> ecrire) : Observable
{
    public string Nom => nom; public string Icone => icone; public string Touche { get => lire(); set { ecrire(value); Signaler(nameof(Affichage)); } }
    bool _capture; public bool Capture { get => _capture; set { _capture = value; Signaler(nameof(Affichage)); } }
    public string Affichage => _capture ? Tr("Appuie sur une touche") : lire() == "" ? Tr("Aucune") : Lisible(lire());
    public static string Lisible(string t) => t switch { "" => "–", "PageUp" or "Prior" => Tr("Page haut"), "Next" or "PageDown" => Tr("Page bas"), "Home" => Tr("Début"), "End" => Tr("Fin"), "Insert" => Tr("Inser"), _ => t.StartsWith("NumPad") ? Trf($"Pavé {t[6..]}") : t.Length == 2 && t[0] == 'D' && char.IsDigit(t[1]) ? t[1..] : t };
}

public partial class PageReglages : ScrollViewer
{
    readonly EtatApp _e = EtatApp.Instance; readonly Fenetre _f; List<LigneTouche> _touches = []; LigneTouche? _cours;

    public PageReglages(Fenetre f)
    {
        _f = f; InitializeComponent(); var p = _e.Preferences; Actifs.IsChecked = p.Raccourcis; Messages.IsChecked = p.Messages; Bordure.IsChecked = p.SansBordure; Sons.IsChecked = p.Sons; Reprendre.IsChecked = p.Reprendre;
        Profils.ItemsSource = p.Profils.ToList(); Version.Text = Trf($"Version {typeof(EtatApp).Assembly.GetName().Version?.ToString(3)}, pour le jeu sur PC (application Xbox et Game Pass). Projet de fan, sans lien avec Mojang ni Microsoft."); Lister();
        IsVisibleChanged += (_, _) => { Finir(); if (IsVisible) Lister(); }; f.PreviewKeyDown += Appui;
    }

    void Lister()
    {
        var p = _e.Preferences;
        _touches = [.. _e.Barre.Select(b => new LigneTouche(b.Mod?.Nom ?? Trf($"Emplacement {b.Numero}"), b.Mod?.Icone ?? "punaise", () => b.Touche, t => { b.Touche = t; if (b.Mod != null) b.Mod.Touche = t; })),
            new LigneTouche(Tr("Montrer ou cacher le trainer"), "oeil", () => p.ToucheFenetre, t => p.ToucheFenetre = t), new LigneTouche(Tr("Ouvrir la carte"), "carte", () => p.ToucheCarte, t => p.ToucheCarte = t), new LigneTouche(Tr("Tout éteindre"), "lampe", () => p.ToucheStop, t => p.ToucheStop = t)];
        Touches.ItemsSource = _touches;
    }

    void Capturer(object s, RoutedEventArgs e) { Finir(); if ((s as FrameworkElement)?.DataContext is not LigneTouche l) return; _cours = l; l.Capture = true; if (_f.Touches != null) _f.Touches.Suspendu = true; }
    void Finir() { if (_cours != null) _cours.Capture = false; _cours = null; if (_f.Touches != null) _f.Touches.Suspendu = false; }

    static readonly Key[] Refusees = [Key.LeftCtrl, Key.RightCtrl, Key.LeftShift, Key.RightShift, Key.LeftAlt, Key.RightAlt, Key.LWin, Key.RWin, Key.Space, Key.Enter, Key.F12, Key.Tab];
    static readonly string[] DuJeu = ["Q", "R", "E", "I", "J", "S", "K", "M", "U", "G", "X", "F", "Z", "D1", "D2", "D3"];

    void Appui(object s, KeyEventArgs e)
    {
        if (_cours is not { } l) return; e.Handled = true; var k = e.Key == Key.System ? e.SystemKey : e.Key;
        if (k == Key.Escape) { Finir(); return; }
        if (k is Key.Delete or Key.Back) l.Touche = "";
        else if (Refusees.Contains(k)) { _e.Dire(Tr("Raccourci"), Tr("Cette touche ne peut pas servir de raccourci."), false); return; }
        else
        {
            string t = k.ToString(); foreach (var autre in _touches) if (autre != l && autre.Touche == t) autre.Touche = "";
            l.Touche = t; if (DuJeu.Contains(t)) _e.Dire(Tr("Raccourci"), Tr("Le jeu utilise aussi cette touche : elle ne lui parviendra plus."), false);
        }
        Finir(); _e.Garder(); _e.Rafraichir();
    }

    void Options(object s, RoutedEventArgs e)
    {
        var p = _e.Preferences; p.Raccourcis = Actifs.IsChecked == true; p.Messages = Messages.IsChecked == true; _e.Machine.SansBordure = p.SansBordure = Bordure.IsChecked == true; _e.Machine.Reveiller(); p.Sons = Sons.IsChecked == true; p.Reprendre = Reprendre.IsChecked == true; _e.Garder();
    }

    void ToucheProfil(object s, KeyEventArgs e) { if (e.Key == Key.Enter) Enregistrer(s, e); }
    void Enregistrer(object s, RoutedEventArgs e)
    {
        var d = _e.Liste.Capturer(); if (d.Count == 0) { _e.Dire(Tr("Profil"), Tr("Allume d'abord les mods à garder."), false); return; }
        var p = _e.Preferences.Profils; string n = NomProfil.Text.Trim(); if (n == "") n = Trf($"Profil {p.Count + 1}"); p.RemoveAll(x => x.Nom == n); p.Add(new Profil { Nom = n, Mods = d }); NomProfil.Text = ""; Garder(); _e.Dire(n, Tr("Profil enregistré"));
    }
    void Garder() { Profils.ItemsSource = _e.Preferences.Profils.ToList(); _e.Garder(); }
    static Profil? De(object s) => (s as FrameworkElement)?.DataContext as Profil;
    void Charger(object s, RoutedEventArgs e) { if (De(s) is not { } p) return; _e.Liste.EteindreTout(); int n = _e.Liste.Charger(p.Mods); _e.Dire(p.Nom, n == 0 ? Tr("Profil chargé") : n == 1 ? Tr("Chargé, sauf 1 mod bloqué en ligne") : Trf($"Chargé, sauf {n} mods bloqués en ligne"), n == 0); }
    void Supprimer(object s, RoutedEventArgs e) { if (De(s) is { } p && Aides.Confirme((Button)s)) { _e.Preferences.Profils.Remove(p); Garder(); } }
}
