using System.Diagnostics;
using System.Globalization;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DungeonsTrainer.Moteur;

namespace DungeonsTrainer;

/// <summary>Carte devant le vrai jeu : images, sol à distance, relevé de tout ce que le monde contient. Le joueur ne bouge pas.</summary>
sealed class EssaiMonde(Machine m, string dossier, Action<string> dire)
{
    T L<T>(Func<Jeu, T> f, int max = 15000) { var t = m.Demander(f); if (!t.Wait(max)) throw new Exception("le moteur ne répond pas"); return t.Result; }
    Plan Plan() => L(j => Cartographe.Lire(j, j.Textes, j.Titres));
    static void Png(string f, byte[] bgra, int l, int h, bool opaque = true)
    {
        var b = BitmapSource.Create(l, h, 96, 96, opaque ? PixelFormats.Bgr32 : PixelFormats.Bgra32, null, bgra, l * 4); var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(b)); using var s = File.Create(f); p.Save(s);
    }

    /// <summary>Quelques carreaux autour du joueur, et les petites cartes du jeu.</summary>
    public void Images(int nombre)
    {
        Directory.CreateDirectory(dossier); var tous = L(Copiste.Carreaux); dire($"{tous.Count} carreaux : " + string.Join(", ", tous.GroupBy(c => c.Region).Select(g => $"{g.Key} {g.Count()} ({g.Min(c => c.Colonne)}-{g.Max(c => c.Colonne)} x {g.Min(c => c.Ligne)}-{g.Max(c => c.Ligne)})")));
        var plan = Plan(); var ici = L(j => j.Position()); var r = plan.Regions.First(r => r.Contient(ici)); var (x, y) = r.Projeter(ici); int cx = (int)(x / Region.Carreau), cy = (int)((y + r.Debord) / Region.Carreau); dire($"joueur {ici} sur {r.Nom} : bloc {x:0},{y:0}, carreau {cx},{cy}");
        var choix = tous.Where(c => c.Region == r.Nom).OrderBy(c => Math.Max(Math.Abs(c.Colonne - cx), Math.Abs(c.Ligne - cy))).Take(nombre).ToList(); var copiste = new Copiste(); var t = Stopwatch.StartNew();
        try
        {
            foreach (var c in choix)
            {
                t.Restart(); ulong tex = L(j => copiste.Charger(j, c.Image)); long a = t.ElapsedMilliseconds; if (tex == 0) { dire($"{c.Colonne},{c.Ligne} : pas d'image"); continue; } int n = 0; while (!L(j => copiste.Prete(j, tex)) && n++ < 100) Thread.Sleep(50); long b = t.ElapsedMilliseconds;
                var px = L(j => copiste.Dessiner(j, [(tex, 0, 0, 1024, 1024)], 1024)); Png(Path.Combine(dossier, $"{c.Region}_{c.Colonne:00}_{c.Ligne:00}.png"), px, 1024, 1024); dire($"{c.Colonne},{c.Ligne} {L(j => j.U.NomObjet(tex))} : chargée en {a} ms, nette à {b} ms (attente {n}), dessinée à {t.ElapsedMilliseconds} ms ; opacité {px.Where((_, i) => i % 4 == 3).Min()}-{px.Where((_, i) => i % 4 == 3).Max()}");
            }
        }
        finally { L(j => { copiste.Terminer(j); return 0; }); }
    }

    /// <summary>Fait le tour des cartes avec une source de chargement empruntée, et note tout ce que le jeu y prépare.</summary>
    public void Moisson(string[] regions)
    {
        Directory.CreateDirectory(dossier); var plan = Plan(); var vus = new Dictionary<string, (string E, Vec3 P)>(); string fichier = Path.Combine(dossier, "moisson.txt"); if (File.Exists(fichier)) using (var f = new StreamReader(fichier)) foreach (var (e, p) in Releve.Lire(f)) vus[Releve.Ligne(e, p)] = (e, p);
        int Noter() { var l = L(Tout); int n = 0; foreach (var (e, p) in l) if (vus.TryAdd(Releve.Ligne(e, p), (e, p))) n++; return n; }
        void Garder() => File.WriteAllLines(fichier, vus.Values.GroupBy(v => v.E).OrderBy(g => g.Key).Select(g => g.Key + " " + string.Join(" ", g.OrderBy(v => v.P.X).Select(v => Releve.Ligne("", v.P).Trim()))));
        var exploration = Exploration(); var cases = L(Cases); dire($"{cases.Count} cases du monde, {Noter()} choses déjà chargées"); var s = L(j => new Sonde(j)); const double pas = 170;
        try
        {
            foreach (var r in plan.Regions.Where(r => regions.Contains(r.Nom)))
            {
                var points = new List<Vec3>(); for (double x = r.MinX + pas / 2; x < r.MaxX + pas / 2; x += pas) for (double y = r.MinY + pas / 2; y < r.MaxY + pas / 2; y += pas) { var p = new Vec3(x * 100, y * 100, 3000); if (cases.Any(c => Math.Abs(c.X - p.X) < 11800 && Math.Abs(c.Y - p.Y) < 11800)) points.Add(p); }
                dire($"{r.Nom} : {points.Count} arrêts"); int q = 0; var tr = Stopwatch.StartNew();
                foreach (var p in points)
                {
                    var t = Stopwatch.StartNew(); L(_ => { s.Envoyer(p, 128); return 0; }); int n = 0; Thread.Sleep(120); while (!L(_ => s.Prete) && n++ < 160) Thread.Sleep(50); int a = Noter(); Thread.Sleep(260); a += Noter(); Garder(); dire($"  {++q}/{points.Count} {p.X / 100:0},{p.Y / 100:0} : {t.ElapsedMilliseconds} ms{(n >= 160 ? " (pas fini)" : "")}, +{a}, total {vus.Count}");
                }
                dire($"{r.Nom} fait en {tr.Elapsed.TotalSeconds:0} s");
            }
        }
        finally { L(_ => { s.Rendre(); return 0; }); Garder(); }
        Comparer(exploration); dire(string.Join(Environment.NewLine, vus.Values.Where(v => Releve.Utile(v.E)).GroupBy(v => v.E).OrderBy(g => g.Key).Select(g => $"  {g.Count(),4} {g.Key}")));
    }

    /// <summary>Exploration du joueur, pour vérifier qu'un essai ne dévoile rien.</summary>
    Dictionary<string, byte[]> Exploration() => L(j => new Cartographe.Observateur(j).Explorees()).ToDictionary(b => b.Region, b => b.Cases);
    void Comparer(Dictionary<string, byte[]> avant)
    {
        var apres = Exploration(); foreach (var (r, c) in apres) { int plus = avant.TryGetValue(r, out var a) ? c.Zip(a).Count(x => x.First != x.Second) : c.Count(v => v > 0); dire($"exploration {r} : {c.Count(v => v > 0)} cases vues, {plus} changées"); }
        foreach (string r in avant.Keys.Except(apres.Keys)) dire($"exploration {r} : disparue");
    }

    /// <summary>« Y aller » sur un point quelconque, comme le fait la carte, puis retour. Seulement là où le joueur est déjà allé.</summary>
    public void Trajet(int nombre)
    {
        var plan = Plan(); var depart = L(j => j.Position()); var r = plan.Regions.First(x => x.Contient(depart)); var brume = L(j => new Cartographe.Observateur(j).Explorees()).First(b => b.Region == r.Nom); var avant = Exploration();
        bool Vu(double x, double y) { int l = (int)((brume.X1 - x) / Brume.Pas), c = (int)((y - brume.Y0) / Brume.Pas); for (int dl = -1; dl <= 1; dl++) for (int dc = -1; dc <= 1; dc++) { int a = l + dl, b = c + dc; if (a < 0 || b < 0 || a >= brume.Lignes || b >= brume.Colonnes || brume.Cases[a * brume.Colonnes + b] < 200) return false; } return true; }
        var terrain = DungeonsTrainer.Interface.Atlas.Instance.Terrain(r.Nom) ?? throw new Exception("terrain absent"); var hasard = new Random(7); var buts = new List<Vec3>(); for (int i = 0; i < 4000 && buts.Count < nombre; i++) { double a = hasard.NextDouble() * Math.Tau, d = 90 + hasard.NextDouble() * 160; var v = new Vec3(depart.X + Math.Cos(a) * d * 100, depart.Y + Math.Sin(a) * d * 100, 0); if (Vu(v.X / 100, v.Y / 100) && buts.All(b => Math.Abs(b.X - v.X) + Math.Abs(b.Y - v.Y) > 6000)) buts.Add(v); }
        dire($"départ {depart} sur {r.Nom}, {buts.Count} buts dans les zones déjà vues"); if (buts.Count == 0) return;
        (double, long) Partir(Vec3 but) { L(j => { j.Voyager(but); return 0; }); var c = Stopwatch.StartNew(); double d = 1e9; int stable = 0; while (c.ElapsedMilliseconds < 20000 && stable < 4) { Thread.Sleep(250); try { d = L(j => j.ModeMouvement == 1 ? j.Position().Distance(but) : 1e9); } catch { d = 1e9; } stable = d < 1500 ? stable + 1 : 0; } return (d, c.ElapsedMilliseconds); }
        const string Abri = "SW_Status_Invulnerable_GE"; bool abri = false; string fichier = Path.Combine(dossier, "moisson.txt"); var vus = new Dictionary<string, (string E, Vec3 P)>(); if (File.Exists(fichier)) using (var f = new StreamReader(fichier)) foreach (var (e, p) in Releve.Lire(f)) vus[Releve.Ligne(e, p)] = (e, p);
        void Relever(int fois) { int n = 0; for (int i = 0; i < fois; i++) { foreach (var (e, p) in L(Tout)) if (vus.TryAdd(Releve.Ligne(e, p), (e, p))) n++; Thread.Sleep(60); } File.WriteAllLines(fichier, vus.Values.GroupBy(v => v.E).OrderBy(g => g.Key).Select(g => g.Key + " " + string.Join(" ", g.OrderBy(v => v.P.X).Select(v => Releve.Ligne("", v.P).Trim())))); dire($"  relevé : {n} choses de plus"); }
        try
        {
            L(j => { if (!j.AEffet(Abri)) { j.AppliquerStatut("SW.Status.Invulnerable.Infinite"); abri = true; } return 0; });
            foreach (var v in buts)
            {
                if (r.Poser(terrain, v) is not { } p) { dire($"  {v.X / 100:0},{v.Y / 100:0} : rien où se poser"); continue; }
                var (d, ms) = Partir(p); Thread.Sleep(1200); dire($"  {v.X / 100:0},{v.Y / 100:0} : debout à {p.Z / 100:0.0} prévu, arrivé à {d / 100:0.0} blocs en {ms} ms, hauteur finale {L(j => j.Position()).Z / 100:0.0}");
            }
        }
        finally { var (d, ms) = Partir(depart); Relever(16); if (abri) L(j => { j.RetirerEffet(Abri); return 0; }); dire($"retour à {d / 100:0.0} blocs du départ en {ms} ms, position {L(j => j.Position())}"); Comparer(avant); }
    }

    /// <summary>Quel golem ouvre quelle serrure : le jeu garde le lien, mais ne le montre que sur place.</summary>
    public void Serrures()
    {
        string fichier = Path.Combine(dossier, "moisson.txt"); List<Vec3> lieux; using (var f = new StreamReader(fichier)) lieux = Releve.Lire(f).Where(x => x.Etiquette.Contains("KeyGolemLock")).Select(x => x.Position).ToList(); var liens = new Dictionary<string, string>(); var s = L(j => new Sonde(j)); dire($"{lieux.Count} serrures");
        try
        {
            foreach (var p in lieux)
            {
                L(_ => { s.Envoyer(p, 160); return 0; }); int n = 0; Thread.Sleep(150); while (!L(_ => s.Prete) && n++ < 120) Thread.Sleep(50); Thread.Sleep(350);
                foreach (var (cle, texte) in L(j =>
                {
                    var r = new List<(string, string)>(); j.U.LireObjets(); var sources = j.U.Instances(c => c.Contains("KeyGolemSpawner")).Where(o => j.U.ParentDe(o) != 0).ToList();
                    foreach (ulong o in j.U.Instances(c => c.Contains("KeyGolemLock")).Where(o => j.U.ParentDe(o) != 0)) try
                    {
                        ulong a = o + (ulong)j.U.Offset(o, "KeySpawner"); ulong q = j.M.Ptr(a + 24); int l = j.M.Lire<int>(a + 32); string nom = q != 0 && l is > 0 and < 300 ? System.Text.Encoding.UTF8.GetString(j.M.Octets(q, l)).TrimEnd('\0').Split('.')[^1] : ""; ulong g = sources.FirstOrDefault(x => j.U.NomObjet(x) == nom);
                        r.Add((Releve.Ligne("serrure", j.Position(o)), g == 0 ? $"{nom} pas chargé" : Releve.Ligne(j.U.NomA(g + (ulong)j.U.Offset(g, "MobToSpawn")), j.Position(g))));
                    } catch (ErreurMoteur) { } return r;
                })) if (!liens.TryGetValue(cle, out var deja) || deja.EndsWith("pas chargé")) liens[cle] = texte;
            }
        }
        finally { L(_ => { s.Rendre(); return 0; }); }
        foreach (var (k, v) in liens.OrderBy(x => x.Key)) dire($"  {k} → {v}"); File.WriteAllLines(Path.Combine(dossier, "serrures.txt"), liens.Select(x => $"{x.Key} {x.Value}"));
    }

    static ulong[] Ouverts(Jeu j) => [.. j.Elements("CommonUI.CommonActivatableWidget").Where(w => j.Appeler(w, "CommonUI.CommonActivatableWidget.IsActivated").Vrai())];
    /// <summary>Referme le menu du jeu qu'un essai a ouvert : la carte n'est qu'un de ses onglets.</summary>
    public void Fermer()
    {
        L(j => { foreach (ulong w in Ouverts(j)) if (j.U.NomClasse(w).Contains("InGameNavigation")) j.Appeler(w, "CommonUI.CommonActivatableWidget.DeactivateWidget"); return 0; }); Thread.Sleep(1500); dire("menu refermé : " + L(j => string.Join(" ", Ouverts(j).Select(j.U.NomClasse))));
    }

    /// <summary>Le mod sans brouillard : mini-carte, grande carte ouverte par le jeu lui-même, puis retour à la normale. Une photo à chaque étape.</summary>
    public void Voile(DungeonsTrainer.Mods.ListeMods liste)
    {
        var avant = Exploration(); void Photo(string n) { var p = new ProcessStartInfo(Environment.GetEnvironmentVariable("CAP")!) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }; foreach (string a in new[] { "UnrealWindow", Path.Combine(dossier, n + ".png"), "2" }) p.ArgumentList.Add(a); using var q = Process.Start(p)!; q.WaitForExit(20000); }
        string Etat() => L(j =>
        {
            ulong c = j.U.Champ(j.Controleur, "MiniMapComponent"), m = c == 0 ? 0 : j.U.Champ(c, "Material"); var nom = j.Statique("Engine.KismetStringLibrary.Conv_StringToName", ("InString", j.Texte("FogOfWarEnabled"))).Nom(); string mini = m == 0 ? "absente" : j.Appeler(m, "Engine.MaterialInstanceDynamic.K2_GetScalarParameterValue", ("ParameterName", nom)).Reel().ToString("0.##");
            return $"mini-carte {mini}, grande carte " + string.Join(" ", j.Elements("Angelscript.AS_WorldMapMapGrid").Select(w => { ulong i = j.U.Champ(w, "FogOfWarImage"); return i == 0 ? "sans image" : j.M.Lire<float>(i + (ulong)j.U.Offset(i, "RenderOpacity")).ToString("0.##"); }).DefaultIfEmpty("jamais ouverte"));
        });
        void Ouvrir() => L(j =>
        {
            ulong sous = j.U.Instances(c => c == "EnhancedInputLocalPlayerSubsystem").First(o => j.U.ParentDe(o) != 0), ia = j.U.Instances(c => c == "InputAction").First(o => j.U.NomObjet(o) == "IA_OpenUI_WorldMap"); var v = new byte[32]; BitConverter.GetBytes(1.0).CopyTo(v, 0);
            j.Statique("AngelscriptEnhancedInput.EnhancedInputLocalPlayerSubsystemScriptMixinLibrary.InjectInputForAction", ("Subsystem", sous), ("Action", ia), ("RawValue", v), ("Modifiers", new byte[16]), ("Triggers", new byte[16])); return 0;
        });
        string Cartes() => L(j => "écrans ouverts : " + string.Join(" ", Ouverts(j).Select(j.U.NomClasse)));
        var mod = liste.Devoilee; dire("au départ : " + Etat()); Photo("voile-0-normal");
        try
        {
            mod.Allume = true; Thread.Sleep(900); dire("mod allumé : " + Etat() + (mod.Erreur is { } x ? " ERREUR " + x : "")); Photo("voile-1-mini");
            Ouvrir(); Thread.Sleep(3500); dire("carte demandée : " + Cartes() + " ; " + Etat()); Photo("voile-2-carte-sans");
            mod.Allume = false; Thread.Sleep(900); dire("mod éteint : " + Etat()); Photo("voile-3-carte-avec");
            mod.Allume = true; Thread.Sleep(900); dire("mod rallumé : " + Etat()); Photo("voile-4-carte-sans");
        }
        finally
        {
            Fermer(); dire("carte refermée : " + Cartes()); mod.Allume = false; Thread.Sleep(900); dire("à la fin : " + Etat()); Photo("voile-5-fin"); Comparer(avant);
        }
    }

    /// <summary>Tout ce que le jeu garde prêt dans les zones chargées, sans tri.</summary>
    static List<(string, Vec3)> Tout(Jeu j)
    {
        const int pas = 0x1A0; var r = new List<(string, Vec3)>(); ulong a = j.U.Instances(c => c == "SWActorStreamingSubsystem").FirstOrDefault(o => j.U.ParentDe(o) == j.Monde); if (a == 0) return r; ulong q = j.M.Ptr(a + 0xA8); int n = j.M.Lire<int>(a + 0xB0); if (q == 0 || n is <= 0 or > 20000) return r; var d = j.M.Bloc(q, n * pas);
        for (int i = 0; i < n; i++) { string t = j.U.NomA(d, i * pas); int o = i * pas + 0x40; var p = new Vec3(BitConverter.ToDouble(d, o), BitConverter.ToDouble(d, o + 8), BitConverter.ToDouble(d, o + 16)); if (t.StartsWith("SW.") && Math.Abs(p.X) < 1e7 && Math.Abs(p.Y) < 1e7 && p != default) r.Add((t + (t.Contains(".LootActor.") && AuSort(j, d, i * pas) ? "?" : ""), p)); }
        bool Vrai(ulong o, string n) { var p = j.U.Prop(o, n); return (j.M.Lire<byte>(o + (ulong)(p.Offset + p.OctetBool)) & p.MasqueBool) != 0; } string Tag(ulong o, string n) => j.U.NomA(o + (ulong)j.U.Offset(o, n));
        j.U.LireObjets(); foreach (ulong o in j.U.Instances(c => c is "SWMapActor" or "BP_Chest_Hidden_C" or "SpawnVolume" || c.Contains("KeyGate") || c.Contains("KeyGolem") && c.StartsWith("BP_")))
        {
            if (j.U.ParentDe(o) == 0) continue;
            try
            {
                string c = j.U.NomClasse(o); var p = j.Position(o); if (p == default) continue;
                if (c == "SpawnVolume") { if (Tag(o, "SpawnDataTag") == "SW.SpawnDefinition.Storminator") r.Add((Tag(o, "SpawnIdentityTag") + "#gene", p)); }
                else if (c.Contains("Key")) r.Add(($"SW.{c}#cle", p));
                else if (Tag(o, "TypeTag") is { } t && t.StartsWith("SW.")) r.Add((t + (c == "SWMapActor" ? "#place" : "#cache") + (Vrai(o, "DelaySpawn") ? "!" : ""), p));
            }
            catch (ErreurMoteur) { }                                                                       // un acteur en train de partir n'a plus de place
        }
        return r;
    }

    /// <summary>Endroit où le jeu tire au sort un coffre ou des pots : son mécanisme lié est là, mais ne mène à rien.</summary>
    static bool AuSort(Jeu j, byte[] d, int e)
    {
        ulong q = BitConverter.ToUInt64(d, e + 0x148); int n = BitConverter.ToInt32(d, e + 0x150);
        for (int i = 0; q != 0 && i < n && i < 12; i++) if (j.U.NomA(q + (ulong)(i * 0x20)) == "SW.InstanceData.LinkedGimmickData") { ulong m = j.M.Ptr(q + (ulong)(i * 0x20) + 16); return m != 0 && j.U.NomA(m + 8) == "None"; }
        return false;
    }

    /// <summary>Centre de chaque case du monde.</summary>
    static List<Vec3> Cases(Jeu j)
    {
        var r = new List<Vec3>(); foreach (ulong c in j.U.Instances(c => c == "WorldPartitionRuntimeCellDataSpatialHash")) { var p = j.M.Lire<Vec3>(c + (ulong)j.U.Offset(c, "Position")); if (Math.Abs(p.X) < 1e6 && Math.Abs(p.Y) < 1e6) r.Add(p); } return r;
    }
}

