using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using DungeonsTrainer.Mods;
using DungeonsTrainer.Moteur;

namespace DungeonsTrainer.Interface;

/// <summary>Carte interactive : tout ce que le jeu place dans le monde, où est le joueur, et comment aller d'un endroit à l'autre.</summary>
public partial class PageCarte : Grid
{
    /// <summary>Résultat de recherche : un repère, ou une contrée entière.</summary>
    public sealed record Trouve(string Titre, string Sous, string Icone, Epingle? Epingle, Vec3 Position, string Region);

    readonly Fenetre _f; readonly EtatApp _e = EtatApp.Instance; readonly Atlas _a = Atlas.Instance; readonly ChoixCarte _c = EtatApp.Instance.Preferences.Carte; readonly VueCarte _vue; readonly Calque[] _calques = Calque.Tous(); readonly DispatcherTimer _pouls;
    readonly List<Epingle> _fixes = []; List<Epingle> _vives = []; Epingle? _choisie, _ici; Region? _region; Brume? _brume; Pose? _entree; (string Region, Vec3 Position)? _porte; bool _remplit, _approche; long _demi; string _tempete = "";

    public PageCarte(Fenetre f)
    {
        _f = f; InitializeComponent(); _vue = new(_a.Images) { SousTitre = Resumer }; Place.Child = _vue; Calques.ItemsSource = _calques; foreach (var c in _calques) c.Visible = !_c.Caches.Contains(c.Cle);
        OptOuverts.IsChecked = _c.Ouverts; OptFaits.IsChecked = _c.SansFaits; OptBrume.IsChecked = _c.Inexplore; OptVoile.SetBinding(CheckBox.IsCheckedProperty, new Binding(nameof(Interrupteur.Allume)) { Source = _e.Liste.Devoilee }); OuvrirOptions(_c.Options); Plier(!_c.Volet);
        _vue.Choix += Choisir; _vue.Pointe += Pointer; _vue.VueChange += Mesurer; _vue.SuiviChange += Suivi; _vue.SizeChanged += (_, _) => Mesurer(); _vue.PreviewKeyDown += ToucheVue;
        _a.PlanChange += Refaire; _a.SituationChange += Situer; _a.Dessine += _vue.Rafraichir; _a.PropertyChanged += (_, _) => Avertir();
        _e.PropertyChanged += (_, x) => { if (x.PropertyName is nameof(EtatApp.Etat) or nameof(EtatApp.Relie) or nameof(EtatApp.Distante)) { Avertir(); Remplir(); } };
        _e.Trajets.PropertyChanged += (_, _) => Retour.Visibility = Visibility.Visible; _e.Guide.PropertyChanged += (_, _) => { Remplir(); Viser(); };
        _pouls = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(30) }; _pouls.Tick += (_, _) => Battre(); IsVisibleChanged += (_, _) => Reveiller(); f.StateChanged += (_, _) => Reveiller();
    }

    /// <summary>La carte ne travaille que lorsqu'on la voit.</summary>
    void Reveiller()
    {
        bool la = IsVisible && _f.WindowState != WindowState.Minimized; if (la == _pouls.IsEnabled) return; _e.CarteVisible = la; _pouls.IsEnabled = _vue.Eveillee = la; if (!la) { _a.Garder(); return; }
        _a.Ouvrir(_region?.Nom ?? _c.Region); _e.Machine.RelireLeMonde(); if (_a.Plan != null) Refaire(); Avertir(); Dispatcher.BeginInvoke(() => { if (IsVisible && !Cherche.IsKeyboardFocusWithin) _vue.Focus(); }, DispatcherPriority.Input);
    }

    // ---------------------------------------------------------------- repères
    static string De(Repere r, Plan p) => p.Regions.Any(x => x.Nom == r.Region) ? r.Region : p.Regions.FirstOrDefault(x => x.Contient(new(r.X, r.Y, r.Z), 30))?.Nom ?? "";
    static string De(Epingle e) => e.Marque != null ? Region.De(e.Marque.Zone) : e.Region;

    /// <summary>Reconstruit les repères fixes : les lieux ont été relus, ou le joueur en a ajouté un.</summary>
    void Refaire()
    {
        Avertir(); if (_a.Plan is not { } p) return; var par = _calques.SelectMany(c => c.Sortes.Select(s => (s, c))).ToDictionary(x => x.s, x => x.c); var miens = _calques[^1]; _fixes.Clear();
        foreach (var m in p.Marques) _fixes.Add(new() { Id = m.Id, Calque = par[m.Sorte], Titre = m.Titre, Position = m.Position, Arrivee = m.Arrivee, Zone = m.Zone, Detail = m.Detail, Icone = m.Sorte switch { Sorte.Serrure => "serrure", Sorte.Forgeron => "enclume", Sorte.Enchanteur => "livre", _ => "" }, Marque = m, Region = Region.De(m.Zone) });
        foreach (var r in _e.Preferences.Reperes) if (De(r, p) is { Length: > 0 } ou) _fixes.Add(new() { Id = $"repere:{r.X:0},{r.Y:0},{r.Nom}", Calque = miens, Titre = r.Nom, Position = new(r.X, r.Y, r.Z), Repere = r, Region = ou });
        if (_region == null || !ReferenceEquals(Cartes.ItemsSource, p.Regions))
        {
            _remplit = true; Cartes.ItemsSource = p.Regions; _remplit = false; bool premiere = _region == null; string voulue = _region?.Nom ?? (_a.Situation is { Region.Length: > 0 } s ? s.Region : _a.Dernier?.Region ?? _c.Region);
            Montrer(p.Regions.FirstOrDefault(r => r.Nom == voulue) ?? p.Regions[0], true); if (premiere) { _vue.Suivre = _c.Suivre; if (_c.Suivre && _a.Dernier is { } d && d.Region == _region!.Nom) _vue.AllerA(d.Position, 1.5, false); }
        }
        else Actualiser();
    }

    /// <summary>Passe à une autre carte.</summary>
    void Montrer(Region r, bool force = false)
    {
        if (r == _region && !force) return; _region = r; _remplit = true; Cartes.SelectedItem = r; _remplit = false; if (_choisie != null && De(_choisie) != r.Nom) Choisir(null); _vue.Region = r; _vue.Contenu = _fixes.Where(e => De(e) == r.Nom).Select(e => e.Position); _vue.Contrees = _a.Plan!.Zones.Where(z => Region.De(z.Nom) == r.Nom).ToList(); _c.Region = r.Nom; _brume = null; if (_pouls.IsEnabled) _a.Ouvrir(r.Nom); Actualiser(); Mesurer();
    }
    void ChangerDeCarte(object s, SelectionChangedEventArgs e) { if (_remplit || Cartes.SelectedItem is not Region r) return; if (_a.Situation is not { } x || x.Region != r.Nom) _vue.Suivre = false; Montrer(r); }

    /// <summary>Le jeu vient de donner son état.</summary>
    void Situer()
    {
        var s = _a.Situation; _porte = null;
        if (s != null && _a.Plan is { } p)
        {
            if (s.Dedans) _porte = p.Marques.FirstOrDefault(m => m.Derriere != "" && m.Derriere.Equals(s.Zone, StringComparison.OrdinalIgnoreCase) || m.Point != "" && s.Ouverts.TryGetValue(m.Point, out var z) && z.Equals(s.Zone, StringComparison.OrdinalIgnoreCase)) is { } m ? (Region.De(m.Zone), m.Position) : _a.Dernier;
            string ici = s.Dedans ? _porte?.Region ?? "" : s.Region; if (_vue.Suivre && ici != "" && ici != _region?.Nom && p.Regions.FirstOrDefault(r => r.Nom == ici) is { } r) { double z0 = _vue.Echelle; Montrer(r); _vue.AllerA(_porte?.Position ?? _e.Machine.Pose?.Position ?? default, z0, false); }
            if (!_approche && _vue.Suivre && ici != "" && ici == _region?.Nom && (_porte?.Position ?? _e.Machine.Pose?.Position) is { } moi) { _approche = true; if (_vue.Echelle < 1.2) _vue.AllerA(moi, 1.5, false); }
        }
        Actualiser(); Viser();
    }

    /// <summary>Met à jour l'état de chaque repère, puis ce qui est affiché.</summary>
    void Actualiser()
    {
        if (_a.Plan is not { } p || _region == null) return; var s = _a.Situation; string ouragan = EnCours(p) ?? ""; Calque De1(string cle) => _calques.First(c => c.Cle == cle); var (coffres, possibles) = (De1("coffres"), De1("possibles"));
        foreach (var e in _fixes)
        {
            if (e.Marque is not { } m) continue; bool porte = m.Sorte is Sorte.Donjon or Sorte.Faille; e.Connu = !porte && m.Sorte != Sorte.Station || _a.Decouverts.Count == 0 || _a.Decouverts.Contains(m.Id);
            e.Ferme = s?.Fermes.Contains(m.Id) ?? false; var q = Quete(e); e.Ouvert = porte && s != null && s.Ouverts.ContainsKey(m.Point) || m.Sorte is Sorte.Tempete or Sorte.Generateur && m.Zone == ouragan || q is EtatQuete.EnCours or EtatQuete.Offerte; e.Fait = q == EtatQuete.Terminee || _c.Faits.Contains(e.Id);
            if (m.Sorte == Sorte.Possible) { bool su = _a.Tirages.TryGetValue(m.Id, out var tire), coffre = su && Releve.Coffre(tire!); e.Vide = su && !coffre; e.Calque = coffre ? coffres : possibles; e.Titre = coffre ? Releve.Nom(tire!) : m.Titre; }
        }
        _vives = s == null ? [] : Vives(p, s).ToList(); var tous = _fixes.Concat(_vives).Where(e => De(e) == _region.Nom).ToList(); if (_ici != null && _ici.Region == _region.Nom) tous.Add(_ici);
        foreach (var c in _calques)
        {
            var l = tous.Where(e => e.Calque == c && e.Id != "ici").ToList(); c.Vide = l.Count == 0; int n = c.Cle is "stations" or "donjons" or "failles" && _a.Decouverts.Count > 0 ? l.Count(e => e.Connu) : l.Count(e => e.Fait);
            c.Compte = n > 0 ? $"{n} / {l.Count}" : l.Count.ToString();
        }
        var liee = Paire(_choisie); bool orage = De1("tempetes").Visible; if (_choisie != null) { _choisie = tous.FirstOrDefault(e => e.Id == _choisie.Id) ?? (_choisie.Id == "ici" ? null : _choisie); _vue.Choisie = _choisie; }
        _vue.Epingles = tous.Where(e => ReferenceEquals(e, _choisie) || ReferenceEquals(e, liee) || orage && e is { Ouvert: true, Marque.Sorte: Sorte.Generateur } || e.Calque.Visible && !(_c.SansFaits && (e.Fait || e.Vide)) && !(_c.Ouverts && e.Calque.Cle is "donjons" or "failles" && !(e.Ouvert && !e.Ferme) && _c.Ouverts && s != null)).ToList();
        Oublier.Visibility = _c.Faits.Count > 0 ? Visibility.Visible : Visibility.Collapsed; var b = _c.Inexplore ? _a.Brumes.FirstOrDefault(b => b.Region == _region.Nom) : null; if (!ReferenceEquals(b, _brume)) { _brume = b; _vue.Voiler(b); } Remplir();
    }

    /// <summary>La serrure d'un golem-clé, ou le golem d'une serrure.</summary>
    Epingle? Paire(Epingle? e) => e?.Marque is { Lien.Length: > 0 } m ? _fixes.FirstOrDefault(x => x.Id == m.Lien && De(x) == De(e)) : null;
    EtatQuete Quete(Epingle e) => e.Id.StartsWith("Quete.") && _a.Situation is { } s && s.Quetes.TryGetValue(e.Id[6..], out var q) ? q : EtatQuete.Aucun;
    static string? EnCours(Plan p) => p.Tempetes?.Zones.FirstOrDefault(z => p.Tempetes.Prochaine(z, DateTime.UtcNow) is { } t && t.Dans <= TimeSpan.Zero);

    /// <summary>Ce que le jeu signale lui-même en ce moment. Un objectif à l'intérieur est montré à l'entrée.</summary>
    IEnumerable<Epingle> Vives(Plan p, Situation s)
    {
        var moi = _e.Machine.Pose?.Position;
        foreach (var v in s.Vifs)
        {
            var (titre, icone) = v.Genre switch
            {
                GenreVif.Objectif or GenreVif.ObjectifSuivi => (p.TitreDeQuete(v.Cle) is { Length: > 0 } t ? t : Tr("Objectif"), "objectif"), GenreVif.Joueur => (Tr("Autre joueur"), "tete"), GenreVif.Retour => (Tr("Portail de retour"), "porte"), GenreVif.Compagnon => (Tr("Compagnon"), "coeur"), GenreVif.Boss => (Tr("Boss"), "boss"), _ => ("", "")
            };
            if (titre == "" || v.Genre == GenreVif.Joueur && (moi == null || moi.Value.Distance(v.Position) < 500)) continue; string region = v.Region; var pos = v.Position; string detail = v.Genre is GenreVif.Objectif or GenreVif.ObjectifSuivi ? Tr("Objectif de ta quête en cours.") : "";
            if (p.Regions.All(r => r.Nom != region))
            {
                string la = region.StartsWith("SW.Area.", StringComparison.OrdinalIgnoreCase) ? region[8..] : region; if (p.Marques.FirstOrDefault(m => m.Derriere != "" && m.Derriere.Equals(la, StringComparison.OrdinalIgnoreCase)) is not { } porte) continue; (region, pos, detail) = (Region.De(porte.Zone), porte.Position, Tr("Objectif de ta quête en cours. Il est à l'intérieur : passe par ici."));
            }
            yield return new() { Id = $"vif:{v.Cle}", Calque = Calque.DuJeu, Titre = titre, Position = pos, Icone = icone, Detail = detail, Region = region };
        }
    }

    // ---------------------------------------------------------------- en direct
    void Battre()
    {
        var s = _a.Situation; var p = _e.Relie ? _e.Machine.Pose : null; bool ici = false, dedans = s?.Dedans == true;
        if (p != null && s != null && _region != null)
        {
            if (!dedans) ici = s.Region == _region.Nom; else if (_porte is { } x && x.Region == _region.Nom) { ici = true; if (_entree?.Quand != p.Quand) _entree = p with { Position = x.Position }; p = _entree; }
        }
        _vue.Atenue = dedans; _vue.Situer(p, ici); long t = Environment.TickCount64; if (t - _demi < 500) return; _demi = t; Distancer(); Orages(); if (_e.Guide.Actif) Viser(); if (_choisie?.Marque?.Sorte == Sorte.Tempete) Remplir();
    }

    void Viser()
    {
        var (point, _) = _e.Guide.Etape(_a.Plan, _a.Situation); _vue.Cible = _e.Guide.Actif && point is { } v && _a.Situation?.Region == _region?.Nom ? v : null;
    }

    static string Duree(TimeSpan t) => t.TotalMinutes < 1 ? Tr("moins d'une minute") : t.TotalHours < 1 ? Trf($"{(int)Math.Ceiling(t.TotalMinutes)} min") : Trf($"{(int)t.TotalHours} h {t.Minutes:00}");
    string NomDe(string zone) => _a.Plan?.Zones.FirstOrDefault(z => z.Nom == zone)?.Titre ?? "";

    /// <summary>Tempête d'âmes en cours ou prochaine : le jeu les fait tourner à heures fixes.</summary>
    void Orages()
    {
        if (_a.Plan is not { Tempetes: { } c } p || c.Zones.Select(z => (Zone: z, T: c.Prochaine(z, DateTime.UtcNow))).Where(x => x.T != null).Select(x => (x.Zone, T: x.T!.Value)).OrderBy(x => x.T.Dans).ToList() is not [var (zone, t), ..]) { Orage.Visibility = Visibility.Collapsed; return; }
        bool la = t.Dans <= TimeSpan.Zero; Orage.Visibility = ActualWidth - Orage.Margin.Left - (Fiche.IsVisible ? Fiche.Width + 14 : 0) > 310 ? Visibility.Visible : Visibility.Collapsed; Orage.Tag = zone; OrageTitre.Text = NomDe(zone); OrageDetail.Text = la ? Trf($"Tempête d'âmes, encore {Duree(t.Reste)}") : Trf($"Tempête d'âmes dans {Duree(t.Dans)}");
        _vue.Tempete = la && Region.De(zone) == _region?.Nom ? p.Marques.FirstOrDefault(m => m.Sorte == Sorte.Tempete && m.Zone == zone)?.Position : null; string cle = zone + la; if (cle != _tempete) { bool change = _tempete != ""; _tempete = cle; if (change) Actualiser(); }
    }
    void VoirTempete(object s, RoutedEventArgs e) { if (_fixes.FirstOrDefault(x => x.Marque?.Sorte == Sorte.Tempete && x.Zone == Orage.Tag as string) is { } x) Voir(x); }

    // ---------------------------------------------------------------- fiche
    void Choisir(Epingle? e) { if (e?.Id != _choisie?.Id) Aides.Renoncer(Jeter); if (e?.Id != "ici") { bool avait = _ici != null; _ici = null; _choisie = e; _vue.Choisie = e; if (avait) Actualiser(); } else { _choisie = e; _vue.Choisie = e; } NomRepere.Text = e?.Repere?.Nom ?? ""; Remplir(); }

    /// <summary>Clic droit sur la carte : un repère provisoire, à garder ou non.</summary>
    void Pointer(Vec3 v)
    {
        if (_region is not { } r) return; if (_a.Terrain(r.Nom) is not { } t || r.Poser(t, v) is not { } sol) { _e.Dire(Tr("Carte"), Tr("On ne peut se poser nulle part par ici."), false); return; }
        _ici = new() { Id = "ici", Calque = _calques[^1], Titre = Tr("Point choisi"), Position = sol, Icone = "punaise", Region = r.Nom }; Choisir(_ici); Actualiser();
    }

    static string Genre(Epingle e) => e.Marque?.Sorte switch
    {
        Sorte.Station => Tr("Station de wagonnet"), Sorte.Passage => Tr("Passage"), Sorte.Donjon => Tr("Donjon"), Sorte.Faille => Tr("Faille"), Sorte.Epreuve => Tr("Épreuve"), Sorte.Grotte => Tr("Intérieur"), Sorte.Boss => Tr("Boss"), Sorte.Tempete => Tr("Tempête d'âmes"), Sorte.Coffre => Tr("Coffre"), Sorte.Talisman => Tr("Coffre à talisman"),
        Sorte.Cache => Tr("Coffre caché"), Sorte.Possible => Tr("Coffre possible"), Sorte.Golem => Tr("Golem-clé"), Sorte.Serrure => Tr("Serrure"), Sorte.Generateur => Tr("Générateur de tempête"), Sorte.Marchand => Tr("Marchand"), Sorte.Forgeron => Tr("Forgeron"), Sorte.Enchanteur => Tr("Enchanteur"), Sorte.Quete => Tr("Quête"), _ => e.Repere != null ? Tr("Mon repère") : ""
    };
    static string Joindre(params string[] l) => string.Join(" · ", l.Where(x => x != ""));

    (string Texte, Brush Teinte) Etat(Epingle e)
    {
        var s = _a.Situation; if (e.Marque is not { } m) return ("", Teintes.Doux);
        if (m.Sorte == Sorte.Tempete) return _a.Plan?.Tempetes?.Prochaine(m.Zone, DateTime.UtcNow) is not { } t ? ("", Teintes.Doux) : t.Dans <= TimeSpan.Zero ? (Trf($"En cours, encore {Duree(t.Reste)}"), Teintes.Lueur) : (Trf($"Prochaine dans {Duree(t.Dans)}"), Teintes.Doux);
        if (Quete(e) is var q and not EtatQuete.Aucun) return q switch { EtatQuete.EnCours => (Tr("En cours"), Teintes.Lueur), EtatQuete.Offerte => (Tr("Disponible"), Teintes.Lueur), EtatQuete.Terminee => (Tr("Terminée"), Teintes.Patine), _ => (Tr("Pas encore disponible"), Teintes.Eteint) };
        if (e.Ferme) return (Tr("Fermé pour l'instant"), Teintes.Rouge); if (e.Fait) return (Tr("Fait"), Teintes.Patine);
        if (m.Sorte is Sorte.Donjon or Sorte.Faille && s != null) return s.Ouverts.TryGetValue(m.Point, out var z) ? (_a.Plan!.Interieur(z) is { Length: > 0 } n ? Trf($"Ouvert en ce moment : {n}") : Tr("Ouvert en ce moment"), Teintes.Lueur) : (Tr("Fermé en ce moment"), Teintes.Eteint);
        if (m.Sorte == Sorte.Possible && _a.Tirages.ContainsKey(m.Id)) return e.Vide ? (Tr("Des pots, cette fois"), Teintes.Eteint) : (Tr("Un coffre, cette fois"), Teintes.Lueur);
        if (m.Sorte == Sorte.Generateur && e.Ouvert) return (Tr("Tempête en cours"), Teintes.Lueur);
        if (m.Sorte == Sorte.Station && _a.Decouverts.Count > 0) return e.Connu ? (Tr("Découverte"), Teintes.Patine) : (Tr("Pas encore découverte"), Teintes.Eteint);
        return ("", Teintes.Doux);
    }
    string Resumer(Epingle e) => Joindre(e.Titre.Contains(Genre(e), StringComparison.CurrentCultureIgnoreCase) ? "" : Genre(e), Etat(e).Texte) is { Length: > 0 } t ? t : NomDe(e.Zone);

    void Remplir()
    {
        var autre = _vue.Liee = Paire(_choisie); if (_choisie is not { } e) { Fiche.Visibility = Visibility.Collapsed; return; }
        bool neuve = Fiche.Visibility != Visibility.Visible; Fiche.Visibility = Visibility.Visible; FicheCadre.Bord = e.Calque.Pinceau; FicheIcone.Nom = e.Icone != "" ? e.Icone : e.Calque.Icone; FicheTitre.Text = e.Titre; Ecrire(FicheLieu, Joindre(e.Titre.Contains(Genre(e), StringComparison.CurrentCultureIgnoreCase) ? "" : Genre(e), NomDe(e.Zone)));
        var (etat, teinte) = Etat(e); FicheEtat.Visibility = etat == "" ? Visibility.Collapsed : Visibility.Visible; FicheEtatTexte.Text = etat; FicheVoyant.Fill = teinte; string detail = e.Id == "ici" ? Tr("Donne-lui un nom pour le garder, ou vas-y tout de suite.") : e.Detail; if (detail != "" && !".!?".Contains(detail[^1])) detail += "."; if (autre != null && Situer(e.Position, autre.Position) is var la) detail = $"{detail.TrimEnd('.')}, {char.ToLower(la[0])}{la[1..]}"; if (!e.Connu && e.Marque?.Sorte != Sorte.Station) detail = (detail + " " + Tr("Tu ne l'as pas encore découvert.")).Trim(); Ecrire(FicheDetail, detail);
        bool nomme = e.Id == "ici" || e.Repere != null; FicheNom.Visibility = nomme ? Visibility.Visible : Visibility.Collapsed; Nommer.Content = e.Repere != null ? Tr("Renommer") : Tr("Enregistrer"); Jeter.Visibility = e.Repere != null ? Visibility.Visible : Visibility.Collapsed;
        Partir.IsEnabled = _e.Hote; PartirVerrou.Visibility = _e.Hote ? Visibility.Collapsed : Visibility.Visible; Partir.ToolTip = _e.Hote ? null : EtatApp.ReserveHote; ToolTipService.SetShowOnDisabled(Partir, true);
        Mener.Content = _e.Guide.Vers?.Id == e.Id ? Tr("Arrêter le guide") : Tr("Guider"); Cocher.Visibility = e.Marque is { Sorte: Sorte.Donjon or Sorte.Faille or Sorte.Grotte or Sorte.Boss or Sorte.Coffre or Sorte.Cache or Sorte.Possible or Sorte.Talisman or Sorte.Golem or Sorte.Serrure } && !e.Id.StartsWith("Quete.") ? Visibility.Visible : Visibility.Collapsed; Cocher.Content = _c.Faits.Contains(e.Id) ? Tr("Pas fait") : Tr("C'est fait"); Lier.Visibility = autre != null ? Visibility.Visible : Visibility.Collapsed; if (autre != null) Lier.Content = autre.Marque!.Sorte == Sorte.Serrure ? Tr("Voir la serrure") : Tr("Voir le golem"); Distancer();
        if (neuve && SystemParameters.ClientAreaAnimation) Fiche.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(130)));
    }
    static void Ecrire(TextBlock t, string s) { t.Text = s; t.Visibility = s == "" ? Visibility.Collapsed : Visibility.Visible; }

    static readonly string[] Cardinaux = ["au nord", "au nord-est", "à l'est", "au sud-est", "au sud", "au sud-ouest", "à l'ouest", "au nord-ouest"];
    /// <summary>« 320 blocs au nord-est, 12 plus haut ».</summary>
    static string Situer(Vec3 de, Vec3 a)
    {
        double x = a.X - de.X, y = a.Y - de.Y, n = Math.Sqrt(x * x + y * y) / 100, h = (a.Z - de.Z) / 100; if (n < 5) return Tr("Tu y es."); int k = (int)Math.Round(Math.Atan2(y, x) / (Math.PI / 4)); string t = Trf($"À {n:N0} blocs {Tr(Cardinaux[(k + 8) % 8]).Replace('-', '\u2011')}");
        return (Math.Abs(h) >= 8 ? h > 0 ? Trf($"{t}, {h:N0} plus haut") : Trf($"{t}, {-h:N0} plus bas") : t) + ".";
    }
    void Distancer()
    {
        if (_choisie is not { } e) return; var s = _a.Situation; var p = _e.Relie ? _e.Machine.Pose : null; Ecrire(FicheDistance, p == null || s == null || s.Dedans || s.Region == "" ? "" : s.Region != De(e) ? Tr("Sur une autre carte que toi.") : Situer(p.Position, e.Position));
    }

    void FermerFiche(object s, RoutedEventArgs e) { Choisir(null); _vue.Focus(); }
    void Aller(object s, RoutedEventArgs e)
    {
        if (_choisie is { } c) _e.Trajets.Aller(c.Titre, c.Arrivee ?? c.Position);
    }
    void Revenir(object s, RoutedEventArgs e) => _e.Trajets.Revenir();
    void Guider(object s, RoutedEventArgs e) { if (_choisie is not { } c) return; if (_e.Guide.Vers?.Id == c.Id) _e.Guide.Arreter(); else { _e.Guide.Mener(c.Id, c.Titre, c.Position, De(c)); if (!_e.Relie) _e.Dire(c.Titre, Tr("La flèche apparaîtra dans le jeu.")); } }
    void Fait(object s, RoutedEventArgs e) { if (_choisie is not { } c) return; if (!_c.Faits.Remove(c.Id)) _c.Faits.Add(c.Id); _e.Garder(); Actualiser(); }
    void VoirPaire(object s, RoutedEventArgs e) { if (Paire(_choisie) is not { } x) return; Choisir(x); Actualiser(); _vue.AllerA(x.Position); }
    void ToucheRepere(object s, KeyEventArgs e) { if (e.Key == Key.Enter) { Enregistrer(s, e); e.Handled = true; } }
    void Enregistrer(object s, RoutedEventArgs e)
    {
        if (_choisie is not { } c || _region == null) return; string n = NomRepere.Text.Trim(); var l = _e.Preferences.Reperes; var r = c.Repere;
        if (r != null) { if (n == "") return; r.Nom = n; } else l.Add(r = new Repere { Nom = n != "" ? n : Trf($"Repère {l.Count + 1}"), X = c.Position.X, Y = c.Position.Y, Z = c.Position.Z, Region = _region.Nom });
        _e.Garder(); _ici = null; Refaire(); Choisir(_fixes.FirstOrDefault(x => ReferenceEquals(x.Repere, r))); _calques[^1].Visible = true; Actualiser(); _vue.Focus();
    }
    void Supprimer(object s, RoutedEventArgs e) { if (_choisie?.Repere is not { } r || !Aides.Confirme(Jeter)) return; _e.Preferences.Reperes.Remove(r); _e.Garder(); if (_e.Guide.Vers?.Id == _choisie.Id) _e.Guide.Arreter(); Choisir(null); Refaire(); }

    // ---------------------------------------------------------------- chercher
    /// <summary>Montre un repère, sur sa carte.</summary>
    void Voir(Epingle e) { _vue.Suivre = false; if (_a.Plan!.Regions.FirstOrDefault(r => r.Nom == De(e)) is { } r) Montrer(r); Choisir(e); Actualiser(); _vue.AllerA(e.Position, 2.6); }

    void Chercher(object s, TextChangedEventArgs e)
    {
        string q = Cherche.Text.Trim(); bool rien = q == ""; Choix.Visibility = rien ? Visibility.Visible : Visibility.Collapsed; if (rien || _a.Plan is not { } p) { Resultats.Visibility = Rien.Visibility = Visibility.Collapsed; return; }
        var moi = _e.Relie && _a.Situation is { Dedans: false } x && _e.Machine.Pose is { } v ? (x.Region, v.Position) : ((string Region, Vec3 Position)?)null; string cherche = Aides.Simple(q); string Carte(string n) => n == _region?.Nom ? "" : p.Regions.FirstOrDefault(r => r.Nom == n)?.Titre ?? "";
        double Loin(string region, Vec3 pos) => moi is { } m && m.Region == region ? m.Position.Distance(pos) / 100 : 1e6; int Rang(string titre) { string t = Aides.Simple(titre); return t.StartsWith(cherche) ? 0 : t.Contains(" " + cherche) ? 1 : 2; }
        var l = p.Zones.Where(z => Aides.Contient(z.Titre, q)).Select(z => (Rang: Rang(z.Titre) - 1, Loin: 0.0, T: new Trouve(z.Titre, Joindre(Tr("Contrée"), Carte(Region.De(z.Nom))), "boussole", null, z.Position, Region.De(z.Nom))))
            .Concat(_fixes.Concat(_vives).Where(x => Aides.Contient($"{x.Titre} {Genre(x)} {x.Calque.Nom} {NomDe(x.Zone)} {x.Detail} {Etat(x).Texte}", q)).Select(x => { double d = Loin(De(x), x.Position); return (Rang: Rang(x.Titre), Loin: d, T: new Trouve(x.Titre, Joindre(x.Ouvert && x.Marque is { Point.Length: > 0 } k && _a.Situation?.Ouverts.TryGetValue(k.Point, out var dans) == true ? p.Interieur(dans) : "", NomDe(x.Zone) is { Length: > 0 } z ? z : Genre(x), d < 1e6 ? Trf($"{d:N0} blocs") : Carte(De(x))), x.Icone != "" ? x.Icone : x.Calque.Icone, x, x.Position, De(x))); }))
            .OrderBy(x => x.Rang).ThenBy(x => x.Loin).ThenBy(x => x.T.Titre, NumeriqueParNom).Take(60).Select(x => x.T).ToList();
        Resultats.ItemsSource = l; Resultats.SelectedIndex = l.Count > 0 ? 0 : -1; Resultats.Visibility = l.Count > 0 ? Visibility.Visible : Visibility.Collapsed; Rien.Visibility = l.Count > 0 ? Visibility.Collapsed : Visibility.Visible; if (l.Count > 0) Resultats.ScrollIntoView(l[0]);
    }
    /// <summary>« Donjon 2 » avant « Donjon 10 ».</summary>
    static readonly IComparer<string> NumeriqueParNom = Comparer<string>.Create((a, b) => { string x = a.TrimEnd("0123456789".ToCharArray()), y = b.TrimEnd("0123456789".ToCharArray()); int c = string.Compare(x, y, StringComparison.CurrentCultureIgnoreCase); return c != 0 ? c : (a.Length - x.Length, b.Length - y.Length) is ( > 0 and < 9, > 0 and < 9) ? int.Parse(a[x.Length..]).CompareTo(int.Parse(b[y.Length..])) : a.Length.CompareTo(b.Length); });

    void ToucheCherche(object s, KeyEventArgs e)
    {
        int n = Resultats.Items.Count; if (e.Key is Key.Down or Key.Up && n > 0) { Resultats.SelectedIndex = Math.Clamp(Resultats.SelectedIndex + (e.Key == Key.Down ? 1 : -1), 0, n - 1); Resultats.ScrollIntoView(Resultats.SelectedItem); e.Handled = true; }
        else if (e.Key == Key.Enter) { Ouvrir(Resultats.SelectedItem as Trouve); e.Handled = true; }
    }
    void ChoisirResultat(object s, MouseButtonEventArgs e) { if ((e.OriginalSource as FrameworkElement)?.DataContext is Trouve t) Ouvrir(t); }
    void Ouvrir(Trouve? t)
    {
        if (t == null) return; if (t.Epingle is { } e) { Voir(e); _vue.Focus(); return; }
        _vue.Suivre = false; if (_a.Plan!.Regions.FirstOrDefault(r => r.Nom == t.Region) is { } r) Montrer(r); Choisir(null); _vue.AllerA(t.Position, 1.1); _vue.Focus();
    }
    void Vider(object s, RoutedEventArgs e) { Cherche.Text = ""; Cherche.Focus(); }
    /// <summary>Ctrl + F sur la carte.</summary>
    public void Focaliser() { if (Volet.Visibility != Visibility.Visible) Plier(false); Cherche.Focus(); Cherche.SelectAll(); }

    /// <summary>Échap referme, dans l'ordre : la recherche, la fiche, la carte en grand. Faux s'il n'y avait rien à refermer.</summary>
    public bool Echap()
    {
        if (Cherche.Text != "") { Cherche.Text = ""; _vue.Focus(); return true; } if (_choisie != null) { Choisir(null); _vue.Focus(); return true; } if (_f.PleinCadre) { _f.PleinCadre = false; return true; } if (Cherche.IsKeyboardFocusWithin) { _vue.Focus(); return true; } return false;
    }

    // ---------------------------------------------------------------- filtres
    void Garder() { _c.Caches = _calques.Where(c => !c.Visible).Select(c => c.Cle).ToList(); _e.Garder(); Actualiser(); }
    void Filtrer(object s, RoutedEventArgs e) => Garder();
    void Tous(object s, RoutedEventArgs e) { foreach (var c in _calques) c.Visible = true; Garder(); }
    void Aucun(object s, RoutedEventArgs e) { foreach (var c in _calques) c.Visible = false; Garder(); }
    void Seul(object s, MouseButtonEventArgs e)
    {
        if ((s as FrameworkElement)?.DataContext is not Calque k) return; bool seul = _calques.All(c => c.Visible == (c == k)); foreach (var c in _calques) c.Visible = seul || c == k; Garder(); e.Handled = true;
    }
    void Survoler(object s, MouseEventArgs e) { if ((s as FrameworkElement)?.DataContext is Calque { Visible: true } c) _vue.Accent = c; }
    void Quitter(object s, MouseEventArgs e) => _vue.Accent = null;
    void Options(object s, RoutedEventArgs e) { _c.Ouverts = OptOuverts.IsChecked == true; _c.SansFaits = OptFaits.IsChecked == true; _c.Inexplore = OptBrume.IsChecked == true; _e.Garder(); Actualiser(); }

    void Plier(bool plie) { Volet.Visibility = plie ? Visibility.Collapsed : Visibility.Visible; Deplier.Visibility = plie ? Visibility.Visible : Visibility.Collapsed; _vue.Reserve = plie ? 0 : 280; Orage.Margin = new Thickness(plie ? 66 : 294, 14, 0, 0); }
    void Replier(object s, RoutedEventArgs e) { bool plie = Volet.Visibility == Visibility.Visible; if (plie) Cherche.Text = ""; Plier(plie); _c.Volet = !plie; _e.Garder(); _vue.Focus(); }

    void ToutDecocher(object s, RoutedEventArgs e) { if (!Aides.Confirme(Oublier)) return; _c.Faits.Clear(); _e.Garder(); Actualiser(); }
    void OuvrirOptions(bool oui) { OptionsCarte.Visibility = oui ? Visibility.Visible : Visibility.Collapsed; PlisSens.Text = oui ? "\u25B4" : "\u25BE"; }
    void PlierOptions(object s, RoutedEventArgs e) { OuvrirOptions(_c.Options = !_c.Options); _e.Garder(); }

    // ---------------------------------------------------------------- outils
    void Suivi() { Moi.Tag = _vue.Suivre ? "on" : null; _c.Suivre = _vue.Suivre; }
    void Recentrer(object? s, RoutedEventArgs? e)
    {
        if (_vue.Suivre) { _vue.Suivre = false; return; } if (!_e.Relie || _a.Situation is not { } x) { _e.Dire(Tr("Carte"), Tr("Lance le jeu pour voir où tu es."), false); return; }
        string ici = x.Dedans ? _porte?.Region ?? "" : x.Region; if (_a.Plan?.Regions.FirstOrDefault(r => r.Nom == ici) is not { } r) { _e.Dire(Tr("Carte"), Tr("Tu es dans un endroit que les cartes du jeu ne montrent pas."), false); return; }
        Montrer(r); Battre(); if (_vue.Echelle < 1.2) _vue.AllerA(_porte?.Position ?? _e.Machine.Pose?.Position ?? default, 1.6); _vue.Suivre = true;
    }
    void Zoomer(object s, RoutedEventArgs e) => _vue.Zoomer(1.6); void Dezoomer(object s, RoutedEventArgs e) => _vue.Zoomer(1 / 1.6); void ToutVoir(object s, RoutedEventArgs e) => _vue.Cadrer();
    void Agrandir(object s, RoutedEventArgs e) => _f.PleinCadre = !_f.PleinCadre;
    /// <summary>La fenêtre vient de changer de cadre : la fiche laisse la place aux boutons de la fenêtre.</summary>
    public void Encadrer(bool plein) { PleinIcone.Nom = plein ? "reduire" : "agrandir"; Plein.ToolTip = plein ? Tr("Revenir à la fenêtre normale (Échap)") : Tr("Carte en grand (Échap pour revenir)"); Fiche.Margin = new Thickness(0, plein ? 62 : 14, 14, 0); }
    void ToucheVue(object s, KeyEventArgs e) { if (e.Key == Key.Home) { if (!_vue.Suivre) Recentrer(null, null); e.Handled = true; } }

