using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using DungeonsTrainer.Mods;

namespace DungeonsTrainer.Moteur;

public enum Etat { SansJeu, Demarrage, SansPersonnage, Occupe, EnJeu, Incompatible }

/// <summary>Photo du personnage, pour l'affichage.</summary>
public sealed record Instantane(int Niveau, float Vie, float VieMax, float Ames, float AmesMax, int Fleches, int Emeraudes, int Pierres, int Points, float Xp, float XpSuivant, Vec3 Position, int Joueurs = 1);

/// <summary>Où est le joueur, vers où il est tourné et vers où regarde la caméra, en degrés depuis le nord ; « Plongee » est son angle vers le bas.</summary>
public sealed record Pose(Vec3 Position, double Cap, double Camera, double Plongee, long Quand);

/// <summary>
/// Boucle du trainer, sur son propre fil : trouve le jeu, s'y relie, applique les mods voulus et les entretient.
/// </summary>
public sealed class Machine : IDisposable
{
    [DllImport("winmm")] static extern uint timeBeginPeriod(uint ms);
    [DllImport("winmm")] static extern uint timeEndPeriod(uint ms);
#if ESSAIS
    public static string Processus = "Dungeons-WinGDK-Shipping";
#else
    const string Processus = "Dungeons-WinGDK-Shipping";
#endif

    readonly Thread _fil; readonly AutoResetEvent _reveil = new(false); readonly ConcurrentQueue<Action<Jeu?>> _file = [];
    volatile bool _fin; Jeu? _jeu; int _gen = -1; long _mesure, _pouls; ulong _battements; int _immobile;
    readonly Stopwatch _t = Stopwatch.StartNew();

    public ListeMods Liste { get; }
    public Etat Etat { get; private set; } = Etat.SansJeu;
    public string Detail { get; private set; } = "";
    public string DossierDuJeu { get; private set; } = "";
    /// <summary>Change à chaque lancement du jeu : les adresses et les étiquettes lues avant ne valent plus rien.</summary>
    public int Session { get; private set; }
    public IntPtr FenetreDuJeu => _jeu?.Fenetre ?? 0;
    public bool JeuDevant => _jeu is { } j && j.Fenetre != 0 && Natif.GetForegroundWindow() == j.Fenetre;

    /// <summary>Suivre le joueur et le monde pour la carte. Tout est lu dans la mémoire du jeu, même en pause.</summary>
    public volatile bool Suivi;
    volatile Pose? _pose; public Pose? Pose => _pose;
    public event Action<Situation>? SituationLue;
    public event Action<List<Brume>>? BrumeLue;
    Cartographe.Observateur? _observateur; long _situation, _brume;

    /// <summary>Garder le jeu en plein écran fenêtré tant que le trainer est ouvert.</summary>
    public volatile bool SansBordure;
    bool _sansBordure;

    /// <summary>Faux quand un serveur ou un autre joueur héberge la partie : les mods qui la changent sont alors verrouillés.</summary>
    public bool Hote { get; private set; } = true;
    bool _doute; long _place, _vu;

    public event Action<Etat>? EtatChange;
    /// <summary>Ce jeu est devenu l'hôte de la partie (vrai) ou ne l'est plus (faux), avec le nombre de mods rallumés ou éteints.</summary>
    public event Action<bool, int>? RoleChange;
    public event Action<Instantane>? Mesure;
    public event Action? PersonnageCharge;

    public Machine(ListeMods liste)
    {
        Liste = liste;
        foreach (var m in liste.Tous) { m.Change += _ => _reveil.Set(); if (m is Reglage r) r.Deplace += _ => _reveil.Set(); }
        _fil = new Thread(Boucle) { IsBackground = true, Name = "Moteur" };
    }

    public void Demarrer() => _fil.Start();
    public void Reveiller() => _reveil.Set();

    /// <summary>Exécute une demande sur le fil du moteur, une fois en jeu.</summary>
    public Task<T> Demander<T>(Func<Jeu, T> f)
    {
        var s = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        _file.Enqueue(j =>
        {
            if (j == null) { s.TrySetException(new ErreurMoteur(Tr("Lance le jeu et choisis un personnage."))); return; }
            try { s.TrySetResult(f(j)); } catch (Exception e) { s.TrySetException(e); }
        });
        _reveil.Set(); return s.Task;
    }
    public Task Demander(Action<Jeu> f) => Demander(j => { f(j); return true; });

    void Passer(Etat e, string detail = "")
    {
        if (e == Etat && detail == Detail) return;
        Etat = e; Detail = detail; EtatChange?.Invoke(e);
    }

    void Boucle()
    {
        timeBeginPeriod(1);
        while (!_fin)
        {
            int attente = 40;
            try { attente = Tour(); }
            catch (JeuOccupe) { Passer(Etat.Occupe); attente = 250; }
            catch (ObjetDisparu) { attente = 60; }
            catch (Exception e) { if (_jeu is { M.Vivant: false }) Quitter(); else Passer(_jeu == null ? Etat.Demarrage : Etat.Occupe, e.Message); attente = 1000; }
            if (Etat is not (Etat.EnJeu or Etat.Occupe)) while (_file.TryDequeue(out var f)) f(null);
            _reveil.WaitOne(attente);
        }
        try { if (_jeu is { M.Vivant: true } j) { Liste.EteindreTout(); if (j.Actualiser()) { j.PreparerPont(); Synchroniser(j, true); j.FaireLesSuites(true); j.PleinEcranFenetre(false); } } } catch { }
        _jeu?.Dispose(); timeEndPeriod(1);
    }

