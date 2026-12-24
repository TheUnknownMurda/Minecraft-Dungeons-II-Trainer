using System.Diagnostics;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DungeonsTrainer.Mods;
using DungeonsTrainer.Moteur;

namespace DungeonsTrainer.Interface;

/// <summary>Ce qui reste de la dernière partie quand le jeu est fermé.</summary>
public sealed record Souvenir(List<Brume> Brumes, string[] Decouverts, string Region, Vec3 Position);

/// <summary>
/// La carte telle que le trainer la connaît. Le jeu la dessine une fois, à la première ouverture ; elle reste ensuite sur ce PC,
/// dans le dossier du trainer, et s'ouvre même sans lui. Elle n'est jamais envoyée ni livrée : ces images appartiennent au jeu.
/// </summary>
public sealed class Atlas : Observable
{
    public static Atlas Instance { get; } = new();
    static string Dossier => Path.Combine(Preferences.Dossier, "Map");
    static readonly JsonSerializerOptions Format = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    readonly EtatApp _app = EtatApp.Instance; Machine M => _app.Machine;
    readonly Dictionary<(string Region, int C, int L), string> _fichiers = []; Dictionary<string, Relief> _terrains = [];
    readonly List<(string Etiquette, Vec3 Position)> _appris = []; readonly Dictionary<(int, int), List<Marque>> _coffres = []; ulong _monde;
    bool _ouvert, _encours; int _session = -1; string _signature = "", _region = "";

    public Plan? Plan { get; private set; }
    public Situation? Situation { get; private set; }
    public IReadOnlyList<Brume> Brumes { get; private set; } = [];
    /// <summary>Stations et entrées où le joueur est déjà allé. Vide tant que le jeu ne l'a jamais dit.</summary>
    public HashSet<string> Decouverts { get; private set; } = [];
    /// <summary>Ce que le sort a mis aux endroits possibles, pour la partie en cours : le jeu ne le dit qu'une fois la zone chargée.</summary>
    public Dictionary<string, string> Tirages { get; } = [];
    /// <summary>Dernier endroit connu du joueur sur une carte, et son nom.</summary>
    public (string Region, Vec3 Position)? Dernier { get; private set; }
    public ImagesCarte Images { get; }

    public event Action? PlanChange;
    public event Action? SituationChange;
    /// <summary>Un carreau vient d'être dessiné.</summary>
    public event Action? Dessine;

    /// <summary>Le disque a été lu : la carte est affichable, ou il faut que le jeu la dessine d'abord.</summary>
    public bool Prete { get; private set; }
    bool _complete; /// <summary>Toutes les images de la carte sont sur le disque.</summary>
    public bool Complete { get => _complete; private set => Poser(ref _complete, value); }
    string _avis = ""; /// <summary>Ce que le trainer fait ou attend, pour l'afficher sur la carte.</summary>
    public string Avis { get => _avis; private set => Poser(ref _avis, value); }
    double _part = -1; /// <summary>Avancement du dessin, de 0 à 1 ; négatif quand il n'y en a pas.</summary>
    public double Part { get => _part; private set => Poser(ref _part, value); }

