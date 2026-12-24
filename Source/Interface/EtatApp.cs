using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using DungeonsTrainer.Mods;
using DungeonsTrainer.Moteur;

namespace DungeonsTrainer.Interface;

public sealed class Repere { public string Nom { get; set; } = ""; public double X { get; set; } public double Y { get; set; } public double Z { get; set; } public string Region { get; set; } = ""; /* carte où il a été posé */ }

/// <summary>Ce que le joueur a choisi de voir sur la carte, et ce qu'il y a coché.</summary>
public sealed class ChoixCarte
{
    public List<string> Caches { get; set; } = [.. Calque.Discrets]; public HashSet<string> Faits { get; set; } = []; public string Region { get; set; } = "";
    public bool Volet { get; set; } = true; public bool Options { get; set; } public bool Suivre { get; set; } = true; public bool Ouverts { get; set; } public bool SansFaits { get; set; } public bool Inexplore { get; set; }
}
public sealed class Profil { public string Nom { get; set; } = ""; public Dictionary<string, string> Mods { get; set; } = []; }

/// <summary>Préférences, gardées dans un fichier à côté du programme.</summary>
public sealed class Preferences
{
    public string[] Barre { get; set; } = ["invincible", "un_coup", "vitesse", "vol", "sauts", "vue", "aimant", "soigner", "eliminer"];
    public string[] Touches { get; set; } = ["F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9"];
    public string ToucheFenetre { get; set; } = "F10";
    public string ToucheStop { get; set; } = "F11";
    public string ToucheCarte { get; set; } = "";
    public bool Raccourcis { get; set; } = true;
    public bool Messages { get; set; } = true;
    public bool SansBordure { get; set; } = true;
    public bool Sons { get; set; } = true;
    public bool Reprendre { get; set; }
    public Dictionary<string, string> Session { get; set; } = [];
    public List<Profil> Profils { get; set; } = [];
    public List<Repere> Reperes { get; set; } = [];
    public ChoixCarte Carte { get; set; } = new();
    public double Largeur { get; set; } = 1240; public double Hauteur { get; set; } = 820;
    /// <summary>Coin de la fenêtre en pixels d'écran, pour la retrouver au même endroit, même sur un second écran.</summary>
    public int[]? Coin { get; set; }

    /// <summary>Tout ce que le trainer écrit : un dossier à côté du programme, ou dans Documents si Windows protège l'endroit.</summary>
    public static string Dossier { get; } = TrouverDossier();
    static string Fichier => Path.Combine(Dossier, "settings.json");
    static string TrouverDossier()
    {
#if ESSAIS
        if (Environment.GetEnvironmentVariable("DONNEES") is { Length: > 0 } essai) { Directory.CreateDirectory(essai); return essai; }
#endif
        string d = Path.Combine(Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory, "Trainer Data");
        try { Directory.CreateDirectory(d); string t = Path.Combine(d, ".test"); File.WriteAllText(t, ""); File.Delete(t); return d; }
        catch { d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Minecraft Dungeons II Trainer"); Directory.CreateDirectory(d); return d; }
    }
    public static Preferences Lire() { try { if (File.Exists(Fichier)) return JsonSerializer.Deserialize<Preferences>(File.ReadAllText(Fichier)) ?? new(); } catch { } return new(); }
    public void Ecrire()
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(Fichier)!); string t = Fichier + ".tmp"; File.WriteAllText(t, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping })); File.Move(t, Fichier, true); } catch { }
    }
}

/// <summary>Emplacement de la barre rapide.</summary>
public sealed class Emplacement(int n) : Observable
{
    public int Numero => n;
    Mod? _mod; public Mod? Mod { get => _mod; set { if (_mod != null) _mod.PropertyChanged -= Suivre; Poser(ref _mod, value); if (_mod != null) _mod.PropertyChanged += Suivre; Signaler(nameof(Vide)); Signaler(nameof(Actif)); Signaler(nameof(Verrouille)); Signaler(nameof(Bulle)); } }
    void Suivre(object? s, System.ComponentModel.PropertyChangedEventArgs e) { if (e.PropertyName is "Actif") Signaler(nameof(Actif)); else if (e.PropertyName is "Verrouille") { Signaler(nameof(Verrouille)); Signaler(nameof(Bulle)); } }
    public bool Vide => _mod == null;
    public bool Actif => _mod?.Actif ?? false;
    public bool Verrouille => _mod?.Verrouille ?? false;
    string _touche = ""; public string Touche { get => _touche; set { Poser(ref _touche, value); Signaler(nameof(Bulle)); } }
    bool _capture; public bool Capture { get => _capture; set => Poser(ref _capture, value); }
    public string Bulle => _mod == null ? Tr("Emplacement libre : clique sur la punaise d'un mod pour l'ajouter ici.") : _mod.Nom + (_touche == "" ? "" : $" ({_touche})") + (Verrouille ? $"\n{EtatApp.ReserveHote}." : "") + "\n" + Tr("Clic droit pour le retirer.");
}

