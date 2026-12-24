using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using DungeonsTrainer.Moteur;

namespace DungeonsTrainer.Interface;

/// <summary>Contrôle des gestes et des choix de la carte, sans le jeu : chaque geste passe par le même chemin que la souris.</summary>
public partial class PageCarte
{
    void Laisser(int ms) { var t = Stopwatch.StartNew(); do Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); while (t.ElapsedMilliseconds < ms); }
    static double Ecart((double X, double Y) a, (double X, double Y) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
    static void Presser(Button b) => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, b));
    static IEnumerable<T> Dans<T>(DependencyObject o) where T : DependencyObject { for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { var c = VisualTreeHelper.GetChild(o, i); if (c is T t) yield return t; foreach (var x in Dans<T>(c)) yield return x; } }

    internal List<string> Eprouver(Situation s0)
    {
        var l = new List<string>(); int ratés = 0; void Dire(bool ok, string quoi) { l.Add($"{(ok ? "ok   " : "RATÉ ")} {quoi}"); if (!ok) ratés++; }
        var v = _vue; var p0 = new Vec3(14743, 59947, 1912); int temps = 100; void Glisser(Point de, Vector u, int pas = 12, int attente = 12, bool lance = false) { v.Appuyer(de, 1, temps); for (int i = 1; i <= pas; i++) { v.Bouger(de + u * i / pas, temps += attente); Laisser(6); } if (!lance) temps += 200; v.Lacher(de + u, temps += lance ? 4 : 0); }
        _c.Faits.Clear(); _c.Ouverts = _c.SansFaits = _c.Inexplore = false; OptOuverts.IsChecked = OptFaits.IsChecked = OptBrume.IsChecked = false; _e.Preferences.Reperes.Clear(); Tous(null!, null!); Refaire(); Montrer(_a.Plan!.Regions.First(r => r.Nom == "Overworld")); Choisir(null); Laisser(200);
        double l0 = v.ActualWidth, h0 = v.ActualHeight; var centre = new Point((l0 + v.Reserve) / 2, h0 / 2);

        // glisser
        v.Suivre = false; v.AllerA(p0, 1.5, false); Laisser(120); var prise = new Point(700, 300); var tenu = v.Bloc(prise); Glisser(prise, new(-180, 90)); Laisser(60); Dire(Ecart(tenu, v.Bloc(prise + new Vector(-180, 90))) < 1.2, $"glisser : le point tenu reste sous la souris (écart {Ecart(tenu, v.Bloc(prise + new Vector(-180, 90))):0.00} bloc)");
        var a0 = v.Bloc(centre); Laisser(250); Dire(Ecart(a0, v.Bloc(centre)) < .01, "relâcher après une pause : la carte ne repart pas"); Glisser(prise, new(-200, 0), 8, 8, true); var a1 = v.Bloc(centre); Laisser(1500); var a2 = v.Bloc(centre); Laisser(300); Dire(Ecart(a1, a2) > 20 && Ecart(a2, v.Bloc(centre)) < .01, $"lancer : la carte glisse encore de {Ecart(a1, a2):0} blocs puis s'arrête");

        // zoomer
        foreach (var (ou, f) in new[] { (new Point(640, 200), 1.28 * 1.28), (new Point(1000, 500), 1 / 1.28) }) { var b = v.Bloc(ou); double z = v.Echelle; v.Zoomer(f, ou); Laisser(700); Dire(Ecart(b, v.Bloc(ou)) < 1.5 / v.Echelle && Math.Abs(v.Echelle / (z * f) - 1) < .01, $"molette : échelle {z:0.00} > {v.Echelle:0.00}, l'endroit visé ne bouge pas (écart {Ecart(b, v.Bloc(ou)):0.00} bloc)"); }
        for (int i = 0; i < 40; i++) v.Zoomer(1.6); Laisser(900); double max = v.Echelle; for (int i = 0; i < 60; i++) v.Zoomer(1 / 1.6); Laisser(1100); double min = v.Echelle; v.Cadrer(false); Laisser(100); Dire(max is > 13 and < 15 && min > .05 && min <= v.Echelle, $"limites du zoom : {min:0.00} à {max:0.00} (toute la carte : {v.Echelle:0.00})");
        var pins = _fixes.Where(e => De(e) == _region!.Nom).ToList(); Dire(pins.All(e => v.Ou(e) is var o && o.X > v.Reserve && o.X < l0 && o.Y > 0 && o.Y < h0), $"voir toute la carte : les {pins.Count} repères tiennent dans la partie libre");
        var vide = Enumerable.Range(0, 400).Select(i => new Point(520 + i * 37 % 640, 40 + i * 53 % 560)).First(p => pins.All(e => (v.Ou(e) - p).Length > 30)); { double z = v.Echelle; v.Appuyer(vide, 2, temps); Laisser(700); Dire(Math.Abs(v.Echelle / z - 2) < .02, "double-clic dans le vide : zoom doublé"); }

        // choisir
        var cible = pins.First(e => e.Marque!.Sorte == Sorte.Donjon); v.AllerA(cible.Position, 4, false); Laisser(150); v.Appuyer(v.Ou(cible), 1, temps); v.Lacher(v.Ou(cible), temps); Dire(_choisie == cible && Fiche.Visibility == Visibility.Visible && FicheTitre.Text == cible.Titre, $"clic sur un repère : fiche « {FicheTitre.Text} » {FicheEtatTexte.Text}");
        v.AllerA(cible.Position, 4, false); Laisser(100); Dire((v.Ou(cible) - centre).Length < 1.5, "aller à un lieu : il arrive au milieu de la partie libre"); v.Bouger(v.Ou(cible) + new Vector(4, 4), temps); Laisser(80); Dire(v.Cursor == Cursors.Hand, "survol : curseur main"); v.Bouger(new Point(520, 640), temps);
        Vec3? Sol(Point p) { var (x, y) = v.Bloc(p); return _region!.Poser(_a.Terrain(_region.Nom)!, _region.Situer(x, y)); }
        var libre = Enumerable.Range(0, 900).Select(i => new Point(520 + i * 37 % 380, 40 + i * 53 % 560)).First(p => _fixes.All(e => (v.Ou(e) - p).Length > 60) && Sol(p) is { } q && Ecart(_region!.Projeter(q), v.Bloc(p)) < .72); v.Appuyer(libre, 1, temps); v.Lacher(libre, temps); Dire(_choisie == null && Fiche.Visibility == Visibility.Collapsed, "clic dans le vide : fiche fermée");

        // poser, renommer, supprimer un repère
        v.Designer(libre); var (bx, by) = v.Bloc(libre); var sol = Sol(libre)!.Value; Dire(_choisie?.Id == "ici" && _choisie.Position == sol && Ecart(_region!.Projeter(sol), (bx, by)) < .72, $"clic droit : point choisi sur le bloc visé (écart {Ecart(_region!.Projeter(sol), (bx, by)):0.00}), debout à {sol.Z / 100:0} de haut"); NomRepere.Text = "Essai"; Enregistrer(null!, null!); Laisser(80);
        var r0 = _e.Preferences.Reperes.SingleOrDefault(); Dire(r0 is { Nom: "Essai", Region: "Overworld" } && r0.Z == sol.Z && _choisie?.Repere == r0 && _ici == null, "enregistrer : repère gardé et choisi"); NomRepere.Text = "Autre"; Enregistrer(null!, null!); Dire(_e.Preferences.Reperes.Single().Nom == "Autre" && FicheTitre.Text == "Autre", "renommer");
        Supprimer(Jeter, null!); bool attend = _e.Preferences.Reperes.Count == 1; Choisir(cible); Choisir(_fixes.Last()); Supprimer(Jeter, null!); Dire(attend && _e.Preferences.Reperes.Count == 1, "supprimer demande confirmation, et l'oublie si on choisit autre chose"); Supprimer(Jeter, null!); Dire(_e.Preferences.Reperes.Count == 0 && _choisie == null, "supprimer, confirmé");

        // là où l'on ne peut pas se poser
        { string mot = ""; void Noter(string a, string b, bool c) => mot = b; _e.Message += Noter; var t = _a.Terrain(_region!.Nom)!; var (nx, ny) = Enumerable.Range(0, 4000).Select(i => (X: 20.5 + i * 97 % (_region.Cote - 40), Y: 20.5 + i * 61 % (_region.Cote - 40))).First(p => t.Pres(p.X, p.Y) == null); Choisir(null); v.AllerA(_region.Situer(nx, ny), 4, false); Laisser(120); v.Designer(centre); _e.Message -= Noter; Dire(_choisie == null && mot == Tr("On ne peut se poser nulle part par ici."), "clic droit hors du monde : c'est dit, rien n'est choisi"); }

        // coffres tirés au sort, golems et serrures, tempête, options
        Tous(null!, null!); var tires = _fixes.Where(e => e.Marque!.Sorte == Sorte.Possible && _a.Tirages.ContainsKey(e.Id)).ToList(); int pleins = tires.Count(e => !e.Vide); Dire(pleins > 0 && pleins < tires.Count && tires.All(e => e.Calque.Cle == (e.Vide ? "possibles" : "coffres")), $"tirage de la partie : {tires.Count} endroits connus, {pleins} coffres, {tires.Count - pleins} pots");
        { var golem = _fixes.First(e => e.Marque!.Sorte == Sorte.Golem); Voir(golem); Laisser(1100); bool a = Lier.IsVisible && v.Liee != null; string d1 = FicheDetail.Text; Presser(Lier); Laisser(1100); bool b = _choisie?.Marque?.Sorte == Sorte.Serrure && (v.Ou(_choisie) - centre).Length < 2; string d2 = FicheDetail.Text; Presser(Lier); Laisser(1100); Dire(a && b && _choisie == golem && _fixes.Where(e => e.Marque!.Sorte is Sorte.Golem or Sorte.Serrure).All(e => Paire(Paire(e)) == e), $"golem, sa serrure, puis retour : « {d1} » « {d2} »"); }
        if (EnCours(_a.Plan!) is { } orage) { Montrer(_a.Plan!.Regions.First(r => r.Nom == Region.De(orage))); _calques.First(c => c.Cle == "generateurs").Visible = false; Garder(); var g = v.Epingles.Where(e => e.Marque?.Sorte == Sorte.Generateur).ToList(); Dire(g.Count > 0 && g.All(e => e.Marque!.Zone == orage), $"tempête en cours : ses {g.Count} générateurs se montrent, pas les autres"); Tous(null!, null!); } else l.Add("       (aucune tempête en ce moment : générateurs non essayés)");
        Montrer(_a.Plan!.Regions.First(r => r.Nom == "Overworld"));
        Choisir(cible); Fait(null!, null!); Choisir(null); { bool a = Oublier.Visibility == Visibility.Visible; ToutDecocher(null!, null!); bool b = _c.Faits.Count == 1; ToutDecocher(null!, null!); Dire(a && b && _c.Faits.Count == 0 && Oublier.Visibility == Visibility.Collapsed && _fixes.All(e => e.Id != cible.Id || !e.Fait), "tout décocher demande confirmation, puis oublie tout"); }
        { bool a = OptionsCarte.IsVisible; Presser(Plis); Laisser(60); bool b = OptionsCarte.IsVisible && _c.Options; Presser(Plis); Laisser(60); Dire(!a && b && !OptionsCarte.IsVisible && !_c.Options, "options : dépliées, repliées"); }
        { OptVoile.IsChecked = true; bool a = _e.Liste.Devoilee.Allume; _e.Liste.Devoilee.Allume = false; Dire(a && OptVoile.IsChecked == false, "dévoiler la carte du jeu : la case et le mod vont ensemble"); }
        v.AllerA(cible.Position, 4, false); Laisser(120); pins = _fixes.Where(e => De(e) == _region!.Nom).ToList();

        // filtres
        int tout = v.Epingles.Count; var coffres = _calques.First(c => c.Cle == "coffres"); coffres.Visible = false; Garder(); Dire(v.Epingles.All(e => e.Calque != coffres) && _c.Caches.SequenceEqual(["coffres"]), "cacher une famille"); Aucun(null!, null!); Dire(v.Epingles.All(e => e.Calque == Calque.DuJeu), $"rien : il ne reste que ce que le jeu signale ({v.Epingles.Count})"); Tous(null!, null!); Dire(v.Epingles.Count == tout, $"tout : {tout} repères");
        Choisir(cible); Fait(null!, null!); _c.SansFaits = true; Actualiser(); bool Montre() => v.Epingles.Any(e => e.Id == cible.Id); bool garde = Montre(); Choisir(null); Actualiser(); Dire(garde && !Montre() && _fixes.First(e => e.Id == cible.Id).Fait, "fait : caché, sauf tant que sa fiche est ouverte"); _c.Faits.Clear(); _c.SansFaits = false; Actualiser();
        _c.Ouverts = true; Actualiser(); var d = v.Epingles.Where(e => e.Calque.Cle is "donjons" or "failles").ToList(); int attendu = pins.Count(e => e.Calque.Cle is "donjons" or "failles" && s0.Ouverts.ContainsKey(e.Marque!.Point) && !s0.Fermes.Contains(e.Id)); Dire(d.Count == attendu && attendu > 0 && d.All(e => e.Aspect == Aspect.Ouvert), $"donjons ouverts seulement : {d.Count} sur {pins.Count(e => e.Calque.Cle is "donjons" or "failles")}"); _c.Ouverts = false;
        _c.Inexplore = true; Actualiser(); Laisser(80); Dire(_brume != null, "assombrir l'inexploré : brume du jeu posée"); _c.Inexplore = false; Actualiser(); Dire(_brume == null, "… et retirée");
        Dire(_calques.Where(c => !c.Vide).All(c => c.Compte != "") && _calques.Where(c => c.Vide).All(c => pins.All(e => e.Calque != c)), "familles vides cachées : " + string.Join(", ", _calques.Where(c => c.Vide).Select(c => c.Cle)));

        // chercher
        Cherche.Text = "faille 3"; var res = Resultats.Items.Cast<Trouve>().ToList(); Dire(res.Count > 0 && res[0].Titre == "Faille 3" && Choix.Visibility == Visibility.Collapsed, $"chercher « faille 3 » : {res.Count} lieux, d'abord {res.FirstOrDefault()?.Titre} ({res.FirstOrDefault()?.Sous})"); Ouvrir(res[0]); Laisser(1200); Dire(_choisie == res[0].Epingle && (v.Ou(_choisie!) - centre).Length < 2, "ouvrir un résultat : la carte s'y rend");
        Cherche.Text = "spores"; res = Resultats.Items.Cast<Trouve>().ToList(); Dire(res.Count > 0 && res[0].Epingle == null, $"chercher « spores » : {res.FirstOrDefault()?.Titre} ({res.FirstOrDefault()?.Sous})"); Ouvrir(res[0]); Laisser(900); Dire(_region!.Nom == res[0].Region && _choisie == null, $"ouvrir une contrée d'une autre carte : {_region.Titre}"); Cherche.Text = "zzz"; Dire(Rien.Visibility == Visibility.Visible, "rien trouvé : c'est dit");
        Choisir(_fixes.First(e => De(e) == _region!.Nom)); _f.PleinCadre = true; Laisser(200); bool e1 = Echap() && Cherche.Text == "" && _choisie != null, e2 = Echap() && _choisie == null && _f.PleinCadre, e3 = Echap() && !_f.PleinCadre; Laisser(200); Dire(e1 && e2 && e3, "Échap ferme la recherche, puis la fiche, puis la carte en grand"); Focaliser(); Laisser(50);

        // suivre
        void Pose(Vec3 p, Situation s) { _a.Simuler(s, new(p, 16, 46, 52, Environment.TickCount64)); Laisser(700); }
        Montrer(_a.Plan!.Regions.First(r => r.Nom == "Overworld")); Pose(p0, s0); Recentrer(null, null); Laisser(1200); Dire(v.Suivre && (v.Ou(new Epingle { Id = "", Calque = Calque.DuJeu, Titre = "", Position = p0, X = _region!.Projeter(p0).X, Y = _region.Projeter(p0).Y }) - centre).Length < 2, "suivre : le joueur est au milieu");
        var p1 = new Vec3(p0.X + 2000, p0.Y - 1500, p0.Z); Pose(p1, s0); Dire((Place1(p1) - centre).Length < 3, $"suivre : la carte accompagne le joueur (écart {(Place1(p1) - centre).Length:0.0} px)"); Glisser(prise, new(60, 0)); Dire(!v.Suivre && !_c.Suivre, "glisser arrête le suivi"); Point Place1(Vec3 q) { var (x, y) = _region!.Projeter(q); var o = v.Bloc(default); return new((x - o.X) * v.Echelle, (y - o.Y) * v.Echelle); }
        var porte = _a.Plan.Marques.First(m => m.Sorte == Sorte.Donjon && s0.Ouverts.ContainsKey(m.Point) && Region.De(m.Zone) == "Sift"); v.Suivre = true; Pose(new(1, 2, 3), s0 with { Region = "", Zone = s0.Ouverts[porte.Point], Dedans = true }); Dire(_region!.Nom == "Sift" && v.JoueurVisible && v.Atenue && (Place1(porte.Position) - centre).Length < 3, $"dans un donjon : la carte passe au Sift, joueur à l'entrée ({porte.Titre})"); Pose(p0, s0); Dire(_region.Nom == "Overworld" && !v.Atenue, "sortie : retour à la surface");

        // guider
        Voir(cible); Guider(null!, null!); Laisser(700); Dire(_e.Guide.Actif && v.Cible is { } but && but.Distance(cible.Position) < 1 && Equals(Mener.Content, Tr("Arrêter le guide")), "guider : tracé vers le lieu choisi"); var ailleurs = _fixes.First(e => De(e) == "Sift" && e.Marque!.Sorte == Sorte.Donjon); _e.Guide.Mener(ailleurs.Id, ailleurs.Titre, ailleurs.Position, "Sift"); var (pt, mention) = _e.Guide.Etape(_a.Plan, _a.Situation); Dire(pt != null && mention != "", $"guider vers une autre carte : d'abord « {mention} »"); _e.Guide.Arreter(); Laisser(50); Dire(v.Cible == null, "arrêter le guide");

        // vitesse du dessin : zoom continu avec tout affiché
        Tous(null!, null!); v.Suivre = false; v.Cadrer(false); Laisser(300); int images = 0; var c0 = Stopwatch.StartNew(); EventHandler compte = (_, _) => images++; CompositionTarget.Rendering += compte; long t0 = Stopwatch.GetTimestamp(); for (int k = 0; k < 6; k++) { v.Zoomer(k % 2 == 0 ? 6 : 1 / 6.0, new Point(800, 330)); Laisser(420); } CompositionTarget.Rendering -= compte; double s = c0.Elapsed.TotalSeconds; Dire(images / s > 25, $"zoom continu : {images / s:0} images par seconde");
        var mesure = Stopwatch.StartNew(); for (int i = 0; i < 60; i++) v.Mesurer(); Dire(mesure.Elapsed.TotalMilliseconds / 60 < 8, $"redessiner tout : {mesure.Elapsed.TotalMilliseconds / 60:0.00} ms"); v.Cadrer(false); Laisser(200); mesure.Restart(); for (int i = 0; i < 60; i++) v.Mesurer(); Dire(mesure.Elapsed.TotalMilliseconds / 60 < 8, $"redessiner tout, carte entière : {mesure.Elapsed.TotalMilliseconds / 60:0.00} ms");
        l.Add(ratés == 0 ? $"TOUT PASSE ({l.Count})" : $"{ratés} RATÉS sur {l.Count}"); return l;
    }

    /// <summary>Gestes devant le vrai jeu : trajet=2 (« Y aller » au hasard, là où le joueur est déjà allé), fleche.</summary>
    internal async Task Essayer(string etape, Action<string> dire, Action<string> photo)
    {
        var m = _e.Machine; var p0 = m.Pose!.Position; var r = _a.Plan!.Regions.First(x => x.Nom == _a.Situation!.Region); Montrer(r); string[] v = etape.Split('=');
        if (v[0] == "trajet")
        {
            var brume = _a.Brumes.First(b => b.Region == r.Nom); var hasard = new Random(v.Length > 2 ? int.Parse(v[2]) : 7); int faits = 0; Task<Dictionary<string, byte[]>> Vues() => m.Demander(j => new Cartographe.Observateur(j).Explorees().ToDictionary(b => b.Region, b => b.Cases)); var avant = await Vues();
            bool Vu(double x, double y) { int l = (int)((brume.X1 - x) / Brume.Pas), c = (int)((y - brume.Y0) / Brume.Pas); for (int dl = -1; dl <= 1; dl++) for (int dc = -1; dc <= 1; dc++) { int a = l + dl, b = c + dc; if (a < 0 || b < 0 || a >= brume.Lignes || b >= brume.Colonnes || brume.Cases[a * brume.Colonnes + b] < 200) return false; } return true; }
            async Task<(double, double)> Arriver(Vec3 but) { var t = Stopwatch.StartNew(); int stable = 0; double d = 1e9; while (t.ElapsedMilliseconds < 15000 && stable < 6) { await Task.Delay(100); d = m.Pose!.Position.Distance(but) / 100; stable = d < 4 && _e.Etat == Moteur.Etat.EnJeu ? stable + 1 : 0; } return (d, t.Elapsed.TotalSeconds); }
            for (int i = 0; i < 3000 && faits < int.Parse(v[1]); i++)
            {
                double a = hasard.NextDouble() * Math.Tau, d = 60 + hasard.NextDouble() * 200; var but = new Vec3(p0.X + Math.Cos(a) * d * 100, p0.Y + Math.Sin(a) * d * 100, 0); if (!Vu(but.X / 100, but.Y / 100)) continue; faits++;
                _vue.Suivre = false; _vue.AllerA(but, 3, false); await Task.Delay(500); Choisir(null); var (bx, by) = r.Projeter(but); _vue.Designer(_vue.Ou(new Epingle { Id = "", Calque = Calque.DuJeu, Titre = "", Position = but, X = bx, Y = by })); if (_choisie?.Id != "ici") { dire($"  {but.X / 100:0},{but.Y / 100:0} : pas de point ({_choisie?.Titre})"); continue; }
                var sol = _choisie.Position; photo($"point {faits}"); if (Essais.Inactif() < 4) { dire("  utilisateur actif : arrêt"); break; } Aller(null!, null!); var (e, s) = await Arriver(sol); await Task.Delay(1500); var fin = m.Pose!.Position; dire($"  clic {but.X / 100:0},{but.Y / 100:0} : posé à {Math.Sqrt(Math.Pow(sol.X - but.X, 2) + Math.Pow(sol.Y - but.Y, 2)) / 100:0.0} bloc du clic, prévu à {sol.Z / 100:0.0} de haut ; arrivé en {s:0.0} s à {e:0.0} bloc, puis debout à {fin.Z / 100:0.0}, écart final {fin.Distance(sol) / 100:0.0}");
            }
            if (m.Pose!.Position.Distance(p0) < 300) { dire("  resté au départ"); return; } _e.Trajets.Aller("Départ", p0); var (e1, s1) = await Arriver(p0); await Task.Delay(1000); dire($"retour en {s1:0.0} s, à {m.Pose!.Position.Distance(p0) / 100:0.0} bloc du départ"); photo("après les trajets"); var apres = await Vues(); dire("exploration : " + string.Join(", ", apres.Select(x => $"{x.Key} {x.Value.Count(v => v > 0)} cases, {(avant.TryGetValue(x.Key, out var a0) ? x.Value.Zip(a0).Count(y => y.First != y.Second) : -1)} changées")));
        }
        else if (v[0] == "fleche")
        {
            var but = _fixes.Where(x => De(x) == r.Nom && x.Marque?.Sorte is Sorte.Station or Sorte.Donjon).OrderBy(x => Math.Abs(x.Position.Distance(p0) - 9000)).First(); Voir(but); Guider(null!, null!); Natif.SetForegroundWindow(m.FenetreDuJeu); await Task.Delay(1800); dire($"guide vers {but.Titre}, {but.Position.Distance(p0) / 100:0} blocs, jeu devant {m.JeuDevant}");
            await EssaiFenetre.Ecran(System.IO.Path.Combine(Environment.GetEnvironmentVariable("CARTE")!, "flèche.png")); _e.Guide.Arreter(); await Task.Delay(500);
        }
    }
}