    Atlas()
    {
        Images = new(this);
        M.SituationLue += s => EtatApp.EnUi(() => { Situation = s; if (s.Decouverts.Count > 0) Decouverts = s.Decouverts; if (s is { Dedans: false, Region.Length: > 0 } && M.Pose is { } p) Dernier = (s.Region, p.Position); Apprendre(s); SituationChange?.Invoke(); });
        M.BrumeLue += b => EtatApp.EnUi(() => { if (b.Count > 0) Brumes = b; SituationChange?.Invoke(); });
        _app.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(EtatApp.Relie)) { if (!_app.Relie) { Situation = null; _monde = 0; Tirages.Clear(); SituationChange?.Invoke(); } if (_ouvert) Completer(); } };
    }

    public string? Fichier(string region, int c, int l) => _fichiers.GetValueOrDefault((region, c, l));
    /// <summary>Le sol d'une carte, une fois que le jeu l'a donné.</summary>
    public Relief? Terrain(string region) => _terrains.GetValueOrDefault(region);

    /// <summary>La carte est affichée : on la lit sur le disque, puis le jeu complète ce qui manque.</summary>
    public async void Ouvrir(string region)
    {
        _region = region; if (_ouvert) { Completer(); return; }
        _ouvert = true; (Plan? Plan, Souvenir? Souvenir, List<(string, Vec3)> Appris, string Signature) lu = default; Dictionary<string, Relief> terrains = [];
        try { lu = await Task.Run(Relire); if (lu.Signature != "") terrains = await Task.Run(() => Terrains(lu.Signature)); } catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { lu.Appris = []; lu.Signature = ""; }
        _appris.AddRange(lu.Appris); _signature = lu.Signature; if (lu.Souvenir is { } v && Situation == null) { if (Brumes.Count == 0) Brumes = v.Brumes; Decouverts = new(v.Decouverts, StringComparer.OrdinalIgnoreCase); if (v.Region != "") Dernier = (v.Region, v.Position); } if (lu.Signature != "") { _terrains = terrains; Lister(lu.Signature); }
        Complete = _signature != "" && File.Exists(Fini(_signature)); Prete = true; if (lu.Plan is { Format: Moteur.Plan.FormatActuel } p) Adopter(p); else PlanChange?.Invoke(); Completer();
    }

    void Adopter(Plan p)
    {
        Plan = Cartographe.Completer(p, _appris); _coffres.Clear();
        foreach (var m in Plan.Marques) if (Releve.EstCoffre(m.Sorte)) { var c = Case(m.Position); if (!_coffres.TryGetValue(c, out var l)) _coffres[c] = l = []; l.Add(m); }
        PlanChange?.Invoke();
    }

    static (int, int) Case(Vec3 p) => ((int)Math.Floor(p.X / 400), (int)Math.Floor(p.Y / 400));
    /// <summary>Coffre de la carte qui est à cet endroit.</summary>
    Marque? Coffre(Vec3 p)
    {
        var (x, y) = Case(p); for (int i = -1; i <= 1; i++) for (int k = -1; k <= 1; k++) if (_coffres.TryGetValue((x + i, y + k), out var l) && l.FirstOrDefault(m => Releve.Meme(m.Position, p)) is { } m) return m; return null;
    }

#if ESSAIS
    /// <summary>Pour les essais : fait comme si le jeu venait de donner cet état.</summary>
    internal void Simuler(Situation s, Pose p) { M.SimulerPose(p); Situation = s; Decouverts = s.Decouverts; if (!s.Dedans && s.Region != "") Dernier = (s.Region, p.Position); Apprendre(s); SituationChange?.Invoke(); }