/// <summary>Page du menu. Son nom français sert de clé partout ; seul le titre est affiché.</summary>
public sealed record Page(string Nom, string Icone, string Sujet)
{
    public string Titre { get; } = Tr(Nom);
    public string Aide { get; } = Tr(Sujet);
    /// <summary>Tout ce qu'elle contient demande d'être l'hôte.</summary>
    public bool Reservee { get; set; }
}

/// <summary>État partagé par toute l'interface.</summary>
public sealed class EtatApp : Observable
{
    public static EtatApp Instance { get; } = new();
    public Preferences Preferences { get; } = Preferences.Lire();
    public ListeMods Liste { get; } = new();
    public Machine Machine { get; }
    public Emplacement[] Barre { get; } = Enumerable.Range(1, 9).Select(i => new Emplacement(i)).ToArray();

    public Page[] Pages { get; } =
    [
        new("Accueil", "lampe", "Choisis un pack et joue."), new("Carte", "carte", "Où tu es, ce qui t'entoure et comment y aller."), new("Joueur", "tete", "Survie et déplacement."), new("Combat", "epee", "Dégâts, tir et effets permanents."), new("Ennemis", "crane", "Gèle, élimine ou fais apparaître des monstres."),
        new("Butin", "coffre", "Expérience, objets et émeraudes."), new("Objets", "sac", "Tout le catalogue du jeu et ton inventaire."), new("Monde", "soleil", "Heure du jour, vitesse du temps et brouillard de la carte."), new("Voyage", "boussole", "Va où tu veux, d'un clic."),
        new("Caméra", "camera", "Point de vue, image et performances."), new("Sauvegardes", "disque", "Copies de sécurité de ta partie."), new("Labo", "fiole", "Toutes les valeurs internes du personnage."), new("Réglages", "engrenage", "Raccourcis, sons et profils.")
    ];
    Page _page; public Page Page { get => _page; set { if (value != null && Poser(ref _page, value) && _recherche != "") { _recherche = ""; Signaler(nameof(Recherche)); } } }
    string _recherche = ""; public string Recherche { get => _recherche; set => Poser(ref _recherche, value); }

    bool _relie; /// <summary>Le jeu est relié et un personnage est chargé.</summary>
    public bool Relie { get => _relie; set { if (Poser(ref _relie, value)) Signaler(nameof(AideVisible)); } }
    Etat _etat; public Etat Etat { get => _etat; set { if (Poser(ref _etat, value)) { Relie = value is Etat.EnJeu or Etat.Occupe; Signaler(nameof(EtatTexte)); Signaler(nameof(EtatAide)); Signaler(nameof(SansJeu)); } } }
    public bool SansJeu => _etat == Etat.SansJeu;

    public static string ReserveHote { get; } = Tr("Bloqué en ligne : il faut être l'hôte");
    bool _distante; /// <summary>La partie est hébergée ailleurs que sur cet ordinateur : les mods qui la changent sont verrouillés.</summary>
    public bool Distante { get => _distante; set { if (Poser(ref _distante, value)) { Signaler(nameof(Hote)); Signaler(nameof(AideVisible)); Signaler(nameof(EtatTexte)); Signaler(nameof(EtatAide)); } } }
    public bool Hote => !_distante;
    public bool AideVisible => !_relie || _distante;

