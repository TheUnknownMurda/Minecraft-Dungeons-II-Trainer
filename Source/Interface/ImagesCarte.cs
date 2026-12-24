using System.Windows.Media.Imaging;

namespace DungeonsTrainer.Interface;

/// <summary>
/// Images de la carte prêtes à dessiner. Elles sont lues en arrière-plan, à la taille utile ; celles qu'on ne regarde plus sont oubliées.
/// Une vignette de chaque carreau reste toujours là : la carte n'a donc jamais de trou, même en allant vite.
/// </summary>
public sealed class ImagesCarte(Atlas atlas)
{
    readonly record struct Cle(string Region, int C, int L, int Taille);
    const int Vignette = 128, Ouvriers = 4; const long Max = 200L << 20; static readonly int[] Tailles = [256, 512, 1024];

    readonly Dictionary<Cle, LinkedListNode<(Cle Cle, BitmapSource Image)>> _prets = []; readonly LinkedList<(Cle Cle, BitmapSource Image)> _ordre = []; long _poids;
    readonly Dictionary<Cle, BitmapSource?> _vignettes = []; readonly HashSet<Cle> _encours = [], _illisibles = []; readonly List<Cle> _voulus = [], _manquantes = [];

    /// <summary>Une image attendue est là.</summary>
    public event Action? Arrivee;

    /// <summary>Taille à lire pour un carreau affiché sur « points » points d'écran.</summary>
    public static int Pour(double points) => points <= Vignette * 1.15 ? Vignette : Tailles.FirstOrDefault(t => t * 1.2 >= points, 1024);

    /// <summary>Meilleure image disponible ; celle qui manque est demandée.</summary>
    public BitmapSource? Donner(string region, int c, int l, int taille)
    {
        var v = new Cle(region, c, l, Vignette); if (!_vignettes.TryGetValue(v, out var vignette) && atlas.Fichier(region, c, l) != null && !_encours.Contains(v)) _manquantes.Add(v);
        if (taille == Vignette || atlas.Fichier(region, c, l) == null) return vignette;
        var k = new Cle(region, c, l, taille); if (Prendre(k) is { } b) return b; if (!_encours.Contains(k) && !_illisibles.Contains(k)) _voulus.Add(k);
        foreach (int t in Tailles.Reverse()) if (Prendre(k with { Taille = t }) is { } autre) return autre; return vignette;
    }
    BitmapSource? Prendre(Cle k) { if (!_prets.TryGetValue(k, out var n)) return null; _ordre.Remove(n); _ordre.AddFirst(n); return n.Value.Image; }

    /// <summary>À appeler avant de dessiner : ce qui n'est plus à l'écran n'est plus attendu.</summary>
    public void Commencer() { _voulus.Clear(); _manquantes.Clear(); }

    /// <summary>À appeler après : lance les lectures, les vignettes d'abord, puis du centre vers les bords.</summary>
    public void Lancer(double c, double l)
    {
        _voulus.Sort((a, b) => Ecart(b).CompareTo(Ecart(a))); double Ecart(Cle k) => (k.C + .5 - c) * (k.C + .5 - c) + (k.L + .5 - l) * (k.L + .5 - l);
        while (_encours.Count < Ouvriers && (Dernier(_manquantes) ?? Dernier(_voulus)) is { } k) Lire(k);
    }
    static Cle? Dernier(List<Cle> l) { if (l.Count == 0) return null; var k = l[^1]; l.RemoveAt(l.Count - 1); return k; }

    async void Lire(Cle k)
    {
        if (!_encours.Add(k)) return; string? f = atlas.Fichier(k.Region, k.C, k.L); BitmapSource? b = null;
        try { if (f != null) b = await Task.Run(() => Decoder(f, k.Taille)); } catch (Exception e) when (e is IOException or NotSupportedException or FileFormatException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException) { }
        _encours.Remove(k); if (f != atlas.Fichier(k.Region, k.C, k.L)) b = null;                       // remplacée entre-temps
        else if (k.Taille == Vignette) _vignettes[k] = b;
        else if (b == null) _illisibles.Add(k);
        else if (!_prets.ContainsKey(k))
        {
            _prets[k] = _ordre.AddFirst((k, b)); _poids += Poids(k); while (_poids > Max && _ordre.Last is { } vieux) { _ordre.RemoveLast(); _prets.Remove(vieux.Value.Cle); _poids -= Poids(vieux.Value.Cle); }
        }
        while (_encours.Count < Ouvriers && (Dernier(_manquantes) ?? Dernier(_voulus)) is { } autre) Lire(autre);
        Arrivee?.Invoke();
    }
    static long Poids(Cle k) => (long)k.Taille * k.Taille * 4;

    static BitmapSource Decoder(string fichier, int taille)
    {
        var b = new BitmapImage(); using var s = new FileStream(fichier, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; if (taille < Moteur.Copiste.Cote) b.DecodePixelWidth = taille; b.StreamSource = s; b.EndInit(); b.Freeze(); return b;
    }

    /// <summary>Oublie un carreau qui vient d'être redessiné.</summary>
    public void Oublier(string region, int c, int l)
    {
        _vignettes.Remove(new(region, c, l, Vignette)); foreach (int t in Tailles) { _illisibles.Remove(new(region, c, l, t)); if (_prets.Remove(new(region, c, l, t), out var n)) { _ordre.Remove(n); _poids -= Poids(n.Value.Cle); } }
    }
}
