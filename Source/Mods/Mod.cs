using System.ComponentModel;
using System.Runtime.CompilerServices;
using DungeonsTrainer.Moteur;

namespace DungeonsTrainer.Mods;

public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    protected void Signaler([CallerMemberName] string? n = null) => PropertyChanged?.Invoke(this, new(n));
    protected bool Poser<T>(ref T champ, T v, [CallerMemberName] string? n = null)
    {
        if (EqualityComparer<T>.Default.Equals(champ, v)) return false;
        champ = v; Signaler(n); return true;
    }
}

/// <summary>
/// Un mod. L'interface ne fait que changer l'état voulu ; le moteur l'applique dès que le jeu est prêt
/// et le réapplique après une mort, un voyage ou un redémarrage du jeu.
/// </summary>
public abstract class Mod : Observable
{
    public required string Id { get; init; }
    // écrits en français dans la liste des mods, traduits à la création
    public required string Nom { get; init => field = Tr(value); }
    public string Aide { get; init => field = Tr(value); } = "";
    public string Icone { get; init; } = "lampe";
    /// <summary>Page et panneau : ces noms français servent de clés, l'interface les traduit en les affichant.</summary>
    public string Section { get; set; } = "";
    public string Groupe { get; set; } = "";
    /// <summary>Mots de recherche supplémentaires.</summary>
    public string Mots { get; init => field = Tr(value); } = "";
    /// <summary>Modifie la sauvegarde de façon durable.</summary>
    public bool Durable { get; init; }
    /// <summary>N'agit que sur cet ordinateur : utilisable même quand on n'est pas l'hôte de la partie.</summary>
    public bool Local { get; set; }

    public abstract bool Actif { get; }

    bool _verrouille; /// <summary>Le joueur n'est pas l'hôte et ce mod le demande : rien ne peut l'allumer.</summary>
    public bool Verrouille { get => _verrouille; internal set => Poser(ref _verrouille, value); }

    string? _erreur; public string? Erreur { get => _erreur; set => Poser(ref _erreur, value); }
    string _touche = ""; public string Touche { get => _touche; set => Poser(ref _touche, value); }
    bool _filActif; /// <summary>Le fil de redstone du groupe est alimenté jusqu'à cette ligne.</summary>
    public bool FilActif { get => _filActif; set => Poser(ref _filActif, value); }
    bool _filSuite; /// <summary>Le courant continue vers la ligne suivante.</summary>
    public bool FilSuite { get => _filSuite; set => Poser(ref _filSuite, value); }
    bool _dernier; public bool Dernier { get => _dernier; set => Poser(ref _dernier, value); }
    bool _epingle; public bool Epingle { get => _epingle; set => Poser(ref _epingle, value); }

    /// <summary>État à (ré)appliquer.</summary>
    public volatile bool AFaire;
    internal long Prochain;
    internal bool Applique;

    public event Action<Mod>? Change;
    protected void Changer() { AFaire = true; Erreur = null; Signaler(nameof(Actif)); Change?.Invoke(this); }

    /// <summary>Action de la touche ou de la barre rapide.</summary>
    public abstract void Declencher();
    public abstract void Eteindre();
    /// <summary>Appelé par le moteur sur son propre fil. Rend vrai si quelque chose a été fait.</summary>
    internal abstract void Synchroniser(Jeu j, long maintenant);
    public virtual string? Sauver() => null;
    public virtual void Charger(string v) { }
    public virtual string Resume => Actif ? Tr("activé") : Tr("désactivé");
}

/// <summary>Interrupteur : allumé ou éteint.</summary>
public sealed class Interrupteur : Mod
{
    bool _allume;
    public bool Allume { get => _allume; set { if (value && Verrouille) return; if (Poser(ref _allume, value)) Changer(); } }
    public override bool Actif => _allume;

    public Action<Jeu>? Allumer { get; init; }
    public Action<Jeu>? Retirer { get; init; }
    /// <summary>Entretien régulier tant que le mod est allumé.</summary>
    public Action<Jeu>? Entretien { get; init; }
    public int Periode { get; init; } = 400;

    public override void Declencher() => Allume = !Allume;
    public override void Eteindre() => Allume = false;

    internal override void Synchroniser(Jeu j, long t)
    {
        if (AFaire)
        {
            bool v = _allume; AFaire = false;
            try { if (v) { Allumer?.Invoke(j); Applique = true; } else if (Applique) { Retirer?.Invoke(j); Applique = false; } }
            catch (JeuOccupe) { AFaire = true; throw; }
        }
        if (_allume && Entretien != null && t >= Prochain) { Prochain = t + Periode; Entretien(j); }
    }

    public override string? Sauver() => _allume ? "1" : null;
    public override void Charger(string v) => Allume = v == "1";
}