    public string EtatTexte => _etat switch { Etat.SansJeu => Tr("Jeu non lancé"), Etat.Demarrage => Tr("Le jeu démarre…"), Etat.SansPersonnage => Tr("En attente d'un personnage"), Etat.Occupe => Tr("Jeu en pause"), Etat.EnJeu => _distante ? Tr("En ligne : le serveur est l'hôte") + Avec : _joueurs > 1 ? Tr("Tu es l'hôte") + Avec : Tr("Relié au jeu"), _ => Tr("Version non reconnue") };
    string Avec => _joueurs > 1 ? Trf($", {_joueurs} joueurs") : ""; int _joueurs = 1;
    public string EtatAide => _etat switch
    {
        Etat.SansJeu => Tr("Prépare tes mods maintenant : ils s'allumeront dès que tu seras en jeu."), Etat.Demarrage => Tr("La liaison se fait toute seule."), Etat.SansPersonnage => Tr("Entre dans le monde avec ton personnage : la liaison se fera toute seule."),
        Etat.Occupe => Tr("Les mods reprennent avec la partie."), Etat.EnJeu => _distante ? Tr("Même si tu es chef de groupe ou seul, les mods à cadenas sont bloqués.") : Tr("Tout est prêt."), _ => Tr("Le jeu a changé : le trainer doit être mis à jour.")
    };

    Instantane? _perso; public Instantane? Perso { get => _perso; set { Poser(ref _perso, value); if ((value?.Joueurs ?? 1) is var n && n != _joueurs) { _joueurs = n; Signaler(nameof(EtatTexte)); } Signaler(nameof(PartVie)); Signaler(nameof(VieTexte)); Signaler(nameof(NiveauTexte)); Signaler(nameof(EmeraudesTexte)); } }
    public double PartVie => _perso is { VieMax: > 0 } p ? Math.Clamp(p.Vie / p.VieMax, 0, 1) : 0;
    public string VieTexte => _perso is { } p ? $"{p.Vie:0} / {p.VieMax:0}" : "–";
    public string NiveauTexte => _perso is { } p ? Trf($"Niveau {p.Niveau}") : "";
    public string EmeraudesTexte => _perso is { } p ? p.Emeraudes.ToString("N0") : "–";

    int _actifs; public int Actifs { get => _actifs; set { if (Poser(ref _actifs, value)) { Signaler(nameof(ActifsTexte)); Signaler(nameof(DesActifs)); } } }
    public bool DesActifs => _actifs > 0;
    public string ActifsTexte => _actifs switch { 0 => Tr("Tout est éteint"), 1 => Tr("Éteindre 1 mod"), _ => Trf($"Éteindre {_actifs} mods") };

    /// <summary>Message bref, affiché dans le trainer et par-dessus le jeu.</summary>
    public event Action<string, string, bool>? Message;
    public void Dire(string titre, string detail, bool bon = true) => Message?.Invoke(titre, detail, bon);

    public Trajets Trajets { get; } = new();
    public Guide Guide { get; } = new();
    bool _carteVisible; /// <summary>La carte est à l'écran. Le moteur ne suit le joueur que pour elle et pour le guide.</summary>
    public bool CarteVisible { get => _carteVisible; set { _carteVisible = value; Machine.Suivi = value || Guide.Actif; } }

    public Pack[] Packs { get; }
    /// <summary>Mods allumés, pour l'accueil.</summary>
    public ObservableCollection<Mod> ModsActifs { get; } = [];