    void Quitter()
    {
        _jeu?.Dispose(); _jeu = null; _gen = -1; _sansBordure = false; _observateur = null; _pose = null; foreach (var m in Liste.Tous) m.Applique = false; Liste.JeuFerme(); Passer(Etat.SansJeu); Placer(true, true);
    }

    /// <summary>Suit la place du joueur. Avec le même personnage, il faut deux lectures d'accord pour en changer.</summary>
    void Placer(bool hote, bool certain)
    {
        if (hote == Hote) { _doute = false; return; }
        if (!certain && !_doute) { _doute = true; return; }
        _doute = false; Hote = hote; RoleChange?.Invoke(hote, Liste.Verrouiller(!hote));
    }

#if ESSAIS
    /// <summary>Pour les essais : fait comme si l'hôte changeait.</summary>
    public void SimulerHote(bool hote) => Placer(hote, true);
    internal void SimulerPose(Pose p) => _pose = p;
#endif

    int Tour()
    {
        if (_jeu == null)
        {
            var p = Process.GetProcessesByName(Processus).Where(x => { try { return Natif.FenetreDuJeu(x.Id).Fenetre != 0; } catch { return false; } }).FirstOrDefault();
            if (p == null) { Passer(Etat.SansJeu); return 1000; }
            Passer(Etat.Demarrage);
            try { _jeu = new Jeu(p.Id); }
            catch (JeuInconnu e) { Passer(Etat.Incompatible, e.Message); return 15000; }
            DossierDuJeu = Path.GetDirectoryName(_jeu.Chemin) ?? ""; Session++;
        }
        var j = _jeu;
        if (!j.M.Vivant) { Quitter(); return 500; }
        long t = _t.ElapsedMilliseconds;
        if (!j.Actualiser()) { Passer(Etat.SansPersonnage); if (t - _vu > 10000) Placer(true, true); return 300; }      // revenu au menu, et non un simple chargement
        _vu = t; if (Suivi) Observer(j, t); j.PreparerPont();

        if (t - _pouls > 200) { ulong b = j.P!.Battements; _immobile = b == _battements ? _immobile + 1 : 0; _battements = b; _pouls = t; }
        if (_immobile > 2) { Passer(Etat.Occupe); return 100; }

        if (t - _place > 250 || _gen != j.Generation) { _place = t; Placer(j.EstHote(), _gen != j.Generation); }
        Passer(Etat.EnJeu);
        if (_gen != j.Generation) { _gen = j.Generation; Liste.NouveauPersonnage(); foreach (var m in Liste.Tous) { m.Applique = false; if (m.Actif) m.AFaire = true; } PersonnageCharge?.Invoke(); }

        if (SansBordure is var b0 && b0 != _sansBordure) { j.PleinEcranFenetre(b0); _sansBordure = b0; }
        while (_file.TryDequeue(out var f)) f(j);
        Synchroniser(j, false); j.FaireLesSuites();
        bool vif = Liste.Clavier(j, JeuDevant);
        if (t - _mesure > 200) { _mesure = t; Mesurer(j); }
        return vif ? 6 : Suivi ? 30 : 40;
    }

    /// <summary>La carte ne doit jamais gêner les mods : une lecture ratée est simplement refaite plus tard.</summary>
    void Observer(Jeu j, long t)
    {
        try
        {
            var o = j.Orientation; _pose = new(j.Position(), j.Cap, o.Y, -o.X, Environment.TickCount64); _observateur ??= new(j);
            if (t - _situation > 1500) { _situation = t; if (_observateur.Lire() is { } s) SituationLue?.Invoke(s); }
            if (t - _brume > 9000) { _brume = t; BrumeLue?.Invoke(_observateur.Explorees()); }
        }
        catch (Exception) when (j.M.Vivant) { }
    }
    /// <summary>Relit le monde sans attendre, après un voyage ou à l'ouverture de la carte.</summary>
    public void RelireLeMonde() { _situation = _brume = long.MinValue / 2; _reveil.Set(); }

    void Synchroniser(Jeu j, bool seulementRetraits)
    {
        foreach (var m in Liste.Tous)
        {
            if (m.Verrouille) { m.AFaire = false; continue; }
            if (seulementRetraits && !m.AFaire) continue;
            try { m.Synchroniser(j, _t.ElapsedMilliseconds); }
            catch (JeuOccupe) { if (!seulementRetraits) throw; m.AFaire = false; }
            catch (ObjetDisparu) { m.Prochain = _t.ElapsedMilliseconds + 200; }
            catch (Exception e) { m.Erreur = e.Message; m.Prochain = _t.ElapsedMilliseconds + 3000; }
        }
    }

    void Mesurer(Jeu j)
    {
        float V(string n) => j.AttributExiste(n) ? j.Lire(n).Actuel : 0;
        var i = new Instantane((int)V("Level"), V("Health"), V("HealthMax"), V("Souls"), V("SoulsMax"), (int)V("RangedAttackAmmoCount"), (int)V("Emeralds"), (int)V("SpringStone"), (int)V("EnchantmentPoints"), V("XP"), V("XPForNextLevel"), j.Position(), j.Joueurs());
        foreach (var c in Liste.Tous.OfType<Compteur>()) c.Actuel = (int)V(c.Attribut);
        Mesure?.Invoke(i);
    }

    public void Dispose() { _fin = true; _reveil.Set(); if (_fil.IsAlive) _fil.Join(6000); }
}
