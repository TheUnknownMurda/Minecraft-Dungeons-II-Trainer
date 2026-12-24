using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using DungeonsTrainer.Interface;
using DungeonsTrainer.Mods;
using DungeonsTrainer.Moteur;

namespace DungeonsTrainer;

/// <summary>Contrôle de la vraie fenêtre devant le vrai jeu : touches, messages par-dessus le jeu, bascule, fermeture.</summary>
static class EssaiFenetre
{
    [DllImport("user32")] static extern void keybd_event(byte vk, byte scan, uint f, IntPtr extra);
    [DllImport("user32")] static extern uint MapVirtualKey(uint c, uint t);

    static async Task Touche(byte vk) { byte s = (byte)MapVirtualKey(vk, 0); keybd_event(vk, s, 0, 0); await Task.Delay(60); keybd_event(vk, s, 2, 0); await Task.Delay(500); }

    /// <summary>Image composée de l'écran du jeu : elle contient aussi les fenêtres posées dessus.</summary>
    internal static async Task Ecran(string f)
    {   // CAP : chemin d'un outil de capture « outil @UnrealWindow image diviseur » ; sans lui, pas d'images
        if (Environment.GetEnvironmentVariable("CAP") is not { Length: > 0 } outil) return;
        using var c = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(outil, $"@UnrealWindow \"{f}\" 2") { CreateNoWindow = true })!; await c.WaitForExitAsync();
    }

    static string Fenetres()
    {
        var l = new List<string>(); var nom = new char[80]; Natif.EnumWindows((x, _) => { Natif.GetWindowThreadProcessId(x, out uint p); if (p != Environment.ProcessId || !Natif.IsWindowVisible(x)) return true; Natif.GetWindowRect(x, out var r); int n = GetWindowText(x, nom, 80); l.Add($"« {new string(nom, 0, n)} » {r.G},{r.H} {r.D - r.G}x{r.B - r.H} ex {(long)Natif.GetWindowLongPtr(x, -20):x}"); return true; }, 0);
        return string.Join(" ; ", l);
    }
    [DllImport("shell32")] static extern int SHQueryUserNotificationState(out int e);
    static int Exclusif() { SHQueryUserNotificationState(out int e); return e; }
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, [Out] char[] t, int n);

    static void Tenir(byte vk, bool bas, bool etendue = false) => keybd_event(vk, (byte)MapVirtualKey(vk, 0), (bas ? 0u : 2) | (etendue ? 1u : 0), 0);

    /// <summary>Vraie barre d'espace et vraies flèches, le jeu devant.</summary>
    static async Task Clavier(EtatApp e, string dossier, Action<string> dire)
    {
        var m = e.Machine; async Task<double> Sauter(int fois)
        {
            double z0 = await m.Demander(j => j.Position().Z), max = 0; var c = System.Diagnostics.Stopwatch.StartNew(); bool bas = false;
            while (c.ElapsedMilliseconds < 2400) { long t = c.ElapsedMilliseconds; bool veut = t / 260 < fois && t % 260 < 110; if (veut != bas) Tenir(0x20, bas = veut); max = Math.Max(max, await m.Demander(j => j.Position().Z) - z0); await Task.Delay(8); }
            if (bas) Tenir(0x20, false); return max;
        }
        double s1 = await Sauter(4); e.Liste["sauts"].Declencher(); double s2 = await Sauter(4); e.Liste["sauts"].Eteindre(); dire($"Espace quatre fois : hauteur {s1:0} sans le mod, {s2:0} avec");

        e.Liste["camera_clavier"].Declencher(); Task<Vec3> O() => m.Demander(j => j.Orientation); Task<float> D() => m.Demander(j => j.ZoomActuel);
        async Task<double> Tourner(int ms)
        {   // plus grand retour en arrière observé pendant que la flèche est tenue
            Tenir(0x27, true, true); var c = System.Diagnostics.Stopwatch.StartNew(); double avant = (await O()).Y, recul = 0; while (c.ElapsedMilliseconds < ms) { double y = (await O()).Y, d = y - avant; if (d > 180) d -= 360; if (d < -180) d += 360; recul = Math.Max(recul, d); avant = y; await Task.Delay(5); }
            Tenir(0x27, false, true); await Task.Delay(250); return recul;
        }
        var o0 = await O(); float d0 = await D(); double r1 = await Tourner(500); var o1 = await O(); double r2 = await Tourner(1700); var o2 = await O(); Tenir(0x26, true, true); await Task.Delay(400); Tenir(0x26, false, true); Tenir(0x22, true, true); await Task.Delay(500); Tenir(0x22, false, true); await Task.Delay(900); var o3 = await O(); float d1 = await D();
        dire($"flèche droite : {o0.Y:0.0} > {o1.Y:0.0} > {o2.Y:0.0} (retours {r1:0.0} et {r2:0.0}), flèche haut : {o2.X:0.0} > {o3.X:0.0}, Page bas : {d0:0} > {d1:0}, réglages {e.Liste["rotation"].Resume} / {e.Liste["angle"].Resume} / {e.Liste["zoom"].Resume}"); await Ecran(Path.Combine(dossier, "4 caméra.png"));
        foreach (var id in new[] { "camera_clavier", "rotation", "angle", "zoom" }) e.Liste[id].Eteindre(); await Task.Delay(1200); var o4 = await O(); dire($"caméra rendue : {o4.X:0.0} {o4.Y:0.0} à {await D():0}");
    }

    /// <summary>Toutes les lectures échouent d'un coup, comme quand le jeu se ferme ; puis il est de nouveau là.</summary>
    static async Task Disparition(EtatApp e, Fenetre f, Action<string> dire)
    {
        var vus = new List<string>(); var c = System.Diagnostics.Stopwatch.StartNew(); void Noter(Etat x) { lock (vus) vus.Add($"{x} à {c.ElapsedMilliseconds} ms"); }
        e.Machine.EtatChange += Noter; e.Liste["radar"].Declencher(); await Task.Delay(300); int s0 = e.Machine.Session;
        await e.Machine.Demander(j => typeof(Memoire).GetField("_h", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(j.M, (IntPtr)0x7FFFFFF0)); var textes = new List<string>();
        for (int i = 0; i < 100 && !(e.Machine.Session > s0 && e.Relie); i++) { if (textes.LastOrDefault() != e.EtatTexte) textes.Add(e.EtatTexte); await Task.Delay(100); }
        await Task.Delay(600); dire($"jeu disparu puis revenu : {string.Join(", ", vus)} ; affiché : {string.Join(" > ", textes)} > {e.EtatTexte} ; radar toujours allumé {e.Liste["radar"].Actif}, appliqué {e.Liste["radar"].Applique}"); e.Machine.EtatChange -= Noter; e.Liste["radar"].Eteindre();
    }

    /// <summary>La page Carte devant le vrai jeu : copie des images, trajets, flèche.</summary>
    public static async void Carte(Fenetre f, string dossier, string[] etapes)
    {
        Directory.CreateDirectory(dossier); string journal = Path.Combine(dossier, "carte.txt"); File.WriteAllText(journal, ""); var c = System.Diagnostics.Stopwatch.StartNew(); void Dire(string t) => File.AppendAllText(journal, $"{c.Elapsed.TotalSeconds,6:0.0}  {t}{Environment.NewLine}"); var e = EtatApp.Instance; var a = Atlas.Instance;
        void Photo(string nom) => Rendu.Photo(f, Path.Combine(dossier, nom + ".png"), 900);
        try
        {
            e.Message += (t, d, ok) => Dire($"message « {t} » {d}{(ok ? "" : " (refus)")}"); for (int i = 0; i < 100 && !e.Relie; i++) await Task.Delay(100); Dire($"relié {e.Relie}, {e.EtatTexte}, hôte {e.Hote}"); if (!e.Relie) return; Commandes.Aller.Execute("Carte"); await Task.Delay(600); var p = (PageCarte)f.Contenu.Content;
            foreach (string x in etapes)
            {
                Dire("== " + x); if (x == "copie")
                {
                    long t = 0; while (!a.Complete && c.Elapsed.TotalSeconds < 100) { if (c.ElapsedMilliseconds - t > 5000) { t = c.ElapsedMilliseconds; Dire($"{a.Avis} {a.Part:P0}"); } await Task.Delay(100); } Dire($"complète : {a.Complete}");
                    Photo("Carte réelle"); for (int k = 1; k < p.Cartes.Items.Count; k++) { p.Cartes.SelectedIndex = k; Photo($"Carte réelle {k}"); } p.Cartes.SelectedIndex = 0; Photo("Carte réelle retour");
                }
                else
                {   // rien ne bouge dans le jeu tant que quelqu'un s'en sert
                    var w = System.Diagnostics.Stopwatch.StartNew(); while (Essais.Inactif() < 5 && w.ElapsedMilliseconds < 45000) await Task.Delay(200); if (Essais.Inactif() < 5) { Dire($"utilisateur actif, arrêt avant {x}"); break; }
                    await p.Essayer(x, Dire, Photo);
                }
            }
        }
        catch (Exception x) { Dire("ECHEC " + x); }
        finally { e.Liste.EteindreTout(); f.Close(); }
    }

    public static async void Suivre(Fenetre f, string dossier)
    {
        var s = new StringBuilder(); void Dire(string t) => s.AppendLine(t); var e = EtatApp.Instance; IntPtr avant = Natif.GetForegroundWindow(), h = new WindowInteropHelper(f).Handle; Directory.CreateDirectory(dossier);
        try
        {
            for (int i = 0; i < 80 && !e.Relie; i++) await Task.Delay(100);
            Dire($"relié {e.Relie}, {e.EtatTexte}, {e.NiveauTexte}, vie {e.VieTexte}, émeraudes {e.EmeraudesTexte}"); if (!e.Relie) return; IntPtr jeu = e.Machine.FenetreDuJeu;
            f.Activate(); if (Natif.GetForegroundWindow() != h) { keybd_event(0x12, 0, 0, 0); keybd_event(0x12, 0, 2, 0); Natif.SetForegroundWindow(h); } await Task.Delay(700); Dire($"fenêtre devant {Natif.GetForegroundWindow() == h}, taille {f.ActualWidth:0}x{f.ActualHeight:0}"); Dire("fenêtres : " + Fenetres());
            Mod inv = e.Liste["invincible"], vit = e.Liste["vitesse"];
            await Touche(0x70); bool a1 = inv.Actif, j1 = await e.Machine.Demander(j => j.AEffet("SW_Status_Invulnerable_GE")); await Touche(0x70); Dire($"F1 : allumé {a1} (dans le jeu {j1}), puis éteint {!inv.Actif}");
            Natif.SetForegroundWindow(jeu); await Task.Delay(900); Dire($"jeu devant {e.Machine.JeuDevant}, état de l'écran {Exclusif()} (3 : plein écran exclusif)");
            e.Liste["radar"].Declencher(); await Touche(0x72); bool a2 = vit.Actif; float v = await e.Machine.Demander(j => j.Lire("MovementSpeedMultiplier").Actuel); await Touche(0x71); await Task.Delay(350); Dire($"F3 depuis le jeu : vitesse {a2} ({v}), F2 : {e.Liste["un_coup"].Actif}"); Dire("fenêtres : " + Fenetres()); await Ecran(Path.Combine(dossier, "2 jeu.png"));
            await Clavier(e, dossier, Dire);
            Natif.SetWindowPos(h, 0, 990, 465, 0, 0, 0x15); await Touche(0x79); await Task.Delay(500); bool a3 = Natif.GetForegroundWindow() == h; await Ecran(Path.Combine(dossier, "3 par-dessus.png")); await Touche(0x79); await Task.Delay(500); Dire($"F10 : trainer devant {a3}, puis jeu devant {e.Machine.JeuDevant}, trainer réduit {f.WindowState == WindowState.Minimized}");
            await Touche(0x7A); await Task.Delay(500); Dire($"F11 : mods allumés {e.Actifs}, vitesse rendue {await e.Machine.Demander(j => j.Lire("MovementSpeedMultiplier").Actuel)}");
            await Disparition(e, f, Dire);
        }
        catch (Exception x) { Dire("ECHEC " + x); }
        finally { e.Liste.EteindreTout(); if (avant != 0) Natif.SetForegroundWindow(avant); File.WriteAllText(Path.Combine(dossier, "fenetre.txt"), s.ToString(), Encoding.UTF8); f.Close(); }
    }
}
