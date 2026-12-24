namespace DungeonsTrainer.Moteur;

/// <summary>
/// Le terrain d'une carte vu d'en haut, bloc par bloc : la hauteur du sol, et où l'on peut marcher. Le jeu en tire sa petite carte.
/// </summary>
public sealed class Relief(int cote, byte[] sols, byte[] natures)
{
    const byte Rien = 255, Libre = 0;

    public int Cote => cote;
    /// <summary>Hauteurs puis natures, pour les garder sur le disque.</summary>
    public byte[] Octets => [.. sols, .. natures];

    /// <summary>Hors du monde : le jeu n'y dessine rien.</summary>
    public bool Vide(int x, int y) => (uint)x >= (uint)cote || (uint)y >= (uint)cote || sols[y * cote + x] == Rien;
    /// <summary>Hauteur du bloc de surface, comptée depuis le plus bas de la carte.</summary>
    public int Sol(int x, int y) => sols[y * cote + x];
    bool Marche(int x, int y) => !Vide(x, y) && natures[y * cote + x] == Libre;

    /// <summary>Bloc où déposer le joueur au plus près d'un endroit. Un bloc dégagé tout autour est préféré, sauf s'il est nettement plus loin.</summary>
    public (int X, int Y)? Pres(double x, double y, int portee = 16)
    {
        int cx = (int)Math.Floor(x), cy = (int)Math.Floor(y); (int, int) proche = default, large = default; double dp = double.MaxValue, dl = double.MaxValue;
        for (int b = -portee; b <= portee; b++)
            for (int a = -portee; a <= portee; a++)
            {
                double d = Math.Sqrt(a * a + b * b); int px = cx + a, py = cy + b; if (d > portee || d >= dl || !Marche(px, py)) continue;
                if (d < dp) (dp, proche) = (d, (px, py)); if (Degage(px, py)) (dl, large) = (d, (px, py));
            }
        return dp == double.MaxValue ? null : dl <= dp + 4 ? large : proche;
    }
    bool Degage(int x, int y)
    {
        for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++) if (!Marche(x + a, y + b) || Math.Abs(Sol(x + a, y + b) - Sol(x, y)) > 1) return false; return true;
    }

    /// <summary>Distance de chaque bloc au vide, en tiers de bloc, arrêtée à « max » blocs : la carte se fond dans la page sur ses bords.</summary>
    public byte[] Bords(int max)
    {
        int n = cote, m = max * 3; var d = new byte[n * n]; for (int i = 0; i < d.Length; i++) d[i] = sols[i] == Rien ? (byte)0 : (byte)m;
        int A(int x, int y) => (uint)x >= (uint)n || (uint)y >= (uint)n ? 0 : d[y * n + x];
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) if (d[y * n + x] is var v and > 0) d[y * n + x] = (byte)Math.Min(v, Math.Min(Math.Min(A(x - 1, y), A(x, y - 1)) + 3, Math.Min(A(x - 1, y - 1), A(x + 1, y - 1)) + 4));
        for (int y = n - 1; y >= 0; y--) for (int x = n - 1; x >= 0; x--) if (d[y * n + x] is var v and > 0) d[y * n + x] = (byte)Math.Min(v, Math.Min(Math.Min(A(x + 1, y), A(x, y + 1)) + 3, Math.Min(A(x + 1, y + 1), A(x - 1, y + 1)) + 4));
        // un îlot trop étroit pour être jamais « plein » s'effacerait tout entier : son milieu compte pour plein
        var vus = new bool[n * n]; var file = new Stack<int>(); var ilot = new List<int>();
        for (int i = 0; i < d.Length; i++)
        {
            if (vus[i] || sols[i] == Rien) continue; ilot.Clear(); file.Push(i); vus[i] = true; int haut = 0;
            while (file.TryPop(out int c)) { haut = Math.Max(haut, d[c]); ilot.Add(c); int x = c % n, y = c / n; for (int v = -1; v <= 1; v++) for (int u = -1; u <= 1; u++) if ((uint)(x + u) < (uint)n && (uint)(y + v) < (uint)n && (y + v) * n + x + u is var k && !vus[k] && sols[k] != Rien) { vus[k] = true; file.Push(k); } }
            if (haut < m) foreach (int c in ilot) d[c] = (byte)(d[c] * m / haut);
        }
        return d;
    }
}
