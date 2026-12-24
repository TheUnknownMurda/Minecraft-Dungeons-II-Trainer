using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DungeonsTrainer.Interface;

namespace DungeonsTrainer;

public static class Programme
{
    [STAThread]
    public static int Main(string[] args)
    {
#if ESSAIS
        if (args is ["--langue", var l, ..]) { Choisir(l); args = args[2..]; }
        if (args.Length > 1 && args[0] == "--essai") return Essais.Lancer(args);
        if (args.Length > 1 && args[0] == "--rendu") return Rendu.Lancer(args);
        if (args.Length > 0 && args[0] == "--sansjeu") { Moteur.Machine.Processus = "aucun jeu"; return Ouvrir(); }
        if (args.Length > 1 && args[0] == "--fenetre") return Ouvrir(f => EssaiFenetre.Suivre(f, args[1]));
        if (args.Length > 1 && args[0] == "--carte") return Ouvrir(f => EssaiFenetre.Carte(f, args[1], args[2..]));
#endif
        return Ouvrir();
    }

    static int Ouvrir(Action<Fenetre>? suite = null)
    {
        using var seul = new Mutex(true, "MinecraftDungeonsIITrainer", out bool premier); if (!premier) { Reveiller(); return 0; }
        var app = Application(); var f = new Fenetre(); var m = EtatApp.Instance.Machine;
        app.DispatcherUnhandledException += (_, e) => { Noter(e.Exception); EtatApp.Instance.Dire(Tr("Erreur"), e.Exception.Message, false); e.Handled = true; };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Noter(e.ExceptionObject as Exception);
        app.MainWindow = f; using var fermer = new EventWaitHandle(false, EventResetMode.AutoReset, "MinecraftDungeonsIITrainer.Fermer");     // signalé par l'installateur avant une mise à jour
        ThreadPool.RegisterWaitForSingleObject(fermer, (_, _) => f.Dispatcher.BeginInvoke(f.Close), null, -1, true);
        if (suite != null) f.ContentRendered += (_, _) => suite(f); _ = PageSauvegardes.CopieDuJour(); m.Demarrer(); app.Run(f); m.Dispose(); return 0;
    }

    public static Application Application() { var a = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose }; a.Resources = new Styles(); return a; }

    /// <summary>Une seule fenêtre à la fois : on ramène celle qui existe.</summary>
    static void Reveiller()
    {
        foreach (var p in System.Diagnostics.Process.GetProcessesByName(System.Diagnostics.Process.GetCurrentProcess().ProcessName))
            if (p.Id != Environment.ProcessId && p.MainWindowHandle != 0) { if (Moteur.Natif.IsIconic(p.MainWindowHandle)) Moteur.Natif.ShowWindow(p.MainWindowHandle, 9); Moteur.Natif.SetForegroundWindow(p.MainWindowHandle); }
    }

    static void Noter(Exception? e)
    {
        try { File.AppendAllText(Path.Combine(Preferences.Dossier, "errors.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {e}\n\n"); } catch { }
    }
}