#if ESSAIS
    /// <summary>Pour les essais : montre le premier repère d'une sorte sur la carte affichée.</summary>
    internal void Zoom(double z) { Choisir(null); _vue.Cadrer(false); _vue.Zoomer(z / _vue.Echelle); }
    internal void Essayer(string sorte) { if (sorte == "") return; if (_fixes.FirstOrDefault(x => x.Marque?.Sorte.ToString() == sorte && De(x) == _region?.Nom && x.Ouvert) is { } a) Voir(a); else if (_fixes.FirstOrDefault(x => x.Marque?.Sorte.ToString() == sorte && De(x) == _region?.Nom) is { } b) Voir(b); }
#endif

    void Mesurer()
    {
        double z = _vue.Echelle; int n = new[] { 1000, 500, 200, 100, 50, 20, 10, 5 }.FirstOrDefault(n => n * z <= 130, 5); RegleTrait.Width = Math.Round(n * z); RegleTexte.Text = Trf($"{n} blocs"); Regle.Visibility = _region == null ? Visibility.Collapsed : Visibility.Visible;
    }

    void Avertir()
    {
        bool vierge = _a.Prete && _a.Plan == null; Vierge.Visibility = vierge ? Visibility.Visible : Visibility.Collapsed; Volet.Opacity = _a.Plan == null ? 0 : 1; Volet.IsHitTestVisible = _a.Plan != null;
        if (vierge) { ViergeTitre.Texte = _e.Relie ? Tr("Lecture de la carte…") : Tr("La carte vient du jeu"); ViergeTexte.Text = _e.Relie ? _a.Avis : Tr("Ouvre le jeu une première fois avec ton personnage. Le trainer recopie sa carte, puis la garde sur ton PC : elle s'ouvrira ensuite même sans le jeu."); }
        string t = vierge ? "" : _a.Avis != "" ? _a.Avis : _a is { Prete: true, Complete: false } && !_e.Relie ? Tr("Il manque des images : elles viendront quand le jeu sera ouvert.") : ""; Travail.Visibility = t == "" ? Visibility.Collapsed : Visibility.Visible; TravailTexte.Text = _a.Part < 0 ? t : $"{t}  {_a.Part:P0}"; TravailPiste.Visibility = _a.Part < 0 ? Visibility.Collapsed : Visibility.Visible; TravailPart.Width = 240 * Math.Clamp(_a.Part, 0, 1);
    }
}
