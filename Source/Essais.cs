using System.Diagnostics;
using System.Text;
using DungeonsTrainer.Moteur;

namespace DungeonsTrainer;

/// <summary>Contrôles du moteur sur le jeu ouvert : « Minecraft Dungeons II Trainer.exe » --essai fichier.txt étape…</summary>
static class Essais
{
    static readonly StringBuilder S = new();
    static void Dire(string t) { S.AppendLine(t); }

    public static int Lancer(string[] a)
    {
        string sortie = a[1]; int code = 0;
        if (a[2] == "mods") { try { Mods(a.Skip(3).ToArray()); } catch (Exception e) { Dire("ECHEC " + e); code = 1; } File.WriteAllText(sortie, S.ToString(), Encoding.UTF8); return code; }
        if (a[2] == "vivant") { try { Vivant(a.Skip(3).ToArray()); } catch (Exception e) { Dire("ECHEC " + e); code = 1; } File.WriteAllText(sortie, S.ToString(), Encoding.UTF8); return code; }
        try { foreach (var e in a.Skip(2)) { Dire($"== {e}"); Etape(e); } }
        catch (Exception e) { Dire("ECHEC " + e); code = 1; }
        File.WriteAllText(sortie, S.ToString(), Encoding.UTF8); return code;
    }

    static Jeu? _j;
    static Jeu J => _j ??= new Jeu(Process.GetProcessesByName("Dungeons-WinGDK-Shipping").First(p => Natif.FenetreDuJeu(p.Id).Fenetre != 0).Id);