/// <summary>Réglage continu. À sa valeur de repos, il ne touche à rien.</summary>
public sealed class Reglage : Mod
{
    public required double Min { get; init; }
    public required double Max { get; init; }
    public double Pas { get; init; } = 0.1;
    public required double Repos { get; init; }
    public Func<double, string> Format { get; init; } = v => v.ToString("0.##");
    /// <summary>Valeur proposée quand on l'allume à la touche.</summary>
    public double Favori { get; init; }

    double _valeur = double.NaN, _derniere = double.NaN;
    public double Valeur
    {
        get => double.IsNaN(_valeur) ? Repos : _valeur;
        set
        {
            double v = Math.Clamp(Math.Round(value / Pas) * Pas, Min, Max); if (Math.Abs(v - Repos) < Pas / 2) v = Repos;
            if (v == Valeur || Verrouille && v != Repos) return;
            bool avant = Actif; _valeur = v; if (Actif) _derniere = v;
            Signaler(); Signaler(nameof(Affichage)); Signaler(nameof(Part)); AFaire = true; Erreur = null;
            if (avant != Actif) Changer(); else Deplace?.Invoke(this);
        }
    }
    public event Action<Mod>? Deplace;
    public string Affichage => Format(Valeur);
    public double Part => (Valeur - Min) / (Max - Min);
    public double PartRepos => (Repos - Min) / (Max - Min);
    public override bool Actif => Math.Abs(Valeur - Repos) > 1e-9;

    public required Action<Jeu, double> Appliquer { get; init; }
    public Action<Jeu>? Retirer { get; init; }
    public bool Repeter { get; init; } = true;
    public int Periode { get; init; } = 500;

    public override void Declencher() => Valeur = Actif ? Repos : !double.IsNaN(_derniere) ? _derniere : Favori != 0 ? Favori : (Repos + Max) / 2;
    public override void Eteindre() => Valeur = Repos;

    internal override void Synchroniser(Jeu j, long t)
    {
        if (AFaire)
        {
            AFaire = false; double v = Valeur;
            try
            {
                if (Actif) { Appliquer(j, v); Applique = true; }
                else if (Applique) { if (Retirer != null) Retirer(j); else Appliquer(j, Repos); Applique = false; }
            }
            catch (JeuOccupe) { AFaire = true; throw; }
            Prochain = t + Periode;
        }
        else if (Actif && Repeter && t >= Prochain) { Prochain = t + Periode; Appliquer(j, Valeur); }
    }

    public override string? Sauver() => Actif ? Valeur.ToString(System.Globalization.CultureInfo.InvariantCulture) : null;
    public override void Charger(string v) { if (double.TryParse(v, System.Globalization.CultureInfo.InvariantCulture, out double d)) Valeur = d; }
    public override string Resume => Actif ? Affichage : "normal";
}

/// <summary>Action immédiate.</summary>
public sealed class ActionMod : Mod
{
    public required Func<Jeu, string> Executer { get; init; }
    public required string Bouton { get; init => field = Tr(value); }
    bool _demande;
    public override bool Actif => false;
    public override void Declencher() { if (Verrouille) return; _demande = true; AFaire = true; }
    public override void Eteindre() => _demande = false;
    internal event Action<Mod, string>? Fait;
    internal override void Synchroniser(Jeu j, long t)
    {
        if (!_demande) { AFaire = false; return; }
        _demande = false; AFaire = false; string resultat;
        try { resultat = Executer(j); } catch (JeuOccupe) { Fait?.Invoke(this, Tr("Le jeu est en pause : réessaie ensuite.")); throw; }
        Fait?.Invoke(this, resultat);
    }
}

/// <summary>Valeur du personnage que l'on fixe une fois (émeraudes, points…).</summary>
public sealed class Compteur : Mod
{
    public required string Attribut { get; init; }
    public required int Max { get; init; }
    int? _aEcrire; int _actuel = -1; string _saisie = "";
    public int Actuel { get => _actuel; set { if (Poser(ref _actuel, value)) Signaler(nameof(ActuelTexte)); } }
    public string ActuelTexte => _actuel < 0 ? "–" : _actuel.ToString("N0");
    public string Saisie { get => _saisie; set => Poser(ref _saisie, value); }
    public int[] Raccourcis { get; init; } = [];
    public override bool Actif => false;
    public void Fixer(int v) { if (Verrouille) return; _aEcrire = Math.Clamp(v, 0, Max); AFaire = true; }
    public override void Declencher() => Fixer(Math.Min(Max, Math.Max(0, _actuel) + (Raccourcis.Length > 0 ? Raccourcis[0] : 1)));
    public override void Eteindre() => _aEcrire = null;
    internal event Action<Mod, string>? Fait;
    internal override void Synchroniser(Jeu j, long t)
    {
        AFaire = false; if (_aEcrire is not int v) return;
        _aEcrire = null; j.Ecrire(Attribut, v); Actuel = v; Fait?.Invoke(this, Trf($"{Nom} : {v:N0}"));
    }
}
