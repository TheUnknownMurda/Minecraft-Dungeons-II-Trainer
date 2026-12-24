using System.Media;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using DungeonsTrainer.Mods;
using DungeonsTrainer.Moteur;

namespace DungeonsTrainer.Interface;

/// <summary>Raccourcis clavier globaux. Ils ne sont pris que lorsque le jeu ou le trainer est devant.</summary>
public sealed class Raccourcis
{
    readonly HwndSource _s; readonly DispatcherTimer _t; readonly Dictionary<int, Action> _actions = []; bool _pris; string _cle = "";
    public event Action? Fenetre, Carte;
    /// <summary>Suspendu pendant la saisie d'une nouvelle touche.</summary>
    public bool Suspendu { get; set; }

    public Raccourcis(HwndSource s)
    {
        _s = s; s.AddHook(Recevoir);
        _t = new DispatcherTimer(TimeSpan.FromMilliseconds(200), DispatcherPriority.Background, (_, _) => Actualiser(), s.Dispatcher); _t.Start();
    }

    void Actualiser()
    {
        var e = EtatApp.Instance; bool devant = e.Machine.JeuDevant || Natif.GetForegroundWindow() == _s.Handle;
        bool voulu = devant && e.Preferences.Raccourcis && !Suspendu; string cle = string.Join('|', e.Barre.Select(b => b.Touche + (b.Vide ? "-" : "+"))) + e.Preferences.ToucheFenetre + "|" + e.Preferences.ToucheStop + "|" + e.Preferences.ToucheCarte;
        if (voulu == _pris && cle == _cle) return;
        foreach (int id in _actions.Keys) Natif.UnregisterHotKey(_s.Handle, id);
        _actions.Clear(); _pris = voulu; _cle = cle; if (!voulu) return;
        foreach (var b in e.Barre) if (!b.Vide) Prendre(b.Touche, () => Declencher(b.Mod!));
        Prendre(e.Preferences.ToucheFenetre, () => Fenetre?.Invoke()); Prendre(e.Preferences.ToucheStop, () => Commandes.ToutEteindre.Execute(null)); Prendre(e.Preferences.ToucheCarte, () => Carte?.Invoke());
    }

    void Prendre(string touche, Action a)
    {
        if (!Enum.TryParse<Key>(touche, out var k) || k == Key.None) return;
        int id = 0x5A00 + _actions.Count; if (Natif.RegisterHotKey(_s.Handle, id, 0x4000, (uint)KeyInterop.VirtualKeyFromKey(k))) _actions[id] = a; else _actions[id] = () => { };
    }

    static void Declencher(Mod m)
    {
        if (!EtatApp.Instance.Pret(m)) return;
        m.Declencher(); if (m is ActionMod or Compteur) return;
        EtatApp.Instance.Dire(m.Nom, m.Resume, m.Actif); Sons.Jouer(m.Actif);
    }

    IntPtr Recevoir(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool fait) { if (msg == 0x0312 && _actions.TryGetValue((int)w, out var a)) { a(); fait = true; } return 0; }
}

/// <summary>Petits sons de levier, fabriqués à la volée.</summary>
public static class Sons
{
    static readonly SoundPlayer Haut = Creer(620, 930), Bas = Creer(560, 370);
    public static void Jouer(bool allume) { if (EtatApp.Instance.Preferences.Sons) try { (allume ? Haut : Bas).Play(); } catch { } }
    static SoundPlayer Creer(double f1, double f2)
    {
        const int hz = 44100; int n = hz * 11 / 100; var m = new MemoryStream(); var w = new BinaryWriter(m);
        w.Write("RIFF"u8); w.Write(36 + n * 2); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(hz); w.Write(hz * 2); w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(n * 2);
        double p = 0;
        for (int i = 0; i < n; i++) { double t = i / (double)n, f = t < .4 ? f1 : f2; p += f / hz; double env = Math.Exp(-5 * (t < .4 ? t : t - .4)) * Math.Min(1, i / 60.0) * Math.Min(1, (n - i) / 300.0); w.Write((short)((Math.Sin(p * Math.Tau) * .7 + Math.Sign(Math.Sin(p * Math.Tau)) * .12) * env * 4200)); }
        m.Position = 0; var s = new SoundPlayer(m); s.Load(); return s;
    }
}