    EtatApp()
    {
        Packs = Pack.Tous(Liste);
        foreach (var p in Pages) p.Reservee = p.Nom is "Objets" or "Voyage" || Liste.Tous.Any(m => m.Section == p.Nom) && Liste.Tous.All(m => m.Section != p.Nom || !m.Local);
        _page = Pages[0]; Machine = new Machine(Liste) { SansBordure = Preferences.SansBordure };
        foreach (var m in Liste.Tous) m.Change += _ => { Actifs = Liste.Tous.Count(x => x.Actif); EnUi(() => { if (m.Actif && !ModsActifs.Contains(m)) ModsActifs.Add(m); else if (!m.Actif) ModsActifs.Remove(m); }); };
        foreach (var a in Liste.Tous.OfType<ActionMod>()) a.Fait += (m, r) => EnUi(() => Dire(m.Nom, r));
        foreach (var c in Liste.Tous.OfType<Compteur>()) c.Fait += (m, r) => EnUi(() => Dire(m.Nom, r));
        for (int i = 0; i < 9; i++)
        {
            Barre[i].Touche = i < Preferences.Touches.Length ? Preferences.Touches[i] : "";
            if (i < Preferences.Barre.Length && Liste.Tous.FirstOrDefault(m => m.Id == Preferences.Barre[i]) is { } m) Placer(i, m);
        }
        if (Preferences.Reprendre) Liste.Charger(Preferences.Session);
        Machine.EtatChange += e => EnUi(() => { Etat = e; if (e is Etat.SansJeu or Etat.SansPersonnage) Perso = null; });
        Machine.Mesure += i => EnUi(() => Perso = i);
        Machine.RoleChange += (hote, n) => EnUi(() =>
        {
            Distante = !hote;
            if (!hote) Dire(Tr("En ligne : le serveur est l'hôte"), n switch { 0 => Tr("Les mods à cadenas sont bloqués"), 1 => Tr("1 mod bloqué, il reviendra hors ligne"), _ => Trf($"{n} mods bloqués, ils reviendront hors ligne") }, false);
            else if (n > 0 && _etat == Etat.EnJeu) Dire(Tr("Tu es l'hôte"), n == 1 ? Tr("1 mod rallumé") : Trf($"{n} mods rallumés"));
        });
    }

    public static void EnUi(Action a) => Application.Current?.Dispatcher.BeginInvoke(a);

    // ---------------------------------------------------------------- barre rapide
    public void Placer(int i, Mod? m)
    {
        if (Barre[i].Mod is { } ancien) { ancien.Epingle = false; ancien.Touche = ""; }
        Barre[i].Mod = m; if (m != null) { m.Epingle = true; m.Touche = Barre[i].Touche; }
    }
    public void Epingler(Mod m)
    {
        int i = Array.FindIndex(Barre, b => b.Mod == m);
        if (i >= 0) Placer(i, null);
        else if ((i = Array.FindIndex(Barre, b => b.Vide)) >= 0) Placer(i, m);
        else { Dire(Tr("Barre pleine"), Tr("Retire un mod de la barre avec un clic droit."), false); return; }
        Garder();
    }
    /// <summary>Les préférences affichées ailleurs ont changé.</summary>
    public void Rafraichir() => Signaler(nameof(Preferences));
    public void Garder()
    {
        Preferences.Barre = Barre.Select(b => b.Mod?.Id ?? "").ToArray(); Preferences.Touches = Barre.Select(b => b.Touche).ToArray(); Preferences.Session = Liste.Capturer(true); Preferences.Ecrire();
    }

    /// <summary>Une action immédiate n'a de sens qu'en jeu ; un mod, lui, peut être préparé à l'avance. Verrouillé, il ne s'allume pas.</summary>
    public bool Pret(Mod? m = null)
    {
        if (m is { Verrouille: true }) { Dire(m.Nom, ReserveHote, false); return false; }
        if (_relie || m is not (null or ActionMod or Compteur)) return true;
        Dire(EtatTexte, Tr("Lance le jeu et choisis un personnage d'abord."), false); return false;
    }

    /// <summary>Change la partie, ce que seul l'hôte peut faire, puis affiche le résultat ou la raison du refus.</summary>
    public async void Faire(string titre, Func<Jeu, string> f, Action? apres = null)
    {
        if (!Pret()) return;
        if (_distante) { Dire(titre, ReserveHote, false); return; }
        try { string r = await Machine.Demander(j => Machine.Hote ? f(j) : throw new ErreurMoteur(ReserveHote)); if (r != "") Dire(titre, r); apres?.Invoke(); }
        catch (JeuOccupe) { Dire(titre, Tr("Le jeu est en pause ou charge : réessaie dans un instant."), false); }
        catch (Exception e) { Dire(titre, e.Message, false); }
    }

    public static void LancerJeu()
    {
        try { Process.Start(new ProcessStartInfo("explorer.exe", @"shell:AppsFolder\Microsoft.MinecraftDungeons2_8wekyb3d8bbwe!AppMinecraftDungeonsIIShipping") { UseShellExecute = true }); Instance.Dire(Tr("Lancement du jeu"), Tr("Il s'ouvre dans quelques secondes.")); }
        catch (Exception e) { Instance.Dire(Tr("Impossible de lancer le jeu"), e.Message, false); }
    }
}

/// <summary>Téléportations demandées depuis l'interface, et le moyen d'en revenir.</summary>
public sealed class Trajets : Observable
{
    Vec3? _avant; public bool PeutRevenir => _avant != null;