#endif

    // ---------------------------------------------------------------- disque
    static string Chemin(string signature, string region, int c, int l) => Path.Combine(Dossier, signature, region, $"{c:00}_{l:00}.jpg");
    static string Sol(string signature, string region) => Path.Combine(Dossier, signature, region, "ground.png");
    static string Fini(string signature) => Path.Combine(Dossier, signature, "complete.txt");

    static (Plan?, Souvenir?, List<(string, Vec3)>, string) Relire()
    {
        T? Json<T>(string nom) where T : class { string f = Path.Combine(Dossier, nom); try { return File.Exists(f) ? JsonSerializer.Deserialize<T>(File.ReadAllText(f)) : null; } catch (JsonException) { return null; } }
        var appris = new List<(string, Vec3)>(); if (File.Exists(Path.Combine(Dossier, "seen.txt"))) { using var t = new StreamReader(Path.Combine(Dossier, "seen.txt")); appris = Releve.Lire(t); }
        var d = Directory.Exists(Dossier) ? new DirectoryInfo(Dossier).EnumerateDirectories().OrderByDescending(x => File.Exists(Fini(x.Name))).ThenByDescending(x => x.LastWriteTimeUtc).FirstOrDefault() : null;
        return (Json<Plan>("map.json"), Json<Souvenir>("last.json"), appris, d?.Name ?? "");
    }

    static void Ecrire(string nom, object v)
    {
        try { Directory.CreateDirectory(Dossier); string f = Path.Combine(Dossier, nom), t = f + ".tmp"; File.WriteAllText(t, JsonSerializer.Serialize(v, v.GetType(), Format)); File.Move(t, f, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Ajoute les images d'une version du jeu ; elles remplacent celles d'une version précédente.</summary>
    void Lister(string signature)
    {
        string racine = Path.Combine(Dossier, signature); if (!Directory.Exists(racine)) return;
        foreach (string r in Directory.EnumerateDirectories(racine)) foreach (string f in Directory.EnumerateFiles(r, "*.jpg")) if (Path.GetFileNameWithoutExtension(f).Split('_') is [var c, var l] && int.TryParse(c, out int ci) && int.TryParse(l, out int li)) _fichiers[(Path.GetFileName(r), ci, li)] = f;
    }

    /// <summary>Terrains gardés sur le disque : une image grise, les hauteurs au-dessus des natures.</summary>
    static Dictionary<string, Relief> Terrains(string signature)
    {
        var r = new Dictionary<string, Relief>(); string racine = Path.Combine(Dossier, signature); if (!Directory.Exists(racine)) return r;
        foreach (string d in Directory.EnumerateDirectories(racine))
            try
            {
                string f = Sol(signature, Path.GetFileName(d)); if (!File.Exists(f)) continue; using var s = File.OpenRead(f); BitmapSource b = BitmapFrame.Create(s, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad); int n = b.PixelWidth; if (b.PixelHeight != n * 2) continue;
                if (b.Format != PixelFormats.Gray8) b = new FormatConvertedBitmap(b, PixelFormats.Gray8, null, 0); var p = new byte[n * n * 2]; b.CopyPixels(p, n, 0); r[Path.GetFileName(d)] = new(n, p[..(n * n)], p[(n * n)..]);
            }
            catch (Exception e) when (e is IOException or NotSupportedException or FileFormatException) { }
        return r;
    }
    static void Garder(Relief t, string fichier)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(fichier)!); var b = BitmapSource.Create(t.Cote, t.Cote * 2, 96, 96, PixelFormats.Gray8, null, t.Octets, t.Cote); Coder(new PngBitmapEncoder(), b, fichier);
    }
    static void Coder(BitmapEncoder e, BitmapSource b, string fichier) { b.Freeze(); e.Frames.Add(BitmapFrame.Create(b)); string t = fichier + ".tmp"; using (var s = File.Create(t)) e.Save(s); File.Move(t, fichier, true); }

    // ---------------------------------------------------------------- jeu
    /// <summary>Note ce que le sort a mis aux endroits possibles, et retient les coffres que la carte ne connaissait pas.</summary>
    void Apprendre(Situation s)
    {
        if (Plan is not { } p) return; if (s.Monde != _monde) { _monde = s.Monde; Tirages.Clear(); } var nouveaux = new List<(string, Vec3)>();
        foreach (var b in s.Reserve) if (Coffre(b.Position) is { } m) { if (m.Sorte == Sorte.Possible) Tirages[m.Id] = b.Etiquette; } else if (!b.Sort && Releve.Coffre(b.Etiquette) && Visible(p, b.Position)) nouveaux.Add((b.Etiquette, b.Position));
        if (nouveaux.Count == 0 || ReferenceEquals(Cartographe.Completer(p, nouveaux), p)) return; _appris.AddRange(nouveaux); Adopter(p);
        try { Directory.CreateDirectory(Dossier); File.WriteAllLines(Path.Combine(Dossier, "seen.txt"), _appris.Select(x => Releve.Ligne(x.Etiquette, x.Position))); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
    /// <summary>L'endroit est-il dessiné sur une carte ? Les intérieurs sont rangés loin du monde, ou dessous.</summary>
    bool Visible(Plan p, Vec3 v) => p.Regions.Any(r => Terrain(r.Nom) is { } t && r.Projeter(v) is var (x, y) && !t.Vide((int)Math.Floor(x), (int)Math.Floor(y)) && Math.Abs(v.Z / 100 - r.Bas - t.Sol((int)Math.Floor(x), (int)Math.Floor(y))) < 60);

    /// <summary>Garde ce que le joueur a exploré, pour l'afficher aussi sans le jeu.</summary>
    public void Garder() { if (_ouvert && Prete && (Brumes.Count > 0 || Decouverts.Count > 0)) Ecrire("last.json", new Souvenir([.. Brumes], [.. Decouverts], Dernier?.Region ?? "", Dernier?.Position ?? default)); }

    /// <summary>Relit les lieux à chaque lancement du jeu, puis lui fait dessiner les images qui manquent.</summary>
    async void Completer()
    {
        if (_encours || !Prete || !_app.Relie) return; _encours = true;
        try
        {
            for (int essai = 0; _app.Relie && essai < 6; essai++)
            {
                try { if (_app.Etat == Etat.Occupe) Avis = Tr("Le jeu est en pause : la carte continue à la reprise."); await Lire(); return; }
                catch (JeuOccupe) { Avis = Tr("Le jeu est en pause : la carte continue à la reprise."); await Task.Delay(1500); essai--; }
                catch (ObjetDisparu) { await Task.Delay(800); }                                        // changement de zone pendant la lecture
            }
        }
        catch (Exception e) { if (_app.Relie) _app.Dire(Tr("Carte"), e.Message, false); }
        finally { Avis = ""; Part = -1; _encours = false; }
    }

    async Task Lire()
    {
        int s = M.Session; List<Carreau> carreaux = [];
        if (_session != s)
        {
            if (Plan == null) Avis = Tr("Lecture des lieux du jeu…"); string signature;
            (var plan, signature) = await M.Demander(j => (Cartographe.Lire(j, j.Textes, j.Titres, _appris.ToArray()), j.M.Signature)); Adopter(plan); _ = Task.Run(() => Ecrire("map.json", plan));
            if (signature != _signature) { _signature = signature; _terrains = await Task.Run(() => Terrains(signature)); Lister(signature); Complete = File.Exists(Fini(signature)); } _session = s; M.RelireLeMonde();
        }
        if (Plan is not { } p || Complete) return;
        carreaux = await M.Demander(Copiste.Carreaux); if (carreaux.Count == 0) return;
        Avis = Tr("Le jeu dessine sa carte…"); Part = 0; var copiste = new Copiste();
        try
        {
            await Arpenter(copiste, p);
            // seulement là où il y a quelque chose, en commençant par la carte affichée et autour du joueur
            var ici = M.Pose?.Position; Region De(Carreau c) => p.Regions.First(r => r.Nom == c.Region); var utiles = carreaux.Where(c => _terrains.TryGetValue(c.Region, out var t) && Utile(De(c), t, c)).ToList();
            var reste = utiles.Where(c => !File.Exists(Chemin(_signature, c.Region, c.Colonne, c.Ligne))).OrderBy(c => c.Region == _region ? 0 : 1).ThenBy(c => c.Region)
                .ThenBy(c => ici is { } v && De(c) is var r && r.Projeter(v) is var (x, y) ? Math.Pow(x / Region.Carreau - c.Colonne - .5, 2) + Math.Pow((y + r.Debord) / Region.Carreau - c.Ligne - .5, 2) : c.Ligne * 100 + c.Colonne).ToList();
            await Copier(copiste, p, reste, utiles.Count);
        }
        finally { if (_app.Relie) try { await M.Demander(copiste.Terminer); } catch (ErreurMoteur) { } }
        await Task.Run(() => { File.WriteAllText(Fini(_signature), ""); foreach (var d in new DirectoryInfo(Dossier).EnumerateDirectories()) if (d.Name != _signature) try { d.Delete(true); } catch (IOException) { } }); Complete = true;
    }

    /// <summary>Y a-t-il un bout de monde dans ce carreau ?</summary>
    static bool Utile(Region r, Relief t, Carreau c)
    {
        const int k = Region.Carreau; int x0 = c.Colonne * k, y0 = c.Ligne * k - r.Debord; for (int y = 0; y < k; y++) for (int x = 0; x < k; x++) if (!t.Vide(x0 + x, y0 + y)) return true; return false;
    }

    /// <summary>Relève le terrain de chaque carte : il dit où le monde s'arrête, et où l'on peut se poser.</summary>
    async Task Arpenter(Copiste copiste, Plan p)
    {
        const int pas = Copiste.Cote * 2; if (p.Regions.All(r => _terrains.ContainsKey(r.Nom))) return; var images = await M.Demander(Copiste.Terrains); string signature = _signature;
        foreach (var r in p.Regions.Where(r => !_terrains.ContainsKey(r.Nom)).OrderBy(r => r.Nom == _region ? 0 : 1))
        {
            if (!images.TryGetValue(r.Nom, out var image)) continue; int n = r.Cote; ulong t = await M.Demander(j => copiste.Charger(j, image)); if (t == 0) continue; for (int i = 0; i < 100 && !await M.Demander(j => copiste.Prete(j, t)); i++) await Task.Delay(30);
            byte[] sols = new byte[n * n], natures = new byte[n * n];
            for (int y0 = 0; y0 < n; y0 += pas)
                for (int x0 = 0; x0 < n; x0 += pas)
                {
                    var px = await M.Demander(j => copiste.Dessiner(j, [(t, -x0, -y0, n, n)], pas)); int l = Math.Min(pas, n - x0), h = Math.Min(pas, n - y0);
                    for (int y = 0; y < h; y++) for (int x = 0; x < l; x++) { int o = (y * pas + x) * 4, k = (y0 + y) * n + x0 + x; sols[k] = px[o + 1]; natures[k] = px[o + 2]; }
                }
            var relief = new Relief(n, sols, natures); await Task.Run(() => Garder(relief, Sol(signature, r.Nom))); _terrains[r.Nom] = relief;
        }
    }

    /// <summary>Fait dessiner les carreaux quatre par quatre. Pendant qu'un lot est lu, les images du suivant se chargent.</summary>
    async Task Copier(Copiste copiste, Plan plan, List<Carreau> reste, int total)
    {
        const int cote = Copiste.Cote; string signature = _signature; var bords = await Task.Run(() => plan.Regions.Where(r => _terrains.ContainsKey(r.Nom)).ToDictionary(r => r.Nom, r => (R: r, T: _terrains[r.Nom], B: _terrains[r.Nom].Bords(Fondu)))); var file = new Queue<Carreau>(reste); var prets = new List<(Carreau C, ulong T, long Quand)>(); int faits = total - reste.Count, rates = 0; using var places = new SemaphoreSlim(3); var ecritures = new List<Task>();
        try
        {
            while (file.Count > 0 || prets.Count > 0)
            {
                Avis = Tr("Le jeu dessine sa carte…"); Part = Math.Max(0, (double)(faits - prets.Count) / Math.Max(1, total));
                try
                {
                    while (prets.Count < 8 && file.TryPeek(out var c)) { ulong t = await M.Demander(j => copiste.Charger(j, c.Image)); file.Dequeue(); if (t != 0) prets.Add((c, t, Environment.TickCount64)); else faits++; }
                    var lot = await M.Demander(j => prets.Where(p => copiste.Prete(j, p.T) || Environment.TickCount64 - p.Quand > 5000).Take(4).ToList());
                    if (lot.Count < Math.Min(4, prets.Count)) { await Task.Delay(30); continue; }
                    var pixels = await M.Demander(j => copiste.Dessiner(j, lot.Select((p, i) => (p.T, i % 2 * cote, i / 2 * cote, cote, cote)).ToList(), cote * 2));
                    foreach (var p in lot) prets.Remove(p); await places.WaitAsync();
                    ecritures.Add(Task.Run(() => { try { for (int i = 0; i < lot.Count; i++) { var c = lot[i].C; var (r, t, b) = bords[c.Region]; Enregistrer(pixels, i, Chemin(signature, c.Region, c.Colonne, c.Ligne), t, b, c.Colonne * Region.Carreau, c.Ligne * Region.Carreau - r.Debord); } } finally { places.Release(); } }).ContinueWith(_ => EtatApp.EnUi(() => Ranger(signature, lot.Select(p => p.C))), TaskContinuationOptions.OnlyOnRanToCompletion)); faits += lot.Count;
                }
                catch (ObjetDisparu) when (rates++ < 12) { foreach (var p in prets) file.Enqueue(p.C); prets.Clear(); await Task.Delay(200); }        // le jeu a libéré une image avant son tour
            }
            Part = 1;
        }
        finally { await Task.WhenAll(ecritures); }
    }

    void Ranger(string signature, IEnumerable<Carreau> l)
    {
        foreach (var c in l) { Images.Oublier(c.Region, c.Colonne, c.Ligne); _fichiers[(c.Region, c.Colonne, c.Ligne)] = Chemin(signature, c.Region, c.Colonne, c.Ligne); } Dessine?.Invoke();
    }

    /// <summary>Largeur du fondu sur les bords du monde, en blocs.</summary>
    const int Fondu = 14;
    /// <summary>Le jeu garde ces images sans correction : on leur donne les couleurs qu'elles ont à l'écran.</summary>
    static readonly byte[] Couleurs = [.. Enumerable.Range(0, 256).Select(i => { double v = i / 255.0; return (byte)Math.Round(255 * (v <= .0031308 ? v * 12.92 : 1.055 * Math.Pow(v, 1 / 2.4) - .055)); })];
    static readonly int[] Voiles = [.. Enumerable.Range(0, Fondu * 3 + 1).Select(i => { double t = i / (Fondu * 3.0); return (int)Math.Round(256 * t * t * (3 - 2 * t)); })];

    /// <summary>Écrit un quart de planche en JPEG, le vide aux couleurs de la page. « x0, y0 » : premier bloc du carreau.</summary>
    static void Enregistrer(byte[] planche, int quart, string fichier, Relief t, byte[] bords, int x0, int y0)
    {
        const int c = Copiste.Cote, pas = c * 2 * 4, marge = 2; var p = new byte[c * c * 4]; int o = quart / 2 * c * pas + quart % 2 * c * 4, n = t.Cote; var f = VueCarte.Fond; int Bloc(int px) => (int)Math.Floor((px + .5) * Region.Carreau / c);
        int[] ici = new int[c], avant = new int[c], apres = new int[c]; for (int i = 0; i < c; i++) { ici[i] = Bloc(i); avant[i] = Bloc(i - marge); apres[i] = Bloc(i + marge); }                // l'image déborde d'un ou deux points sur le vide
        for (int y = 0; y < c; y++)
        {
            int by = y0 + ici[y], ya = y0 + avant[y], yb = y0 + apres[y];
            for (int x = 0; x < c; x++)
            {
                int xa = x0 + avant[x], xb = x0 + apres[x], bx = x0 + ici[x], s = o + y * pas + x * 4, d = (y * c + x) * 4, k = t.Vide(bx, by) || t.Vide(xa, ya) || t.Vide(xb, ya) || t.Vide(xa, yb) || t.Vide(xb, yb) ? 0 : Voiles[bords[by * n + bx]];
                p[d] = (byte)(f.B + ((Couleurs[planche[s]] - f.B) * k >> 8)); p[d + 1] = (byte)(f.G + ((Couleurs[planche[s + 1]] - f.G) * k >> 8)); p[d + 2] = (byte)(f.R + ((Couleurs[planche[s + 2]] - f.R) * k >> 8));
            }
        }
        Directory.CreateDirectory(Path.GetDirectoryName(fichier)!); Coder(new JpegBitmapEncoder { QualityLevel = 88 }, BitmapSource.Create(c, c, 96, 96, PixelFormats.Bgr32, null, p, c * 4), fichier);
    }
}
