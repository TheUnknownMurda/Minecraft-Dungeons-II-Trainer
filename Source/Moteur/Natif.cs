using System.Runtime.InteropServices;

namespace DungeonsTrainer.Moteur;

/// <summary>Appels Windows utilisés par le moteur et l'interface.</summary>
internal static unsafe class Natif
{
    public const uint AccesJeu = 0x0400 | 0x0008 | 0x0010 | 0x0020 | 0x00100000; // QUERY, VM_OP, VM_READ, VM_WRITE, SYNCHRONIZE

    [DllImport("kernel32", SetLastError = true)] public static extern IntPtr OpenProcess(uint acces, bool herite, int pid);
    [DllImport("kernel32")] public static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32")] public static extern uint WaitForSingleObject(IntPtr h, uint ms);
    [DllImport("kernel32", SetLastError = true)] public static extern bool ReadProcessMemory(IntPtr h, ulong a, void* d, nuint n, out nuint lu);
    [DllImport("kernel32", SetLastError = true)] public static extern bool WriteProcessMemory(IntPtr h, ulong a, void* s, nuint n, out nuint ecrit);
    [DllImport("kernel32", SetLastError = true)] public static extern ulong VirtualAllocEx(IntPtr h, ulong a, nuint n, uint type, uint prot);
    [DllImport("kernel32", SetLastError = true)] public static extern bool VirtualProtectEx(IntPtr h, ulong a, nuint n, uint prot, out uint ancien);
    [DllImport("kernel32", SetLastError = true)] public static extern bool FlushInstructionCache(IntPtr h, ulong a, nuint n);
    [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)] public static extern bool QueryFullProcessImageName(IntPtr h, uint f, [Out] char[] nom, ref uint n);

    [StructLayout(LayoutKind.Sequential)] public struct ModuleInfo { public ulong Base; public uint Taille; public ulong Entree; }
    [DllImport("psapi", SetLastError = true)] public static extern bool EnumProcessModulesEx(IntPtr h, ulong* mods, uint octets, out uint requis, uint filtre);
    [DllImport("psapi", SetLastError = true)] public static extern bool GetModuleInformation(IntPtr h, ulong mod, out ModuleInfo mi, uint n);

    public delegate bool EnumFen(IntPtr h, IntPtr p);
    [DllImport("user32")] public static extern bool EnumWindows(EnumFen f, IntPtr p);
    [DllImport("user32")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, [Out] char[] nom, int n);
    [DllImport("user32")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32")] public static extern short GetAsyncKeyState(int vk);
    [DllImport("user32", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int G, H, D, B; }
    [DllImport("user32")] public static extern bool GetWindowRect(IntPtr h, out Rect r);
    [DllImport("user32", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
    [DllImport("user32", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
    [DllImport("user32")] public static extern bool SetWindowPos(IntPtr h, IntPtr apres, int x, int y, int l, int ht, uint f);
    [DllImport("user32")] public static extern IntPtr MonitorFromPoint(long point, uint sinon);
    [DllImport("dwmapi")] public static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);

    /// <summary>Fenêtre principale du jeu et identifiant de son thread.</summary>
    public static (IntPtr Fenetre, uint Thread) FenetreDuJeu(int pid)
    {
        IntPtr trouve = 0; uint thread = 0; var nom = new char[64];
        EnumWindows((h, _) =>
        {
            uint t = GetWindowThreadProcessId(h, out uint p);
            if (p != (uint)pid || !IsWindowVisible(h)) return true;
            int n = GetClassName(h, nom, nom.Length);
            if (new string(nom, 0, n) != "UnrealWindow") return true;
            trouve = h; thread = t; return false;
        }, 0);
        return (trouve, thread);
    }
}