    public void Aller(string titre, Vec3 v)
    {
        var e = EtatApp.Instance; if (e is { Etat: Etat.Occupe, Hote: true }) e.Dire(titre, Tr("Le jeu est en pause : tu partiras à la reprise."));
        e.Faire(titre, j => { var p = j.Position(); j.Voyager(v); _avant = p; return Tr("En route"); }, () => { Signaler(nameof(PeutRevenir)); e.Machine.RelireLeMonde(); });
    }

    public void Revenir() { if (_avant is { } v) Aller(Tr("Retour"), v); }
}

/// <summary>Endroit vers lequel une flèche mène le joueur, par-dessus le jeu et sur la carte.</summary>
public sealed class Guide : Observable
{
    public sealed record But(string Id, string Titre, Vec3 Position, string Region);
    But? _vers; public But? Vers { get => _vers; private set { if (Poser(ref _vers, value)) { Signaler(nameof(Actif)); var e = EtatApp.Instance; e.Machine.Suivi = Actif || e.CarteVisible; if (Actif) e.Machine.RelireLeMonde(); } } }
    public bool Actif => _vers != null;
    public void Mener(string id, string titre, Vec3 p, string region) => Vers = new(id, titre, p, region);
    public void Arreter() => Vers = null;

    /// <summary>Où marcher maintenant : le but, ou ce qui mène à sa carte s'il est sur une autre. Rien quand il faut d'abord sortir.</summary>
    public (Vec3? Point, string Mention) Etape(Plan? plan, Situation? s)
    {
        if (_vers is not { } b) return (null, ""); if (s == null || plan == null) return (b.Position, "");
        if (s.Dedans) return (null, Tr("Sors d'abord d'ici")); if (b.Region == "" || s.Region == b.Region || s.Region == "") return (b.Position, "");
        var ici = EtatApp.Instance.Machine.Pose?.Position ?? default; var la = plan.Marques.Where(m => Region.De(m.Zone) == s.Region).ToList();
        if (la.Where(m => m.Sorte == Sorte.Passage && Region.De(m.Derriere) == b.Region).MinBy(m => m.Position.Distance(ici)) is { } p) return (p.Position, p.Titre);
        return la.Where(m => m.Sorte == Sorte.Station && s.Decouverts.Contains(m.Id)).MinBy(m => m.Position.Distance(ici)) is { } g ? (g.Position, Trf($"En wagonnet, depuis {g.Titre}")) : (null, Tr("Sur une autre carte"));
    }
}

public sealed class Commande(Action<object?> f) : ICommand
{
    public event EventHandler? CanExecuteChanged { add { } remove { } }
    public bool CanExecute(object? p) => true;
    public void Execute(object? p) => f(p);
}

public static class Commandes
{
    static EtatApp E => EtatApp.Instance;
    public static ICommand Basculer { get; } = new Commande(p => { if (p is not Mod m || !E.Pret(m)) return; m.Declencher(); if (m is not (ActionMod or Compteur)) Sons.Jouer(m.Actif); });
    public static ICommand Remettre { get; } = new Commande(p => (p as Mod)?.Eteindre());
    public static ICommand Epingler { get; } = new Commande(p => { if (p is Mod m) E.Epingler(m); });
    public static ICommand Jouer { get; } = new Commande(_ => EtatApp.LancerJeu());
    public static ICommand ToutEteindre { get; } = new Commande(_ => { if (E.Actifs == 0 && E.Liste.EnAttente == 0) return; E.Liste.EteindreTout(); E.Dire(Tr("Tout est éteint"), Tr("Le jeu a retrouvé ses valeurs normales.")); });
    public static ICommand Pack { get; } = new Commande(p => { if (p is Mods.Pack { Verrouille: true } v) E.Dire(v.Nom, EtatApp.ReserveHote, false); else if (p is Mods.Pack k) { k.Basculer(); Sons.Jouer(k.Actif); E.Dire(k.Nom, k.Actif ? Tr("Pack allumé") : Tr("Pack éteint"), k.Actif); } });
    public static ICommand Aller { get; } = new Commande(p => { if (E.Pages.FirstOrDefault(x => x.Nom == p as string) is { } g) E.Page = g; });
}