    static void Etape(string e)
    {
        var t = Stopwatch.StartNew();
        switch (e)
        {
            case "lecture":
                Dire($"objets {J.U.NombreObjets}, liaison {t.ElapsedMilliseconds} ms, dossier {J.Chemin}");
                Dire($"en jeu {J.Actualiser()}"); if (J.Pion == 0) return;
                Dire($"pion {J.U.NomClasse(J.Pion)} controleur {J.U.NomClasse(J.Controleur)} position {J.Position()} hote {J.EstHote()} joueurs {J.Joueurs()} mode {J.ModeMouvement} zoom {J.ZoomActuel} fov {J.Champ} orientation {J.Orientation}");
                Dire("attributs " + J.NomsAttributs.Count() + " : " + string.Join(" ", new[] { "Health", "HealthMax", "Level", "XP", "XPForNextLevel", "Emeralds", "SpringStone", "EnchantmentPoints", "RollCharges", "BaseDamageMultiplier" }.Select(n => $"{n}={J.Lire(n)}")));
                Dire("effets " + string.Join(", ", J.Effets(J.Capacites).Select(x => $"{x.Nom}({x.Duree})")));
                Dire("sac " + string.Join(", ", J.Inventaire().Select(o => $"{o.Etiquette} p{o.Puissance} {o.Rarete} [{o.Emplacement}]")));
                break;
            case "verrou":   // sans le jeu : rien ne doit pouvoir allumer un mod réservé à l'hôte
            {
                var l = new DungeonsTrainer.Mods.ListeMods(); var packs = DungeonsTrainer.Mods.Pack.Tous(l); int fautes = 0; void V(string quoi, bool bon) { if (!bon) fautes++; Dire($"{(bon ? "ok" : "??")} {quoi}"); }
                static string Texte(Dictionary<string, string> d) => string.Join(" ", d.OrderBy(x => x.Key).Select(x => x.Key + "=" + x.Value));
                void Allumer() { foreach (var m in l.Tous) if (!m.Actif && m is not DungeonsTrainer.Mods.Laboratoire && m.Id != "vue") m.Declencher(); foreach (var a in l.Tous.OfType<DungeonsTrainer.Mods.ActionMod>()) a.Declencher(); foreach (var c in l.Tous.OfType<DungeonsTrainer.Mods.Compteur>()) c.Declencher(); l.Labo.Bloquer("MovementSpeed", 700); }
                var reserves = l.Tous.Where(m => !m.Local).ToList(); var libres = l.Tous.Where(m => m.Local).ToList(); Dire($"{l.Tous.Count} mods, {reserves.Count} réservés à l'hôte, {libres.Count} libres : " + string.Join(", ", libres.Select(m => m.Nom)));
                Allumer(); l["vue"].Charger("3"); string avant = Texte(l.Capturer()); string Part(bool libre) => Texte(l.Capturer().Where(x => l[x.Key].Local == libre).ToDictionary()); string rAvant = Part(false), lAvant = Part(true); int n = l.Verrouiller(true); V($"passage invité : {n} mods éteints, aucun réservé allumé", n > 0 && reserves.All(m => !m.Actif && m.Verrouille)); V("les mods libres n'ont pas bougé", libres.All(m => !m.Verrouille) && Part(true) == lAvant);
                V("ce qui attend sera gardé à la fermeture", Texte(l.Capturer(true)) == avant); V("un profil enregistré maintenant n'a que les mods libres", l.Capturer().Keys.All(k => l[k].Local));
                foreach (var m in reserves) m.AFaire = false; Allumer(); foreach (var p in packs) p.Basculer(); foreach (var m in l.Tous.OfType<DungeonsTrainer.Mods.Reglage>()) if (m.Verrouille) m.Valeur = m.Max; foreach (var m in l.Tous.OfType<DungeonsTrainer.Mods.Choix>()) if (m.Verrouille) m.Index = 2;
                int refus = l.Charger(avant.Split(' ').Select(x => x.Split('=', 2)).ToDictionary(x => x[0], x => x[1])); V($"touches, curseurs, packs, labo et profil refusés ({refus} dans le profil)", refus == n && reserves.All(m => !m.Actif && !m.AFaire)); V("packs verrouillés : " + packs.Count(p => p.Verrouille), packs.All(p => p.Verrouille));
                n = l.Verrouiller(false); V($"retour hôte : {n} mods rallumés, réglages identiques", Part(false) == rAvant && l.Tous.All(m => !m.Verrouille) && packs.All(p => !p.Verrouille)); l.Verrouiller(true); l.EteindreTout(); V("« tout éteindre » vide aussi l'attente", l.EnAttente == 0 && l.Verrouiller(false) == 0 && l.Tous.All(m => !m.Actif));
                Dire(fautes == 0 ? "RESULTAT ok" : $"RESULTAT {fautes} faute(s)"); break;
            }
            case "touches":
            {
                var u = J.U; ulong st = u.Trouver("EnhancedInput.EnhancedActionKeyMapping"); var ps = u.Proprietes(st); int taille = J.M.Lire<int>(st + 0x58);
                Dire("champs " + string.Join(", ", ps.Values.Select(p => $"{p.Nom}@{p.Offset}:{p.Genre}")) + " taille " + taille);
                foreach (ulong c in u.Instances(n => n == "InputMappingContext"))
                    foreach (var p in u.Proprietes(u.ClasseDe(c)).Values.Where(p => p.Genre is "ArrayProperty" or "StructProperty"))
                    {
                        ulong a = c + (ulong)p.Offset; ulong q = J.M.Ptr(a); int n = J.M.Lire<int>(a + 8); if (q == 0 || n is <= 0 or > 300) continue;
                        Dire(u.NomObjet(c) + "." + p.Nom + " : " + string.Join(" | ", Enumerable.Range(0, n).Select(i => { ulong e = q + (ulong)(i * taille); return u.NomObjet(J.M.Ptr(e + (ulong)ps["Action"].Offset)) + "=" + u.NomA(e + (ulong)ps["Key"].Offset); }).Where(x => !x.Contains("Gamepad"))));
                    }
                break;
            }
            case "catalogue":
            {
                J.Actualiser(); J.PreparerPont(); var c = Stopwatch.StartNew(); long T() { long x = c.ElapsedMilliseconds; c.Restart(); return x; }
                var o = Catalogue.Objets(J); Dire($"objets {o.Count} en {T()} ms : " + string.Join(", ", o.GroupBy(x => x.Type).Select(g => $"{g.Key} {g.Count()} ({g.Count(x => x.Unique)} uniques)"))); foreach (var x in o.Where((_, i) => i % 23 == 0)) Dire($"   {x.Titre} | {x.Type} | {x.Detail} | {x.Etiquette}");
                Dire("doublons de titre : " + string.Join(", ", o.GroupBy(x => x.Titre + "/" + x.Type).Where(g => g.Count() > 1).Select(g => g.Key + " ×" + g.Count() + " " + string.Join("+", g.Select(x => x.Etiquette.Split('.').Last()))).Take(12)));
                var m = Catalogue.Monstres(J); Dire($"monstres {m.Count} en {T()} ms : " + string.Join(", ", m.GroupBy(x => x.Famille).Select(g => $"{g.Key} {g.Count()}"))); Dire("   " + string.Join(" | ", m.Where(x => x.Variante != "" || x.Famille == "Habitants").Select(x => x.Titre + " (" + x.Detail + ")")));
                var s = Catalogue.Stations(J); Dire($"stations {s.Count} en {T()} ms"); foreach (var g in s.GroupBy(x => x.RegionTitre)) Dire("   " + g.Key + " : " + string.Join(", ", g.Select(x => x.Titre)));
                var l = Catalogue.Lieux(J); Dire($"lieux {l.Count} en {T()} ms"); foreach (var g in l.GroupBy(x => x.Region)) Dire("   " + g.Key + " : " + string.Join(", ", g.Select(x => x.Titre)));
                var r = new[] { "Common", "Rare", "Unique", "Special" }.Select(x => "SW.Rarity." + x).ToArray(); Dire("raretes " + string.Join(", ", J.Titres(r)));
                Dire("puissance conseillee " + string.Join(", ", new[] { 1, 5, 10, 20, 30, 50, 75, 100 }.Select(n => n + ":" + J.Statique("SWCoreGameplay.SWPlayerScalingUtil.GetTargetItemPowerForThreatLevel", ("ThreatLevel", n)).Entier())));
                Dire($"heure {J.Heure()} vitesse FOV {J.Champ} variables r.Fog={J.VariableConsole("r.Fog")} t.MaxFPS={J.VariableConsole("t.MaxFPS")} sp={J.VariableConsole("r.ScreenPercentage")} sq={J.VariableConsole("r.ShadowQuality")} sharp={J.VariableConsole("r.Tonemapper.Sharpen")} vd={J.VariableConsole("r.ViewDistanceScale")} mb={J.VariableConsole("r.MotionBlurQuality")} dof={J.VariableConsole("r.DepthOfFieldQuality")}");
                J.Dispose(); _j = null; break;
            }
            case "zoom":
            {
                J.Actualiser(); J.PreparerPont(); var u = J.U; ulong b = u.Champ(J.Pion, "CameraSpringArm"); var ps = u.Proprietes(u.ClasseDe(b)).Values.Where(p => p.Genre is "FloatProperty" or "DoubleProperty").ToList();
                Dictionary<string, double> F() => ps.GroupBy(p => p.Nom).ToDictionary(g => g.Key, g => g.First().Genre == "FloatProperty" ? J.M.Lire<float>(b + (ulong)g.First().Offset) : J.M.Lire<double>(b + (ulong)g.First().Offset));
                var a0 = F(); Dire(string.Join(" ", a0.Select(x => $"{x.Key}={x.Value:0.##}")));
                J.Zoom(6500); for (int i = 0; i < 4; i++) { Thread.Sleep(250); var a1 = F(); Dire($"t+{(i + 1) * 250} : " + string.Join(" ", a1.Where(x => Math.Abs(x.Value - a0[x.Key]) > 0.01).Select(x => $"{x.Key}:{a0[x.Key]:0.##}>{x.Value:0.##}"))); }
                J.Zoom(0); Thread.Sleep(1500); var a2 = F(); Dire("rendu : " + string.Join(" ", a2.Where(x => Math.Abs(x.Value - a0[x.Key]) > 0.01).Select(x => $"{x.Key}:{a0[x.Key]:0.##}>{x.Value:0.##}"))); J.Dispose(); _j = null; break;
            }
            case "ombre":
            {
                J.Actualiser(); J.PreparerPont(); float Marche() => J.M.Lire<float>(J.Mouvement + (ulong)J.U.Offset(J.Mouvement, "MaxWalkSpeed")); string E() => $"attribut={J.Lire("MovementSpeed")} multiplicateur={J.Lire("MovementSpeedMultiplier")} MaxWalkSpeed={Marche()} mode={J.ModeMouvement} effets={string.Join(",", J.Effets(J.Capacites).Where(x => x.Duree > 0).Select(x => x.Nom + ":" + x.Duree))}";
                Dire("avant  " + E()); J.SeDonner("SW_Status_ShadowForm_GE"); Thread.Sleep(250); Dire("applique " + E()); for (int i = 0; i < 8; i++) { Thread.Sleep(250); Dire($"force +{(i + 1) * 250} " + E()); }
                J.RetirerEffet("SW_Status_ShadowForm_GE"); Thread.Sleep(300); Dire("rendu  " + E()); J.Dispose(); _j = null; break;
            }
            case "coffres":
            {
                J.Actualiser(); J.PreparerPont(); var u = J.U; var ici = J.Position(); ulong cl = J.Classe("Dungeons.LootActor");
                Dire("LootActor : " + string.Join(", ", u.Proprietes(cl).Values.Where(p => p.Offset >= 0x2e0).Select(p => $"{p.Nom}@{p.Offset:x}:{p.Genre}:{p.Taille}"))); Dire("classes : " + string.Join(", ", u.ClassesFilles("LootActor").Take(60)));
                foreach (ulong a in J.Acteurs("Dungeons.LootActor").Where(u.Existe).OrderBy(a => J.Position(a).Distance(ici)).Take(14))
                {
                    var ps = u.Proprietes(u.ClasseDe(a)); string V(string n) => !ps.TryGetValue(n, out var p) ? "?" : p.Genre == "BoolProperty" ? J.M.Lire<byte>(a + (ulong)p.Offset).ToString() : p.Genre == "ArrayProperty" ? "n" + J.M.Lire<int>(a + (ulong)p.Offset + 8) : p.Genre + "=" + J.M.Lire<int>(a + (ulong)p.Offset);
                    Dire($"{u.NomClasse(a)} d={J.Position(a).Distance(ici):0} verrou={V("bLootUnlocked")} " + string.Join(" ", ps.Values.Where(p => p.Nom.Contains("Activ") || p.Nom.Contains("Open") || p.Nom.Contains("Loot") || p.Nom.Contains("Unlock")).Select(p => $"{p.Nom}@{p.Offset:x}:{V(p.Nom)}")));
                }
                J.Dispose(); _j = null; break;
            }
            case "effet":
            {
                J.Actualiser(); J.PreparerPont(); var u = J.U; J.AppliquerStatut("SW.Status.ShadowForm"); Thread.Sleep(300);
                ulong l = J.Capacites + (ulong)u.Offset(J.Capacites, "ActiveGameplayEffects") + 0x130, q = J.M.Ptr(l); int n = J.M.Lire<int>(l + 8); ulong def = 0, act = 0;
                for (int i = 0; i < n; i++) { ulong a = q + (ulong)i * 0x360, d = J.M.Ptr(a + 0x18); if (d != 0 && u.NomObjet(d) == "SW_Status_ShadowForm_GE") { def = d; act = a; } }
                Dire($"definition {u.NomObjet(def)} classe {u.NomClasse(def)}"); var p = u.Proprietes(u.ClasseDe(def))["Modifiers"]; ulong mq = J.M.Ptr(def + (ulong)p.Offset); int mn = J.M.Lire<int>(def + (ulong)p.Offset + 8);
                ulong st = u.Trouver("GameplayAbilities.GameplayModifierInfo"), mg = u.Trouver("GameplayAbilities.GameplayEffectModifierMagnitude"); int taille = J.M.Lire<int>(st + 0x58); Dire($"{mn} modificateurs de {taille:x} : " + string.Join(", ", u.Proprietes(st).Values.Select(x => $"{x.Nom}@{x.Offset:x}:{x.Genre}"))); Dire("grandeur : " + string.Join(", ", u.Proprietes(mg).Values.Select(x => $"{x.Nom}@{x.Offset:x}:{x.Genre}:{x.Taille:x}")));
                int om = u.Proprietes(st)["ModifierMagnitude"].Offset, oa = u.Proprietes(st)["Attribute"].Offset, oo = u.Proprietes(st)["ModifierOp"].Offset; var pm = u.Proprietes(mg);
                for (int i = 0; i < mn; i++)
                {
                    ulong m = mq + (ulong)(i * taille), g = m + (ulong)om; ulong champ = J.M.Ptr(m + (ulong)oa + 0x10); var brut = J.M.Octets(m, taille);
                    Dire($"  {i} attribut {string.Join("/", Enumerable.Range(0, 5).Select(k => J.M.Ptr(m + (ulong)oa + (ulong)k * 8)).Where(x => x > 0x10000).Select(x => { try { return u.NomA(x + 0x20); } catch { return "?"; } }))} op {J.M.Lire<byte>(m + (ulong)oo)} type {J.M.Lire<byte>(g + (ulong)pm["MagnitudeCalculationType"].Offset)} fixe {J.M.Lire<float>(g + (ulong)pm["ScalableFloatMagnitude"].Offset + 8)} appelant {u.NomA(g + (ulong)pm["SetByCallerMagnitude"].Offset)}/{u.NomA(g + (ulong)pm["SetByCallerMagnitude"].Offset + 8)} calcul {u.NomObjet(J.M.Ptr(g + (ulong)pm["CustomMagnitude"].Offset))}");
                }
                ulong sp = u.Trouver("GameplayAbilities.GameplayEffectSpec"); Dire("spec : " + string.Join(", ", u.Proprietes(sp).Values.Select(x => $"{x.Nom}@{x.Offset:x}:{x.Genre}:{x.Taille:x}")));
                var blocs = J.M.Octets(act, 0x360); for (int o = 0; o + 16 <= 0x360; o += 8) { ulong a = BitConverter.ToUInt64(blocs, o); int c = BitConverter.ToInt32(blocs, o + 8); if (a > 0x10000 && c is > 0 and < 20 && BitConverter.ToInt32(blocs, o + 12) >= c && BitConverter.ToInt32(blocs, o + 12) < 64) { var v = J.M.Octets(a, Math.Min(64, c * 16)); Dire($"  tableau spec+{o - 0x10:x} n={c} : " + string.Join(" ", Enumerable.Range(0, v.Length / 4).Select(k => BitConverter.ToSingle(v, k * 4).ToString("0.###")))); } }
                J.RetirerEffet("SW_Status_ShadowForm_GE"); J.Dispose(); _j = null; break;
            }
            case "acteurs":
            {
                J.Actualiser(); var u = J.U; u.LireObjets(); var ici = J.Position(); var r = new System.Text.RegularExpressions.Regex("Chest|Loot|Crate|Barrel|Treasure|Container|Interact|Pickup|Item|Prop|Spawner|Shrine|Merchant|Urn|Pot", System.Text.RegularExpressions.RegexOptions.None);
                foreach (var g in u.Instances(n => r.IsMatch(n) && !n.Contains("Component") && !n.Contains("Widget") && !n.StartsWith("WBP") && !n.StartsWith("UI")).Where(a => { try { return u.EstUn(a, "Actor"); } catch { return false; } }).GroupBy(u.NomClasse).OrderByDescending(g => g.Count()).Take(45))
                    Dire($"{g.Count(),4} {g.Key}  le plus proche : {g.Select(a => { try { return J.Position(a).Distance(ici); } catch { return double.NaN; } }).Where(d => !double.IsNaN(d)).DefaultIfEmpty(-1).Min():0}");
                J.Dispose(); _j = null; break;
            }
            case "classe":
            {
                J.Actualiser(); var u = J.U; u.LireObjets(); var ici = J.Position(); var vus = new HashSet<string>();
                foreach (ulong a in u.Instances(n => n.Contains("Chest") || n.Contains("Loot") || n.Contains("Urn") || n.Contains("Breakable") || n.Contains("Destructible")).Take(400))
                {
                    ulong c = u.ClasseDe(a); string nom = u.NomObjet(c); if (!vus.Add(nom)) continue; var l = new List<string>(); for (ulong x = c; x != 0 && l.Count < 12; x = J.M.Ptr(x + 0x40)) l.Add(u.NomObjet(x)); if (!l.Contains("Actor")) continue;
                    double d; try { d = J.Position(a).Distance(ici); } catch { d = -1; } Dire($"{string.Join(" < ", l)}  d={d:0}");
                    Dire("      " + string.Join(", ", u.Proprietes(c).Values.Where(p => p.Offset >= 0x2a8).Select(p => p.Nom + ":" + p.Genre.Replace("Property", "") + (p.Genre == "BoolProperty" ? "=" + J.M.Lire<byte>(a + (ulong)p.Offset) : "")).Take(40)));
                }
                J.Dispose(); _j = null; break;
            }
            case "copies":   // sur un faux dossier de jeu, jamais sur la vraie sauvegarde
            {
                string b = Path.Combine(Path.GetTempPath(), "essai-copies-" + Environment.ProcessId), jeu = Path.Combine(b, "wgs"), dep = Path.Combine(b, "Sauvegardes"); Directory.CreateDirectory(Path.Combine(jeu, "0009", "A1")); Directory.CreateDirectory(Path.Combine(jeu, "t"));
                var alea = new Random(5); void Remplir() { foreach (var (f, n) in new[] { ("containers.index", 300), (Path.Combine("0009", "containers.index"), 512), (Path.Combine("0009", "A1", "container.1"), 40), (Path.Combine("0009", "A1", "F00D"), 90000) }) { var o = new byte[n]; alea.NextBytes(o); File.WriteAllBytes(Path.Combine(jeu, f), o); } }
                string Empreinte(string d) => string.Join(",", Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories).Order().Select(f => Path.GetRelativePath(d, f) + ":" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(f)))[..12]));
                try
                {
                    var g = new DungeonsTrainer.Fichiers.Sauvegardes(jeu, dep); Remplir(); string e1 = Empreinte(jeu); var c1 = g.Creer("Avant le boss : essai/1"); Dire($"copie « {c1.Nom} » {c1.Detail} identique {Empreinte(c1.Chemin) == e1}");
                    Remplir(); File.WriteAllText(Path.Combine(jeu, "0009", "nouveau"), "x"); string e2 = Empreinte(jeu); g.Restaurer(c1); Dire($"restauration : retour à l'état copié {Empreinte(jeu) == e1}, état remplacé mis de côté {g.Lister().Any(c => c.Nom.StartsWith("Avant restauration") && Empreinte(c.Chemin) == e2)}, copies {g.Lister().Count}");
                    Remplir(); string e3 = Empreinte(jeu); bool refus = false; using (var verrou = new FileStream(Path.Combine(jeu, "0009", "containers.index"), FileMode.Open, FileAccess.Read, FileShare.Read)) { try { g.Restaurer(c1); } catch (Exception x) { refus = true; Dire("fichier verrouillé : " + x.Message); } }
                    Dire($"échec propre {refus}, sauvegarde intacte {Empreinte(jeu) == e3}, reste {string.Join(" ", Directory.EnumerateDirectories(b).Select(Path.GetFileName))}"); g.Restaurer(c1); Dire($"nouvel essai après l'échec {Empreinte(jeu) == e1}");
                    for (int i = 1; i <= 12; i++) { string d = Path.Combine(dep, $"automatique_{DateTime.Now.AddDays(-i):yyyy-MM-dd}_10h00"); Directory.CreateDirectory(d); File.WriteAllText(Path.Combine(d, "x"), "x"); }
                    bool q1 = g.Quotidienne(), q2 = g.Quotidienne(); var auto = g.Lister().Where(c => c.Nom.StartsWith("Automatique")).ToList(); Dire($"copie du jour : faite {q1}, pas deux fois {!q2}, gardées {auto.Count}, la plus récente identique {Empreinte(auto[0].Chemin) == Empreinte(jeu)}, la plus ancienne {auto[^1].Date:d MMMM}");
                    g.Jeter(c1); Dire($"corbeille : dossier parti {!Directory.Exists(c1.Chemin)}, copies {g.Lister().Count}");
                }
                finally { Directory.Delete(b, true); }
                break;
            }
            case "guet":   // lecture seule, sans pont : note la vie des coffres pendant que le joueur joue
            {
                var vus = new Dictionary<ulong, string>(); string fichier = Environment.GetEnvironmentVariable("GUET") ?? "guet.txt"; void Note(string x) => File.AppendAllText(fichier, $"{t.Elapsed:mm\\:ss} {x}\n"); Note("début");
                while (t.Elapsed.TotalSeconds < double.Parse(Environment.GetEnvironmentVariable("GUET_S") ?? "540") && J.M.Vivant)
                {
                    try
                    {
                        if (J.Actualiser())
                        {
                            var u = J.U; u.LireObjets(); var ici = J.Position(); var ok = new Dictionary<ulong, bool>(); var la = new HashSet<ulong>();
                            foreach (ulong a in u.Instances(n => n.Contains("Loot") || n.Contains("Chest")))
                            {
                                ulong c = u.ClasseDe(a); if (!ok.TryGetValue(c, out bool b)) ok[c] = b = u.EstUn(a, "LootActor") || u.EstUn(a, "SWMapActor"); if (!b) continue;
                                la.Add(a); var d = J.M.Octets(a, 0x360); string etat = $"{u.NomClasse(a)} caché={d[u.Offset(a, "bHidden")]:x2} drapeaux={(u.EstUn(a, "LootActor") ? Convert.ToHexString(d, 0x308, 2) + " " + Convert.ToHexString(d, 0x348, 12) : "")} d={J.Position(a).Distance(ici) / 500:0}";
                                if (!vus.TryGetValue(a, out var v)) Note($"+ {a:x} {etat}"); else if (v[..v.IndexOf(" d=")] != etat[..etat.IndexOf(" d=")]) Note($"~ {a:x} {etat}"); vus[a] = etat;
                            }
                            foreach (var a in vus.Keys.Where(a => !la.Contains(a)).ToList()) { Note($"- {a:x} {vus[a]}"); vus.Remove(a); }
                        }
                    }
                    catch (Exception x) { Note("! " + x.Message); }
                    Thread.Sleep(3000);
                }
                Note("fin"); break;
            }
            case "bouge":
                for (int i = 0; i < 12; i++) { J.Actualiser(); Dire($"{J.Position()} v {J.Vitesse} devant {Natif.GetForegroundWindow() == Natif.FenetreDuJeu(J.M.Pid).Fenetre}"); Thread.Sleep(400); }
                break;
        }
        Dire($"({t.ElapsedMilliseconds} ms)");
    }

    // ---------------------------------------------------------------- actions : tout ce qui est ajouté est retiré à la fin
    static void Vivant(string[] etapes)
    {
        double seuil = 15, patience = 0; while (etapes.Length > 0 && (etapes[0].StartsWith("seuil=") || etapes[0].StartsWith("patience="))) { var kv = etapes[0].Split('='); if (kv[0] == "seuil") seuil = double.Parse(kv[1]); else patience = double.Parse(kv[1]); etapes = etapes[1..]; }
        var h = Stopwatch.StartNew(); bool Libre() { while (Inactif() < seuil && h.Elapsed.TotalSeconds < patience) Thread.Sleep(500); return Inactif() >= seuil; }
        if (!Libre()) { Dire($"utilisateur actif ({Inactif():0} s)"); return; }
        var liste = new DungeonsTrainer.Mods.ListeMods(); using var m = new Machine(liste); m.Demarrer(); for (int i = 0; i < 100 && m.Etat != Etat.EnJeu; i++) Thread.Sleep(100);
        Dire($"etat {m.Etat} {m.Detail}"); if (m.Etat != Etat.EnJeu) return;
        T L<T>(Func<Jeu, T> f) { var t = m.Demander(f); if (!t.Wait(12000)) throw new Exception("le moteur ne répond pas"); return t.Result; }
        string Attr(Photo a, Photo b) => string.Join(" ", a.Attributs.Where(x => b.Attributs.TryGetValue(x.Key, out var y) && Math.Abs(x.Value.B - y.B) > 1e-3 && x.Key is not ("Health" or "Souls" or "RangedAttackAmmoCount" or "RangedAttackCurrentAmmoPercentage")).Select(x => $"{x.Key}:{x.Value.B:0.###}>{b.Attributs[x.Key].B:0.###}"));
        foreach (var e in etapes)
        {
            if (!Libre()) { Dire($"utilisateur actif ({Inactif():0} s), arrêt avant {e}"); break; }
            Dire("== " + e); var t = Stopwatch.StartNew();
            switch (e)
            {
                case "fermer": new EssaiMonde(m, Environment.GetEnvironmentVariable("CARTE")!, Dire).Fermer(); break;
                case "serrures": new EssaiMonde(m, Environment.GetEnvironmentVariable("CARTE")!, Dire).Serrures(); break;
                case "voile": new EssaiMonde(m, Environment.GetEnvironmentVariable("CARTE")!, Dire).Voile(liste); break;
                case var x when x.StartsWith("images") || x.StartsWith("moisson") || x.StartsWith("trajet"):
                {   // images=9  moisson=Overworld,Sift  trajet=2 ; dossier : variable CARTE
                    var c = new EssaiMonde(m, Environment.GetEnvironmentVariable("CARTE")!, Dire); string v = x[(x.IndexOf('=') + 1)..]; if (x.StartsWith("images")) c.Images(int.Parse(v)); else if (x.StartsWith("trajet")) c.Trajet(int.Parse(v)); else c.Moisson(v.Split(',')); break;
                }
                case "objets":
                {
                    string Sac(List<ObjetPossede> l) => string.Join(", ", l.Select(o => $"{o.Etiquette.Replace("SW.Item.", "")}/{o.Rarete.Split('.').Last()}/{o.Puissance:0}/{o.Emplacement}").Order());
                    var photo = L(Prendre); var avant = L(j => j.Inventaire()); string s0 = Sac(avant); var modele = avant.First(o => o.Emplacement == "" && o.Puissance > 0 && o.Etiquette.Contains("Bow")); var porte = avant.FirstOrDefault(o => o.Emplacement.Contains("Ranged")); Dire($"{avant.Count} objets, modèle {modele.Etiquette}, porté {porte?.Etiquette} dans {porte?.Emplacement}");
                    var neuf = L(j => j.Ajouter(modele.Etiquette, 5, "SW.Rarity.Rare", false)); Thread.Sleep(400); ObjetPossede Voir() => L(j => j.Inventaire()).First(o => o.Identifiant == neuf.Identifiant); Dire("ajouté : " + Voir());
                    L(j => { var o = j.Inventaire().First(x => x.Identifiant == neuf.Identifiant); j.ChangerPuissance(o, 9); j.ChangerRarete(o.Identifiant, "SW.Rarity.Common"); return 0; }); Thread.Sleep(400); Dire("modifié : " + Voir());
                    if (porte != null)
                    {
                        L(j => { j.Equiper(neuf.Identifiant); return 0; }); Thread.Sleep(600); Dire("équipé : " + Voir()); L(j => { var o = j.Inventaire().First(x => x.Identifiant == neuf.Identifiant); j.ChangerPuissance(o, 11); return 0; }); Thread.Sleep(400); Dire("modifié porté : " + Voir());
                        L(j => { j.Equiper(porte.Identifiant); return 0; }); Thread.Sleep(600); Dire("ancienne arme remise : " + L(j => j.Inventaire()).First(o => o.Identifiant == porte.Identifiant));
                    }
                    L(j => { j.Recycler(neuf.Identifiant); return 0; }); Thread.Sleep(700); var apres = L(j => j.Inventaire()); Dire(Sac(apres) == s0 ? "inventaire identique à celui du départ" : $"ECART\n  {s0}\n  {Sac(apres)}");
                    var p2 = L(Prendre); Dire("attributs : " + Attr(photo, p2)); foreach (var n in new[] { "Emeralds", "SpringStone" }) { float d = p2.Attributs[n].B - photo.Attributs[n].B; if (d > 0) { L(j => { j.Ecrire(n, j.Lire(n).Base - d); return 0; }); Dire($"{n} : gain du recyclage retiré ({d}), reste {L(j => j.Lire(n))}"); } }
                    break;
                }
                case "monstres":
                {
                    var photo = L(Prendre); var tous = L(Catalogue.Monstres); var z = tous.First(x => x.Etiquette.EndsWith(".Zombie")); Dire($"{tous.Count} créatures, essai avec {z.Titre} ({z.Etiquette}) ; ennemis proches avant : {L(j => j.Ennemis(3000).Count)}");
                    liste["invincible"].Declencher(); liste["geler"].Declencher(); liste["radar"].Declencher(); Thread.Sleep(500); int n = L(j => j.Invoquer(z, 3, 600)); Thread.Sleep(1200); var ici = L(j => j.Position());
                    Dire($"{n} créés, vus : " + string.Join(" ; ", L(j => j.Ennemis(3000).Select(a => $"{j.U.NomClasse(a)} à {j.Position(a).Distance(ici):0} temps {j.M.Lire<float>(a + (ulong)j.U.Offset(a, "CustomTimeDilation"))}").ToList())));
                    Dire("radar : " + string.Join(" ; ", liste.Echos.Select(x => $"{x.Genre} {x.X:0.00},{x.Y:0.00}"))); Dire("élimination : " + L(j => j.EliminerEnnemis(3500))); Thread.Sleep(1500); Dire($"ennemis proches après : {L(j => j.Ennemis(3000).Count)}");
                    liste.EteindreTout(); Thread.Sleep(600); Dire("attributs : " + Attr(photo, L(Prendre))); break;
                }
                case "sauts":
                {
                    double Hauteur(bool relance)
                    {
                        double z0 = L(j => j.Position().Z), max = 0; L(j => { j.Appeler(j.Pion, "Engine.Character.Jump"); return 0; }); int fait = 0;
                        for (int i = 0; i < 90; i++) { Thread.Sleep(20); double z = L(j => j.Position().Z) - z0; max = Math.Max(max, z); if (relance && fait < 3 && i % 14 == 13 && L(j => j.ModeMouvement) == 3) { L(j => { j.VitesseVerticale = 1500; return 0; }); fait++; } }
                        L(j => { j.Appeler(j.Pion, "Engine.Character.StopJumping"); return 0; }); Thread.Sleep(1500); return max;
                    }
                    Dire($"saut simple {Hauteur(false):0}, avec trois relances en l'air {Hauteur(true):0}, mode final {L(j => j.ModeMouvement)}"); break;
                }
                case "pleins":
                {
                    foreach (var (id, attr, bas) in new[] { ("vie", "Health", 60f), ("soigner", "Health", 60f), ("potions", "HealthPotionCharges", 0f), ("fleches", "RangedAttackAmmoCount", 3f), ("ames", "Souls", 10f), ("roulades", "RollCharges", 0f), ("marchand", "VillageMerchantRefreshCharges", 0f) })
                    {
                        var (b0, a0) = L(j => j.Lire(attr)); L(j => { j.Ecrire(attr, bas); return 0; }); float creux = L(j => j.Lire(attr).Actuel); var c = Stopwatch.StartNew(); liste[id].Declencher(); float v = creux; while (c.ElapsedMilliseconds < 2500 && v <= creux + 0.5f) { Thread.Sleep(20); v = L(j => j.Lire(attr).Actuel); }
                        long ms = c.ElapsedMilliseconds; Thread.Sleep(150); v = L(j => j.Lire(attr).Actuel); liste[id].Eteindre(); Thread.Sleep(150); L(j => { j.Ecrire(attr, b0, a0); return 0; }); Dire($"{(v > creux ? "ok" : "??")} {id} : {attr} {a0} abaissé à {creux}, remonté à {v} en {ms} ms, rendu {L(j => j.Lire(attr))}");
                    }
                    break;
                }
                case "variables":
                {
                    foreach (var (id, v, nom) in new[] { ("brouillard", "1", "r.Fog"), ("flou", "1", "r.MotionBlurQuality"), ("profondeur", "1", "r.DepthOfFieldQuality"), ("ips", "60", "t.MaxFPS"), ("resolution", "75", "r.ScreenPercentage"), ("nettete", "1", "r.Tonemapper.Sharpen"), ("distance", "3", "r.ViewDistanceScale"), ("ombres", "2", "r.ShadowQuality") })
                    {
                        float a = L(j => j.VariableConsole(nom)); liste[id].Charger(v); Thread.Sleep(300); float m1 = L(j => j.VariableConsole(nom)); liste[id].Eteindre(); Thread.Sleep(300); float z = L(j => j.VariableConsole(nom)); Dire($"{(a != m1 && a == z ? "ok" : "??")} {id} : {nom} {a} > {m1} > {z}{(liste[id].Erreur is { } x ? " erreur " + x : "")}");
                    }
                    break;
                }
                case "moment":
                {
                    float h0 = L(j => j.Heure()); foreach (var (i, h1) in new[] { ("4", 18f), ("2", 6f) }) { liste["moment"].Charger(i); Thread.Sleep(900); float v = L(j => j.Heure()); Dire($"{(Math.Abs(v - h1) < 0.3 ? "ok" : "??")} moment={i} : heure {h0:0.00} > {v:0.00}"); }
                    liste["moment"].Eteindre(); Thread.Sleep(200); L(j => { j.ReglerHeure(h0); return 0; }); Thread.Sleep(500); Dire($"heure rendue {L(j => j.Heure()):0.00}"); break;
                }
                case "aimant":
                {
                    var photo = L(Prendre); var avant = L(j => j.Inventaire()).Select(o => o.Identifiant).ToHashSet(); var z = L(Catalogue.Monstres).First(x => x.Etiquette.EndsWith(".Zombie")); List<string> Sol() => L(j => { var ici = j.Position(); return j.Acteurs("SpicewoodGAS.SWItemActor").Where(j.U.Existe).Select(a => $"{j.U.NomClasse(a)}@{j.Position(a).Distance(ici):0}").ToList(); });
                    var debut = Stopwatch.StartNew(); if (Sol() is { Count: > 0 } deja) { Dire($"{deja.Count} objets déjà au sol : essai sauté"); break; }
                    liste["invincible"].Declencher(); liste["geler"].Declencher(); L(j => { j.Imposer("XPYieldMultiplier", 0); j.Imposer("DropChanceMultiplier", 50); return j.Invoquer(z, 3, 1500); }); Thread.Sleep(1200); Dire($"au sol avant : {Sol().Count}, éliminés {L(j => j.EliminerEnnemis(3500))}"); Thread.Sleep(2000); var s1 = Sol(); Dire($"au sol : {s1.Count} ({string.Join(" ", s1.Take(8))})");
                    liste["aimant"].Declencher(); var c = Stopwatch.StartNew(); while (c.ElapsedMilliseconds < 9000 && Sol().Count > 0) Thread.Sleep(200); long ms = c.ElapsedMilliseconds; var s2 = Sol(); liste.EteindreTout(); L(j => { j.Rendre("DropChanceMultiplier"); j.Rendre("XPYieldMultiplier"); return 0; }); Thread.Sleep(700); var neufs = L(j => j.Inventaire()).Where(o => !avant.Contains(o.Identifiant)).ToList();
                    Dire($"{(s1.Count > 0 && s2.Count == 0 ? "ok" : "??")} aimant : {s2.Count} au sol après {ms} ms, ramassés : {string.Join(", ", neufs.Select(o => o.Etiquette))}"); if (Inactif() < debut.Elapsed.TotalSeconds) { Dire("le joueur est revenu pendant l'essai : rien n'est recyclé ni retiré"); break; }
                    foreach (var o in neufs.Where(o => o.Puissance > 0)) { L(j => { j.Recycler(o.Identifiant); return 0; }); Thread.Sleep(500); }
                    var fin = L(Prendre); Dire($"objets d'essai restants {L(j => j.Inventaire()).Count(o => !avant.Contains(o.Identifiant))}, attributs : {Attr(photo, fin)}"); foreach (var n in new[] { "Emeralds", "SpringStone", "EnchantmentPoints" }) { float gain = fin.Attributs[n].B - photo.Attributs[n].B; if (gain > 0) { L(j => { j.Ecrire(n, j.Lire(n).Base - gain); return 0; }); Dire($"{n} : gain d'essai retiré ({gain}), reste {L(j => j.Lire(n))}"); } }
                    break;
                }
                case "gravite":
                {
                    float G() => L(j => j.M.Lire<float>(j.Mouvement + (ulong)j.U.Offset(j.Mouvement, "GravityScale")));
                    double Saut() { double z0 = L(j => j.Position().Z), max = 0; var c = Stopwatch.StartNew(); L(j => { j.Appeler(j.Pion, "Engine.Character.Jump"); return 0; }); Thread.Sleep(60); while (c.ElapsedMilliseconds < 9000) { Thread.Sleep(15); max = Math.Max(max, L(j => j.Position().Z) - z0); if (c.ElapsedMilliseconds > 250 && L(j => j.ModeMouvement) == 1) break; } L(j => { j.Appeler(j.Pion, "Engine.Character.StopJumping"); return 0; }); return max + c.ElapsedMilliseconds / 1e6; }
                    var photo = L(Prendre); Dire($"normal : gravité {G()}, saut (hauteur,durée s) {Saut():0.0000}"); Thread.Sleep(500);
                    foreach (var (n, v) in new[] { ("MovementGravity", 0.4f), ("GravityScale", 0.35f) }) { L(j => { j.Imposer(n, v); return 0; }); Thread.Sleep(500); Dire($"{n}={v} : gravité {G()}, saut {Saut():0.0000}"); L(j => { j.Rendre(n); return 0; }); Thread.Sleep(500); Dire($"   rendu : gravité {G()}"); }
                    Dire("attributs : " + Attr(photo, L(Prendre))); break;
                }
                case "voyage":
                {
                    var depart = L(j => j.Position()); var s = L(Catalogue.Stations).OrderBy(x => x.Position.Distance(depart)).First(); Dire($"départ {depart}, vers {s.Titre} ({s.RegionTitre}) à {s.Position.Distance(depart):0}");
                    foreach (var (nom, but) in new[] { ("aller", s.Position), ("retour", depart) })
                    {
                        L(j => { j.Voyager(but); return 0; }); var c = Stopwatch.StartNew(); double d = 1e9; int stable = 0; while (c.ElapsedMilliseconds < 20000 && stable < 4) { Thread.Sleep(250); try { d = L(j => j.ModeMouvement == 1 ? j.Position().Distance(but) : 1e9); } catch { d = 1e9; } stable = d < 1500 ? stable + 1 : 0; }
                        Dire($"{nom} : à {d:0} du but après {c.ElapsedMilliseconds} ms, état {m.Etat}"); Thread.Sleep(1500);
                    }
                    Dire($"position finale à {L(j => j.Position()).Distance(depart):0} du départ, collision {L(j => j.LireCollision())}, mode {L(j => j.ModeMouvement)}"); break;
                }
            }
            Dire($"({t.ElapsedMilliseconds} ms)");
        }
        liste.EteindreTout(); Thread.Sleep(300);
    }

    // ---------------------------------------------------------------- chaque mod : allumé, mesuré, éteint, comparé
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct Entree { public uint N, T; }
    [System.Runtime.InteropServices.DllImport("user32")] static extern bool GetLastInputInfo(ref Entree e);
    internal static double Inactif() { var e = new Entree { N = 8 }; GetLastInputInfo(ref e); return ((uint)Environment.TickCount - e.T) / 1000.0; }

    sealed record Photo(Dictionary<string, (float B, float A)> Attributs, string Reste, List<string> Effets);
    static Photo Prendre(Jeu j) => new(j.NomsAttributs.ToDictionary(n => n, n => j.Lire(n)),
        $"mode={j.ModeMouvement} volmax={j.VitesseDeVol:0} zoom={j.ZoomActuel:0} fov={j.Champ:0} orient={j.Orientation.X:0}/{j.Orientation.Y:0} temps={j.LireTemps():0.####} propre={j.LireTempsPropre():0.##} taille={j.LireEchelle():0.##} collision={j.LireCollision()}", j.Effets(j.Capacites).Select(e => e.Nom).Order().ToList());

    static void Mods(string[] ids)
    {
        double seuil = 15; if (ids.Length > 0 && ids[0].StartsWith("seuil=")) { seuil = double.Parse(ids[0][6..]); ids = ids[1..]; }
        double patience = 0; if (ids.Length > 0 && ids[0].StartsWith("patience=")) { patience = double.Parse(ids[0][9..]); ids = ids[1..]; }
        string photos = ""; if (ids.Length > 0 && ids[0].StartsWith("photo=")) { photos = ids[0][6..]; ids = ids[1..]; }
        var horloge = Stopwatch.StartNew(); while (Inactif() < seuil && horloge.Elapsed.TotalSeconds < patience) Thread.Sleep(500);
        var liste = new DungeonsTrainer.Mods.ListeMods(); using var m = new Machine(liste); m.Demarrer(); for (int i = 0; i < 100 && m.Etat != Etat.EnJeu; i++) Thread.Sleep(100);
        Dire($"etat {m.Etat} {m.Detail}"); if (m.Etat != Etat.EnJeu) return;
        T Lire<T>(Func<Jeu, T> f) { var t = m.Demander(f); if (!t.Wait(8000)) throw new Exception("le moteur ne répond pas"); return t.Result; }
        string Ecart(Photo a, Photo b, bool tout) => string.Join(" ", a.Attributs.Where(x => b.Attributs.TryGetValue(x.Key, out var y) && (Math.Abs(x.Value.B - y.B) > 1e-3 || Math.Abs(x.Value.A - y.A) > Math.Abs(x.Value.A) * 1e-3 + 1e-3) && (tout || x.Key is not ("Health" or "Souls" or "RangedAttackAmmoCount" or "RangedAttackCurrentAmmoPercentage" or "XP")))
            .Select(x => $"{x.Key}:{x.Value.A:0.###}>{b.Attributs[x.Key].A:0.###}{(Math.Abs(x.Value.B - b.Attributs[x.Key].B) > 1e-3 ? $"(base {x.Value.B:0.###}>{b.Attributs[x.Key].B:0.###})" : "")}")) + (a.Reste == b.Reste ? "" : $" [{b.Reste}]") + string.Concat(b.Effets.Except(a.Effets).Select(e => " +" + e)) + string.Concat(a.Effets.Except(b.Effets).Select(e => " -" + e));
        foreach (var x in ids)
        {
            while (Inactif() < seuil && horloge.Elapsed.TotalSeconds < patience) Thread.Sleep(500);
            if (Inactif() < seuil) { Dire($"utilisateur actif ({Inactif():0} s), arrêt avant {x}"); break; }
            string[] p = x.Split('='); var mod = liste[p[0]]; string v = p.Length > 1 ? p[1] : "1"; int attente = p.Length > 2 ? int.Parse(p[2]) : 450;
            var avant = Lire(Prendre); mod.Charger(v); if (mod is DungeonsTrainer.Mods.ActionMod) mod.Declencher(); if (mod is DungeonsTrainer.Mods.Compteur co) co.Fixer((int)Lire(j => j.Lire(co.Attribut).Base)); /* réécrit la valeur en place, sans rien ajouter */ Thread.Sleep(attente); var pendant = Lire(Prendre);
            if (photos != "") { using var c = Process.Start(new ProcessStartInfo(Path.Combine(photos, "cap.exe"), $"UnrealWindow \"{Path.Combine(photos, p[0] + ".png")}\" 3") { CreateNoWindow = true }); c?.WaitForExit(5000); }
            mod.Eteindre(); Thread.Sleep(450); var apres = Lire(Prendre); string reste = Ecart(avant, apres, false);
            Dire($"{(mod.Erreur == null && reste == "" ? "ok " : "?? ")}{x} | {Ecart(avant, pendant, true)} | reste : {(reste == "" ? "rien" : reste)}{(mod.Erreur == null ? "" : " | erreur " + mod.Erreur)}");
        }
        liste.EteindreTout(); Thread.Sleep(300);
    }
}