/// <summary>
/// Fait charger au jeu un endroit du monde sans y envoyer le joueur. Le jeu garde des sources de chargement en réserve, pour ses propres
/// téléportations : on en emprunte une qui dort, on l'envoie sur place, puis on la rend comme on l'a trouvée.
/// </summary>
sealed class Sonde(Jeu j)
{
    const string Source = "Engine.WorldPartitionStreamingSourceComponent."; ulong _acteur, _source, _rayon; Vec3 _avant; float _rayonAvant;

    void Emprunter()
    {
        int offset = -1; foreach (ulong a in j.U.Instances(c => c == "StreamingSourcePooled").Reverse())
        {
            if (j.U.ParentDe(j.U.ParentDe(a)) != j.Monde) continue; ulong s = j.U.Champ(a, "StreamingSourceComponent"); if (s == 0) continue; var actif = j.U.Prop(s, "bStreamingSourceEnabled"); if ((j.M.Lire<byte>(s + (ulong)(actif.Offset + actif.OctetBool)) & actif.MasqueBool) != 0) continue;
            ulong f = s + (ulong)j.U.Offset(s, "Shapes"), q = j.M.Ptr(f); int n = j.M.Lire<int>(f + 8); if (n > 1 || n == 1 && q == 0) continue; if (offset < 0) offset = j.U.Proprietes(j.U.Trouver("Engine.StreamingSourceShape"))["Radius"].Offset;
            _acteur = a; _source = s; _avant = j.Position(a); _rayon = n == 1 ? q + (ulong)offset : 0; _rayonAvant = n == 1 ? j.M.Lire<float>(_rayon) : 0; return;       // sans forme, elle charge à la distance habituelle du jeu
        }
        throw new Exception("aucune source de chargement libre");
    }
    void Verifier() { if (!j.U.Existe(_acteur) || !j.U.Existe(_source)) { _acteur = 0; throw new ObjetDisparu(); } }

    /// <summary>Charge ce qui entoure un endroit, à tant de blocs à la ronde.</summary>
    public void Envoyer(Vec3 v, double blocs) { if (_acteur == 0) Emprunter(); Verifier(); if (_rayon != 0) j.M.Ecrire(_rayon, (float)blocs * 100); j.Deplacer(v, _acteur); j.Appeler(_source, Source + "EnableStreamingSource"); }
    public bool Prete { get { Verifier(); return j.Appeler(_source, Source + "IsStreamingCompleted").Vrai(); } }
    public void Rendre()
    {
        if (_acteur == 0) return; if (j.U.Existe(_acteur) && j.U.Existe(_source)) { j.Appeler(_source, Source + "DisableStreamingSource"); if (_rayon != 0) j.M.Ecrire(_rayon, _rayonAvant); j.Deplacer(_avant, _acteur); } _acteur = 0;
    }
}
