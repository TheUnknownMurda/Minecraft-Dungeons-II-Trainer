using System.Runtime.InteropServices;

namespace DungeonsTrainer.Moteur;

/// <summary>Lecture et écriture dans la mémoire du jeu.</summary>
public sealed unsafe class Memoire : IDisposable
{
    readonly IntPtr _h;
    public int Pid { get; }
    public ulong Base { get; }
    public uint Taille { get; }

    public Memoire(int pid)
    {
        Pid = pid;
        _h = Natif.OpenProcess(Natif.AccesJeu, false, pid);
        if (_h == 0) throw new ErreurMoteur(Trf($"Windows refuse l'accès au jeu (code {Marshal.GetLastWin32Error()})."));
        var mods = stackalloc ulong[4];
        if (!Natif.EnumProcessModulesEx(_h, mods, 32, out _, 3) || !Natif.GetModuleInformation(_h, mods[0], out var mi, (uint)sizeof(Natif.ModuleInfo)))
        { Natif.CloseHandle(_h); throw new ErreurMoteur(Tr("Le jeu n'a pas fini de démarrer.")); }
        Base = mi.Base; Taille = mi.Taille;
    }

    public bool Vivant => Natif.WaitForSingleObject(_h, 0) == 0x102;

    /// <summary>Version exacte du programme du jeu : la date de fabrication inscrite dans son en-tête.</summary>
    public string Signature => $"{Lire<uint>(Base + Lire<uint>(Base + 0x3C) + 8):x8}{Taille:x}";

    public string Chemin()
    {
        var b = new char[1024]; uint n = 1024;
        return Natif.QueryFullProcessImageName(_h, 0, b, ref n) ? new string(b, 0, (int)n) : "";
    }

    public bool Lire(ulong a, Span<byte> d)
    {
        if (a < 0x10000 || a > 0x7FFFFFFFFFFF) return false;
        fixed (byte* p = d) return Natif.ReadProcessMemory(_h, a, p, (nuint)d.Length, out var n) && n == (nuint)d.Length;
    }

    public T Lire<T>(ulong a) where T : unmanaged
    {
        T v = default;
        return Lire(a, new Span<byte>(&v, sizeof(T))) ? v : default;
    }

    public ulong Ptr(ulong a) => Lire<ulong>(a);

    public byte[] Octets(ulong a, int n)
    {
        var b = new byte[n];
        if (n > 0 && !Lire(a, b)) Array.Clear(b);
        return b;
    }

    /// <summary>Lecture de grandes zones, page par page si une partie n'est pas lisible.</summary>
    public byte[] Bloc(ulong a, int n)
    {
        var b = new byte[n]; const int pas = 1 << 20;
        for (int o = 0; o < n; o += pas)
        {
            int l = Math.Min(pas, n - o);
            if (Lire(a + (ulong)o, b.AsSpan(o, l))) continue;
            for (int q = o; q < o + l; q += 4096) Lire(a + (ulong)q, b.AsSpan(q, Math.Min(4096, o + l - q)));
        }
        return b;
    }

    public bool Ecrire(ulong a, ReadOnlySpan<byte> s)
    {
        if (a < 0x10000 || a > 0x7FFFFFFFFFFF) return false;
        fixed (byte* p = s) return Natif.WriteProcessMemory(_h, a, p, (nuint)s.Length, out var n) && n == (nuint)s.Length;
    }

    public bool Ecrire<T>(ulong a, T v) where T : unmanaged => Ecrire(a, new ReadOnlySpan<byte>(&v, sizeof(T)));

    public ulong Allouer(int n)
    {
        var a = Natif.VirtualAllocEx(_h, 0, (nuint)n, 0x3000, 0x04);
        return a != 0 ? a : throw new ErreurMoteur(Tr("Le jeu n'accorde plus de mémoire au trainer."));
    }

    public void EcrireCode(ulong page, ulong a, ReadOnlySpan<byte> code)
    {
        Natif.VirtualProtectEx(_h, page, 0x1000, 0x04, out _);
        Ecrire(a, code);
        Natif.VirtualProtectEx(_h, page, 0x1000, 0x20, out _);
        Natif.FlushInstructionCache(_h, a, (nuint)code.Length);
    }

    public void Dispose() => Natif.CloseHandle(_h);
}

/// <summary>Erreur compréhensible par le joueur.</summary>
public class ErreurMoteur(string message) : Exception(message);
/// <summary>Une mise à jour du jeu a déplacé ce que le trainer cherche.</summary>
public sealed class JeuInconnu() : ErreurMoteur(Tr("Version du jeu non reconnue : le trainer doit être mis à jour."));
/// <summary>Le jeu ne traite pas la demande (pause, chargement).</summary>
public sealed class JeuOccupe() : ErreurMoteur(Tr("Le jeu est en pause ou en chargement."));
/// <summary>L'objet visé n'existe plus dans le jeu.</summary>
public sealed class ObjetDisparu() : ErreurMoteur(Tr("L'élément visé n'existe plus dans le jeu."));