#if ESSAIS
/// <summary>Dessine chaque page dans une image, hors de l'écran, pour contrôler l'interface.</summary>
static class Rendu
{
    public static int Lancer(string[] a)
    {
        string dossier = a[1]; Directory.CreateDirectory(dossier); Manquants.Clear(); bool relie = a.Contains("relie"); double l = 1240, h = 820; foreach (var x in a) if (x.Split('x') is [var p, var q] && double.TryParse(p, out double pl) && double.TryParse(q, out double qh)) { l = pl; h = qh; }
        var app = Programme.Application(); var e = EtatApp.Instance; var f = new Fenetre(true) { WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = 0, ShowActivated = false, ShowInTaskbar = false, Width = l, Height = h };
        f.Show(); SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(f.Dispatcher));
        if (relie)
        {
            e.Etat = Moteur.Etat.EnJeu; e.Perso = new(7, 64, 100, 80, 100, 15, 12480, 3, 2, 1919, 3000, default);
            foreach (var id in new[] { "invincible", "roulades", "un_coup", "geler", "hud" }) e.Liste[id].Charger("1");
            foreach (var (id, v) in new[] { ("vitesse", "2.2"), ("degats_subis", "0.5"), ("degats", "40"), ("xp", "25"), ("zoom", "6500"), ("vue", "1"), ("moment", "3"), ("vitesse_ennemis", "0.4") }) e.Liste[id].Charger(v);
            ((Mods.Compteur)e.Liste["emeraudes"]).Actuel = 12480; ((Mods.Compteur)e.Liste["pierres"]).Actuel = 24; ((Mods.Compteur)e.Liste["points"]).Actuel = 3; if (a.Contains("erreur")) e.Liste["marchand"].Erreur = "Exemple de message d'erreur affiché sous un mod.";
        }
        if (a.FirstOrDefault(x => x.StartsWith("carte=")) is { } sit)
        {
            var o = new System.Text.Json.JsonSerializerOptions { IncludeFields = true }; e.Page = e.Pages.First(p => p.Nom == "Carte"); Photo(f, Path.Combine(dossier, "Carte sans le jeu.png"), 700);
            Atlas.Instance.Simuler(System.Text.Json.JsonSerializer.Deserialize<Moteur.Situation>(File.ReadAllText(sit[6..]), o)!, new(new(14743, 59947, 1912), 16, 46, 52, 1)); Photo(f, Path.Combine(dossier, "Carte.png"), 700);
            var c = (PageCarte)f.Contenu.Content; if (!a.Contains("gestes")) foreach (var (nom, id) in new[] { ("donjon", "Donjon"), ("quête", "Quete"), ("tempête", "Tempete"), ("station", "Station"), ("coffre caché", "Cache"), ("coffre possible", "Possible"), ("golem", "Golem"), ("générateur", "Generateur"), ("talisman", "Talisman") }) { c.Essayer(id); Photo(f, Path.Combine(dossier, $"Carte {nom}.png"), 700); }
            c.Cherche.Text = "ravin"; Photo(f, Path.Combine(dossier, "Carte recherche.png"), 500); c.Cherche.Text = ""; f.PleinCadre = true; Photo(f, Path.Combine(dossier, "Carte en grand.png"), 600); f.PleinCadre = false;
            if (a.Contains("gestes")) { File.WriteAllLines(Path.Combine(dossier, "gestes.txt"), c.Eprouver(Atlas.Instance.Situation!)); f.Close(); app.Shutdown(); e.Machine.Dispose(); return 0; }
            foreach (int k in new[] { 1, 2 }) { c.Cartes.SelectedIndex = k; Photo(f, Path.Combine(dossier, $"Carte {k}.png"), 600); } c.Cartes.SelectedIndex = 0; c.Essayer(""); c.Zoom(.9); Photo(f, Path.Combine(dossier, "Carte moyenne.png"), 600);
            var g = new Canvas { Width = 2 * 720, Height = 420, Background = System.Windows.Media.Brushes.DarkOliveGreen }; (System.Windows.Vector?, string, string)[] vues = [(new(.8, -.45), "Donjon 14", "320 blocs"), (null, "Le silence à Petit hurlement", "Sors d'abord d'ici")];
            for (int i = 0; i < 2; i++) { var b = new Boussole.Aiguille { Width = 720, Height = 420 }; b.Montrer(vues[i].Item1, vues[i].Item2, vues[i].Item3); Canvas.SetLeft(b, i * 720); g.Children.Add(b); } var w = new Window { Content = g, SizeToContent = SizeToContent.WidthAndHeight, WindowStyle = WindowStyle.None, Left = -4000, ShowInTaskbar = false, ShowActivated = false }; w.Show(); Photo(w, Path.Combine(dossier, "Guide.png"), 300); w.Close();
        }
        if (a.Contains("enligne")) { Task.Run(() => e.Machine.SimulerHote(false)).Wait(); e.Perso = e.Perso! with { Joueurs = 3 }; }
        if (a.Contains("reel")) { e.Machine.SansBordure = false; e.Machine.Demarrer(); var t = System.Diagnostics.Stopwatch.StartNew(); while (!e.Relie && t.ElapsedMilliseconds < 8000) f.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); }
        var pages = a.Skip(2).Where(x => e.Pages.Any(p => p.Nom == x)).ToArray(); if (pages.Length == 0) pages = e.Pages.Select(p => p.Nom).ToArray();
        foreach (var n in pages) { e.Page = e.Pages.First(p => p.Nom == n); Photo(f, Path.Combine(dossier, n + ".png"), a.Contains("reel") ? 1500 : 350); }
        if (a.Contains("recherche")) { e.Recherche = Francais ? "vie" : "health"; Photo(f, Path.Combine(dossier, "Recherche.png")); }
        if (a.Contains("reel") && f.Contenu.Content is not null)
        {
            e.Page = e.Pages.First(p => p.Nom == "Objets"); Photo(f, Path.Combine(dossier, "Objets.png"), 300); var o = (PageObjets)f.Contenu.Content; o.Liste.SelectedIndex = 12; Photo(f, Path.Combine(dossier, "Objets fiche.png"), 300); o.ModeSac.IsChecked = true; Photo(f, Path.Combine(dossier, "Objets sac.png"), 900); o.Liste.SelectedIndex = 1; Photo(f, Path.Combine(dossier, "Objets sac fiche.png"), 300);
            e.Page = e.Pages.First(p => p.Nom == "Voyage"); var v = (PageVoyage)f.Contenu.Content; v.Modes.SelectedIndex = 1; Photo(f, Path.Combine(dossier, "Voyage lieux.png"), 300); v.Modes.SelectedIndex = 2; Photo(f, Path.Combine(dossier, "Voyage repères.png"), 300);
        }
        if (a.Contains("radar"))
        {
            var r = new Radar.Ecran { Width = 208, Height = 208 }; r.Montrer([new(.3, -.4, Mods.GenreEcho.Ennemi), new(-.5, -.2, Mods.GenreEcho.Ennemi), new(-.1, .6, Mods.GenreEcho.Ennemi), new(.7, .3, Mods.GenreEcho.Coffre), new(-.25, .2, Mods.GenreEcho.Objet), new(.05, -.75, Mods.GenreEcho.Objet)]);
            var s = new Surimpression(); var pile = new StackPanel { Width = 420, Margin = new Thickness(0, 14, 0, 0) }; foreach (var (t, d, b) in new[] { (Tr("Invincible"), Tr("activé"), true), (Tr("Vol"), Tr("désactivé"), false), (Tr("Éliminer les ennemis proches"), Tr("4 ennemis éliminés"), true) }) pile.Children.Add(Surimpression.Creer(t, d, b));
            var fond = new StackPanel { Background = Brushes.DarkOliveGreen, Orientation = Orientation.Horizontal }; fond.Children.Add(r); fond.Children.Add(pile); f.Content = fond; Photo(f, Path.Combine(dossier, "Radar.png"), 500); s.Close();
        }
        File.WriteAllLines(Path.Combine(dossier, "à traduire.txt"), Manquants); f.Close(); app.Shutdown(); e.Machine.Dispose(); return 0;
    }

    internal static void Photo(Window f, string fichier, int delai = 350)
    {
        var t = System.Diagnostics.Stopwatch.StartNew(); while (t.ElapsedMilliseconds < delai) f.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        var c = (FrameworkElement)f.Content; var b = new RenderTargetBitmap((int)c.ActualWidth, (int)c.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        var v = new DrawingVisual(); using (var d = v.RenderOpen()) { d.DrawRectangle(f.Background, null, new Rect(0, 0, c.ActualWidth, c.ActualHeight)); d.DrawRectangle(new VisualBrush(c) { Stretch = Stretch.None }, null, new Rect(0, 0, c.ActualWidth, c.ActualHeight)); }
        b.Render(v); var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(b)); using var s = File.Create(fichier); p.Save(s);
    }
}
#endif
