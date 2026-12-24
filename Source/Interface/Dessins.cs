using System.Windows.Media;

namespace DungeonsTrainer.Interface;

/// <summary>Police et icônes dessinées point par point pour ce trainer.</summary>
public static class Dessins
{
    // ---------------------------------------------------------------- police 5 x 7
    const string Lettres = """
        A 01110 10001 10001 11111 10001 10001 10001
        B 11110 10001 10001 11110 10001 10001 11110
        C 01110 10001 10000 10000 10000 10001 01110
        D 11110 10001 10001 10001 10001 10001 11110
        E 11111 10000 10000 11110 10000 10000 11111
        F 11111 10000 10000 11110 10000 10000 10000
        G 01110 10001 10000 10111 10001 10001 01110
        H 10001 10001 10001 11111 10001 10001 10001
        I 111 010 010 010 010 010 111
        J 00111 00010 00010 00010 00010 10010 01100
        K 10001 10010 10100 11000 10100 10010 10001
        L 10000 10000 10000 10000 10000 10000 11111
        M 10001 11011 10101 10101 10001 10001 10001
        N 10001 11001 10101 10101 10011 10001 10001
        O 01110 10001 10001 10001 10001 10001 01110
        P 11110 10001 10001 11110 10000 10000 10000
        Q 01110 10001 10001 10001 10101 10010 01101
        R 11110 10001 10001 11110 10100 10010 10001
        S 01111 10000 10000 01110 00001 00001 11110
        T 11111 00100 00100 00100 00100 00100 00100
        U 10001 10001 10001 10001 10001 10001 01110
        V 10001 10001 10001 10001 10001 01010 00100
        W 10001 10001 10001 10101 10101 11011 10001
        X 10001 10001 01010 00100 01010 10001 10001
        Y 10001 10001 01010 00100 00100 00100 00100
        Z 11111 00001 00010 00100 01000 10000 11111
        0 01110 10001 10011 10101 11001 10001 01110
        1 00100 01100 00100 00100 00100 00100 01110
        2 01110 10001 00001 00110 01000 10000 11111
        3 11110 00001 00001 01110 00001 00001 11110
        4 00010 00110 01010 10010 11111 00010 00010
        5 11111 10000 11110 00001 00001 10001 01110
        6 01110 10000 10000 11110 10001 10001 01110
        7 11111 00001 00010 00100 01000 01000 01000
        8 01110 10001 10001 01110 10001 10001 01110
        9 01110 10001 10001 01111 00001 00001 01110
        ' 1 1 0 0 0 0 0
        . 0 0 0 0 0 0 1
        , 00 00 00 00 00 01 10
        : 0 0 1 0 0 1 0
        ! 1 1 1 1 1 0 1
        ? 01110 10001 00001 00110 00100 00000 00100
        - 000 000 000 111 000 000 000
        + 000 000 010 111 010 000 000
        / 00001 00001 00010 00100 01000 10000 10000
        ( 01 10 10 10 10 10 01
        ) 10 01 01 01 01 01 10
        % 11001 11010 00010 00100 01000 01011 10011
        & 01100 10010 10100 01000 10101 10010 01101
        × 00000 10001 01010 00100 01010 10001 00000
        """;
    static readonly Dictionary<char, string[]> Glyphes = Lettres.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim().Split(' ')).ToDictionary(l => l[0][0], l => l[1..]);
    static readonly Dictionary<char, (char Lettre, int Accent)> Accents = new()
    {
        ['É'] = ('E', 1), ['È'] = ('E', 2), ['Ê'] = ('E', 3), ['Ë'] = ('E', 4), ['À'] = ('A', 2), ['Â'] = ('A', 3), ['Ç'] = ('C', 5), ['Î'] = ('I', 3), ['Ï'] = ('I', 4), ['Ô'] = ('O', 3), ['Ù'] = ('U', 2), ['Û'] = ('U', 3), ['’'] = ('\'', 0)
    };
    static readonly string[][] Traits = [[], ["00010", "00100"], ["01000", "00100"], ["00100", "01010"], ["01010", "00000"]];

    /// <summary>Rectangles (colonne, ligne, largeur) d'un texte. La ligne 0 est en haut des accents ; les capitales vont de 2 à 8.</summary>
    public static (List<(int X, int Y, int L)> Points, int Largeur) Tracer(string texte)
    {
        var r = new List<(int, int, int)>(); int x = 0;
        void Rangees(IReadOnlyList<string> l, int x0, int y0)
        {
            for (int y = 0; y < l.Count; y++)
                for (int i = 0; i < l[y].Length; i++)
                {
                    if (l[y][i] != '1') continue; int d = i; while (i + 1 < l[y].Length && l[y][i + 1] == '1') i++;
                    r.Add((x0 + d, y0 + y, i - d + 1));
                }
        }
        foreach (char c0 in texte.ToUpperInvariant())
        {
            if (c0 == ' ') { x += 4; continue; }
            var (c, a) = Accents.TryGetValue(c0, out var v) ? v : (c0, 0);
            if (!Glyphes.TryGetValue(c, out var g)) g = Glyphes['?'];
            Rangees(g, x, 2); int l = g[0].Length;
            if (a is > 0 and < 5) Rangees(l == 3 ? Traits[a].Select(t => t[1..4]).ToArray() : Traits[a], x, 0);
            if (a == 5) Rangees(["00100", "01000"], x, 9);
            x += l + 1;
        }
        return (r, Math.Max(0, x - 1));
    }

    // ---------------------------------------------------------------- icônes 12 x 12
    public static readonly Dictionary<char, Color> Palette = new()
    {
        ['k'] = Rvb(0x0E1014), ['w'] = Rvb(0xF4F1EA), ['g'] = Rvb(0xAEB5C0), ['d'] = Rvb(0x626A77), ['D'] = Rvb(0x333944), ['r'] = Rvb(0xFF4B3A), ['R'] = Rvb(0xA31F18), ['o'] = Rvb(0xF2A93C), ['y'] = Rvb(0xFFE08A),
        ['b'] = Rvb(0xA8713F), ['B'] = Rvb(0x64401F), ['c'] = Rvb(0x78E0D0), ['C'] = Rvb(0x2F8F84), ['u'] = Rvb(0x5AA7FF), ['U'] = Rvb(0x2A5FB0), ['p'] = Rvb(0xBD92FF), ['P'] = Rvb(0x6C46B8), ['v'] = Rvb(0x62D26F), ['V'] = Rvb(0x2C8A3F), ['s'] = Rvb(0xE3AC84)
    };
    static Color Rvb(int v) => Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);

    public static readonly Dictionary<string, string[]> Icones = new()
    {
        ["coeur"] = ["............", "..kkk..kkk..", ".krrrkkrrrk.", "krwwrrrrrrrk", "krwrrrrrrrrk", "krrrrrrrrrRk", "krrrrrrrrrRk", ".krrrrrrrRk.", "..krrrrrRk..", "...krrrRk...", "....krRk....", ".....kk....."],
        ["bouclier"] = [".kkkkkkkkkk.", ".kyoooooook.", ".kowwwgggok.", ".kowwwgggok.", ".kowwwgggok.", ".kogggdddok.", ".kogggdddok.", ".kogggdddok.", "..kogddgok..", "...kogdok...", "....kook....", ".....kk....."],
        ["potion"] = ["....kkkk....", "....kbbk....", "....kkkk....", "....kwgk....", "...kkwgkk...", "..kwwwwggk..", ".kwrrrrrrgk.", ".kwrwrrrrgk.", ".kwrwrrrrgk.", ".kwrrrrrRgk.", "..kwrrrRgk..", "...kkkkkk..."],
        ["armure"] = ["............", ".kkk....kkk.", "kgwwk..kwwgk", "kgwwwkkwwwgk", "kggwwwwwwggk", ".kkwwggwwkk.", "..kwggggwk..", "..kwggggwk..", "..kwwggwwk..", "..kdwwwwdk..", "..kkddddkk..", "....kkkk...."],
        ["epine"] = [".....kk.....", ".w.kkvvkk.w.", "..kvvvvvvk..", ".kvvVvvVvvk.", "wkvvvvvvvvkw", ".kvVvvvvVvk.", ".kvvvvvvvvk.", "wkvvvVvvvvkw", ".kvVvvvVvvk.", "..kvvvvvvk..", ".w.kkVVkk.w.", ".....kk....."],
        ["botte"] = ["............", "...kkkkk....", "...kbbbk....", "...kbbbk....", "...kbBbk....", "...kbbbk....", "...kbbbkkk..", "..kbbbbbbbk.", "..kbbbbbbbbk", "..kBBBBBBBBk", "..kkkkkkkkkk", "............"],
        ["saut"] = [".....kk.....", "....kook....", "...koyyok...", "..koyyyyok..", ".koooyyoook.", ".kkkkyykkkk.", "....kyyk....", "....kook....", "....kkkk....", "............", ".gg.gggg.gg.", "............"],
        ["roulade"] = ["............", "......kkkk..", ".gg..kccCCk.", "....kcwcCCCk", "ggg.kcccCCCk", "....kcccCCCk", ".gg.kCCCCCCk", ".....kCCCCk.", "ggg...kkkk..", "............", ".dddddddddd.", "............"],
        ["aile"] = [".......kkkk.", ".....kkwwwwk", "...kkwwwwwwk", "..kwwwwwwgk.", ".kwwwwwwggk.", "kwwwwgwwgk..", "kwwgwwwggk..", "kwgwwgwgk...", ".kwwgwggk...", "..kgkggk....", "...k.kk.....", "............"],
        ["fantome"] = ["...kkkkkk...", "..kwwwwwwk..", ".kwwwwwwwgk.", ".kwkkwwkkgk.", ".kwkkwwkkgk.", ".kwwwwwwwgk.", ".kwwwkkwwgk.", ".kwwwwwwwgk.", ".kwwwwwwwgk.", ".kwwkwwkwgk.", ".kwk.kk.kgk.", "..k......k.."],
        ["crane"] = ["..kkkkkkkk..", ".kwwwwwwwgk.", "kwwwwwwwwwgk", "kwkkkwwkkkgk", "kwkrkwwkrkgk", "kwkkkwwkkkgk", "kwwwwkkwwwgk", ".kwwwwwwwgk.", "..kwkwwkwk..", "..kwkwwkgk..", "..kkkkkkkk..", "............"],
        ["epee"] = [".........kkk", "........kwck", ".......kwcwk", "......kwcwk.", ".....kwcwk..", "kk..kwcwk...", "kokkwcwk....", ".kokcwk.....", "..kokk......", ".kbkok......", "kbbk.kk.....", "kkk........."],
        ["eclat"] = [".....kk.....", "....kyyk....", ".kk.kyyk.kk.", ".kykyooykyk.", "..kyoyyoyk..", "kyyoywwyoyyk", "kyyoywwyoyyk", "..kyoyyoyk..", ".kykyooykyk.", ".kk.kyyk.kk.", "....kyyk....", ".....kk....."],
        ["eclair"] = ["......kkkkk.", ".....kyyok..", "....kyyok...", "...kyyok....", "..kyyokkkk..", ".kyyyyyyok..", ".kkkkyyok...", "....kyyok...", "...kyyok....", "...kyok.....", "..kyok......", "..kkk......."],
        ["poing"] = ["............", "..kkkkkkkk..", ".kssksskssk.", ".kssksskssk.", "kksskssksskk", "ksskkkkkkssk", "kssssssssssk", "kssssssssssk", ".kssssssssk.", "..kssssssk..", "..kkkkkkkk..", "............"],
        ["arc"] = ["....kkk.....", "....kbbk....", "....gkbbk...", "....g.kbbk..", "k...g..kbk..", "wk..g..kbbk.", "wwwwwwwwwwwk", "wk..g..kbbk.", "k...g..kbk..", "....g.kbbk..", "....gkbbk...", "....kbbk...."],
        ["ame"] = [".....k......", "....kck.....", "....kcck....", "...kccck.k..", "..kcccckkck.", ".kccwccccck.", ".kcwwwcccck.", "kccwwwwccuk.", "kccwwwwccuk.", ".kccwwccuk..", "..kuccuuk...", "...kkkkk...."],
        ["artefact"] = ["...kkkkkk...", "..kpppppPk..", ".kpwwpppPPk.", ".kpwpppPPPk.", ".kppppPPPPk.", "..kpppPPPk..", "...kppPPk...", "....kpPk....", ".kkkkkkkkkk.", ".koyooooobk.", "..kooooobk..", "...kkkkkk..."],
        ["glace"] = [".....cc.....", "..c..cc..c..", "..cc.cc.cc..", "...cccccc...", ".....cc.....", "cccccwwccccc", "cccccwwccccc", ".....cc.....", "...cccccc...", "..cc.cc.cc..", "..c..cc..c..", ".....cc....."],
        ["sablier"] = [".kkkkkkkkkk.", ".kbbbbbbbbk.", "..kwyyyywk..", "..kwyyyywk..", "...kwyywk...", "....kyyk....", "....kwyk....", "...kwywwk...", "..kwyyyywk..", "..kyyyyyyk..", ".kbbbbbbbbk.", ".kkkkkkkkkk."],
        ["xp"] = ["............", "...kkkkkk...", "..kvvvvvVk..", ".kvyyvvvvVk.", ".kvywvvvvVk.", ".kvvvvvvVVk.", ".kvvvvvvVVk.", ".kvvvvvVVVk.", ".kVvvvVVVVk.", "..kVVVVVVk..", "...kkkkkk...", "............"],
        ["coffre"] = ["............", ".kkkkkkkkkk.", "kbbbbbbbbbbk", "kbobbbbbbobk", "kbobbbbbbobk", "kkkkkwwkkkkk", "kbbbkwwkbbbk", "kbobbkkbbobk", "kbobbbbbbobk", "kbobbbbbbobk", "kBBBBBBBBBBk", ".kkkkkkkkkk."],
        ["aimant"] = ["............", ".kkkk..kkkk.", ".kwwk..kwwk.", ".kwwk..kwwk.", ".krrk..krrk.", ".krrk..krrk.", ".krrk..krrk.", ".krrk..krrk.", ".krrrkkrrRk.", "..krrrrrRk..", "...krrRRk...", "....kkkk...."],
        ["emeraude"] = ["....kkkk....", "...kvvvvk...", "..kvwwvvVk..", ".kvwwvvvVVk.", ".kvwvvvvVVk.", ".kvwvvvvVVk.", ".kvvvvvvVVk.", ".kvvvvvVVVk.", ".kvvvvvVVVk.", "..kvvvVVVk..", "...kvVVVk...", "....kkkk...."],
        ["pierre"] = ["......kk....", ".....kuuk...", ".kk..kuwuk..", "kuuk.kuwuk..", "kuwukkuwuk..", "kuwukkuwukk.", ".kuwukuwukuk", ".kuwukuwkuuk", "..kuwuuwuwk.", "..kuUuuUuuk.", "...kUUUUUk..", "....kkkkk..."],
        ["livre"] = ["............", ".kkkkkkkkkk.", "kpppppppppPk", "kpPooooooPPk", "kpPoyyyyoPPk", "kpPoyyyyoPPk", "kpPooooooPPk", "kpppppppppPk", "kPPPPPPPPPPk", "kwwwwwwwwwwk", ".kkkkkkkkkk.", "............"],
        ["lune"] = ["....kkkk....", "..kkwwwk....", ".kwwwwk.....", ".kwwgk......", "kwwwwk......", "kwgwwk......", "kwwwwwk...kk", "kwwwwwwkkkwk", ".kwwgwwwwwgk", ".kgwwwwwwgk.", "..kkggggkk..", "....kkkk...."],
        ["soleil"] = [".....oo.....", ".o........o.", "...kkkkkk...", "..kyyyyyok..", "..kywwyyok..", "o.kywwyyok.o", "o.kyyyyyok.o", "..kyyyyook..", "..kooooook..", "...kkkkkk...", ".o........o.", ".....oo....."],
        ["photo"] = ["............", "...kkkkk....", ".kkkgggkkkk.", "kggggggggrgk", "kgggkkkkgggk", "kggkcwcckggk", "kggkcccckggk", "kggkccCCkggk", "kgggkkkkgggk", "kddddddddddk", ".kkkkkkkkkk.", "............"],
        ["camera"] = ["............", ".kkk..kkk...", "kgggkkgggk..", "kgkgkkgkgk..", "kgggkkgggkkk", ".kkkkkkkkkgk", "kdddddddkggk", "kdrdddddkggk", "kdddddddkggk", "kdddddddkkgk", ".kkkkkkk..kk", "............"],
        ["loupe"] = ["...kkkk.....", "..kcccCk....", ".kcwwccCk...", "kcwccccCk...", "kcccccCCk...", ".kccccCk....", "..kCCCkk....", "...kkkkbk...", "......kbbk..", ".......kbbk.", "........kbk.", ".........k.."],
        ["oeil"] = ["............", "............", "...kkkkkk...", ".kkwwwwwwkk.", "kwwwuuuuwwwk", "kwwuUkkUuwwk", "kwwuUkkUuwwk", "kwwwuuuuwwwk", ".kkwwwwwwkk.", "...kkkkkk...", "............", "............"],
        ["tete"] = [".kkkkkkkkkk.", "kBBBBBBBBBBk", "kBBBBBBBBBBk", "kBsssssssBBk", "kssssssssssk", "kswukssukwsk", "kssssssssssk", "kssssbbssssk", "ksssBBBBsssk", "kssssssssssk", "kbssssssssbk", ".kkkkkkkkkk."],
        ["cadenas"] = ["....kkkk....", "...kggggk...", "..kgkkkkgk..", "..kgk..kgk..", "..kgk..kgk..", ".kkkkkkkkkk.", ".kwggggggdk.", ".kgggkkggdk.", ".kgggkkggdk.", ".kggggkggdk.", ".kddddddddk.", ".kkkkkkkkkk."],
        ["lampe"] = [".kkkkkkkkkk.", "kbbbbbbbbbBk", "kbkkkkkkkkBk", "kbkoyyyyokBk", "kbkyywwyykBk", "kbkywwwwykBk", "kbkywwwwykBk", "kbkyywwyykBk", "kbkoyyyyokBk", "kbkkkkkkkkBk", "kBBBBBBBBBBk", ".kkkkkkkkkk."],
        ["sac"] = ["....kkkk....", "...kbkkbk...", "..kkkkkkkk..", ".kbbbbbbbbk.", "kbbbbbbbbbbk", "kBBBBBBBBBBk", "kbbbbkkbbbbk", "kbbbkoykbbbk", "kbbbkookbbbk", "kbbbbkkbbbBk", "kBBBBBBBBBBk", ".kkkkkkkkkk."],
        ["boussole"] = ["...kkkkkk...", "..kggggggk..", ".kgDDDDrDgk.", "kgDDDDrrDDgk", "kgDDDrrDDDgk", "kgDDDrrDDDgk", "kgDDDwwDDDgk", "kgDDDwwDDDgk", "kgDDwwDDDDgk", ".kgDwDDDDgk.", "..kggggggk..", "...kkkkkk..."],
        ["disque"] = [".kkkkkkkkkk.", "kuukwwwwwkUk", "kuukwwkwwkUk", "kuukwwkwwkUk", "kuukwwwwwkUk", "kuuukkkkkuUk", "kuuuuuuuuuUk", "kukkkkkkkkUk", "kukwwwwwwkUk", "kukwggggwkUk", "kukwwwwwwkUk", ".kkkkkkkkkk."],
        ["fiole"] = ["...kkkkkk...", "....kwgk....", "....kwgk....", "....kwgk....", "...kwwggk...", "...kwwggk...", "..kwccccgk..", "..kwcwccgk..", ".kwccccwcgk.", ".kwcwccccgk.", ".kkCCCCCCkk.", "..kkkkkkkk.."],
        ["engrenage"] = ["....kkkk....", ".kk.kggk.kk.", "kggkkggkkggk", ".kggggggggk.", "..kggkkggk..", "kkggk..kggkk", "kkggk..kggkk", "..kggkkggk..", ".kggggggggk.", "kggkkggkkggk", ".kk.kggk.kk.", "....kkkk...."],
        ["punaise"] = ["....kkkkk...", "....krrrk...", "....krrrk...", "....krrrk...", "...krrrrrk..", "..kRRRRRRRk.", "..kkkkkkkkk.", "......gk....", "......gk....", "......gk....", "......k.....", "............"],
        ["bouton"] = ["............", "............", "............", "..kkkkkkkk..", ".kwggggggdk.", ".kggggggddk.", ".kggggggddk.", ".kgdddddddk.", "..kkkkkkkk..", "............", "............", "............"],
        ["oeuf"] = ["....kkkk....", "...kvvvvk...", "..kvvVvvvk..", "..kvvvvvvk..", ".kvVvvvVvvk.", ".kvvvvvvvvk.", ".kvvvVvvvVk.", ".kVvvvvvvVk.", ".kvvvvVvvVk.", "..kvvvvvVk..", "...kVVVVk...", "....kkkk...."],
        ["casque"] = ["............", "..kkkkkkkk..", ".kwwwwwwggk.", "kwwwwwwwwggk", "kwwwwwwwwggk", "kwwwwwwwwggk", "kwkkkwwkkkgk", "kwk.kwwk.kgk", "kwk.kggk.kgk", "kwwkkggkkggk", ".kkk.kk.kkk.", "............"],
        ["jambieres"] = ["............", ".kkkkkkkkkk.", ".kwwwwwwwgk.", ".kwwwwwwwgk.", ".kwwwkkwwgk.", ".kwwgkkwwgk.", ".kwwgkkwwgk.", ".kwwgkkwwgk.", ".kwwgkkwwgk.", ".kwggkkwggk.", ".kkkkkkkkkk.", "............"],
        ["cache"] = ["....kkkk....", "..kkvvvvkk..", ".kvvVvvvvVk.", "kvVvvvVvvvvk", "kvvvVvvvVvvk", "kVvkkkkkkvVk", "kkkkkwwkkkkk", "kbbbkwwkbbbk", "kbobbkkbbobk", "kbobbbbbbobk", "kBBBBBBBBBBk", ".kkkkkkkkkk."],
        ["mystere"] = [".kkkkkkkkkk.", "kbbkkkkkkbbk", "kbkwwwwwwkbk", "kbkwwkkwwkbk", "kbkkkkkwwkbk", "kbbbkkwwkbbk", "kbbbkwwkbbbk", "kbbbkkkkbbbk", "kbbbkwwkbbbk", "kbbbkwwkbbbk", "kBBBkkkkBBBk", ".kkkkkkkkkk."],
        ["serrure"] = ["kkkkkkkkkkkk", "kgkgkggkgkgk", "kgkgkggkgkgk", "kggggggggggk", "kgkkkkkkkkgk", "kgkyyyyyykgk", "kgkyykkyykgk", "kgkyykkyykgk", "kgkookkookgk", "kgkkkkkkkkgk", "kgkgkggkgkgk", "kkkkkkkkkkkk"],
        ["talisman"] = ["..kk....kk..", ".kok....kok.", ".kok....kok.", "..kok..kok..", "...kokkok...", "....kook....", "...kkkkkk...", "..kcccCCCk..", "..kcwcCCCk..", "..kccCCCCk..", "...kCCCCk...", "....kkkk...."],
        ["tnt"] = [".....kk.....", ".....yk.....", ".kkkkokkkkk.", "krrRrrRrrRrk", "krrRrrRrrRrk", "kwwwwwwwwwwk", "kwkkkwkwkkwk", "kwwkwkkwwkwk", "kwwwwwwwwwwk", "krrRrrRrrRrk", "krrRrrRrrRrk", ".kkkkkkkkkk."],
        ["radar"] = ["...kkkkkk...", "..kVVVvVVk..", ".kVkkkvkkVk.", "kVkkkkvkkkVk", "kVkkkvvkrkVk", "kVkkkvkkkkVk", "kvvvvwkkkkVk", "kVkkkkkkkkVk", "kVkkokkkkkVk", ".kVkkkkkkVk.", "..kVVVVVVk..", "...kkkkkk..."],
        ["porte"] = ["..kkkkkkkk..", ".kpPPPPPPpk.", ".kPppppppPk.", ".kPpwppppPk.", ".kPpppwppPk.", ".kPppppppPk.", ".kPpwppppPk.", ".kPppppwpPk.", ".kPppppppPk.", ".kPpppwppPk.", ".kpPPPPPPpk.", "..kkkkkkkk.."],
        ["carte"] = [".kkkkkkkkkk.", "kyysyyyysyyk", "kyvvyyyysyyk", "kyvvvyyysyyk", "kysvyyyyyyyk", "kyyyyUyyryrk", "kyyyUUyyyryk", "kyyUUyyyryrk", "kyUUyyysyyyk", "kyUyyyysyyyk", "kssssssssssk", ".kkkkkkkkkk."],
        ["wagonnet"] = ["............", "kkkkkkkkkkkk", "kggggggggggk", "kgDDDDDDDDgk", "kgdddddddddk", ".kgdddddddk.", ".kgdddddddk.", ".kgdddddddk.", ".kkkkkkkkkk.", "..kwk..kwk..", "..kkk..kkk..", "bBbbBbbBbbBb"],
        ["donjon"] = ["..kkkkkkkk..", ".kggggggggk.", "kggkkkkkkggk", "kgkDDDDDDkgk", "kdkDrDDrDkdk", "kdkDDDDDDkdk", "kdkDDDDDDkdk", "kdkDDDDDDkdk", "kdkDDDDDDkdk", "kdkDDDDDDkdk", "kDkDDDDDDkDk", "kkkkkkkkkkkk"],
        ["faille"] = ["......kkk...", ".....kppk...", "....kpPk....", "...kppPk....", "...kpwpPk...", "....kpwwpk..", ".....kpwwpk.", "....kPpwpk..", "...kPpppk...", "...kPppk....", "....kpk.....", "....kk......"],
        ["trophee"] = ["..kkkkkkkk..", "kkkyyyyookkk", "kokywyyookok", "kokywyyookok", ".kkywyyookk.", "..kyyyyook..", "...kyyook...", "....kyok....", "....kyok....", "...kkkkkk...", "..kbbbbbBk..", "..kkkkkkkk.."],
        ["grotte"] = ["............", "....kkkk....", "..kkggggkk..", ".kggggggddk.", ".kggkkkkddk.", "kggkDDDDkddk", "kggkDDDDkddk", "kgkDDDDDDkdk", "kgkDDDDDDkdk", "kdkDDDDDDkdk", "kkkkkkkkkkkk", "............"],
        ["boss"] = ["k..........k", "kyk......kyk", "kyykkkkkkyyk", ".kywwwwwwyk.", ".kwwwwwwwgk.", ".kwkrwwrkgk.", ".kwrrwwrrgk.", ".kwwwkkwwgk.", "..kwwwwwgk..", "..kwkwwkgk..", "..kwkwwkgk..", "...kkkkkk..."],
        ["cle"] = ["..kkkk......", ".kyyyyk.....", "kyykkyyk....", "kyk..kyk....", "kyykkyyk....", ".kyyyyyyk...", "..kkkkyyyk..", "....kkkyyyk.", "....kykkyyyk", ".....kyykkyk", "......kk.kk.", "............"],
        ["enclume"] = ["............", "kkkkkkkkkkkk", "kwggggggggdk", "kggggggggddk", ".kkkddddkkk.", "....kddk....", "....kddk....", "...kddddk...", "..kddddddk..", ".kggggggddk.", ".kkkkkkkkkk.", "............"],
        ["quete"] = ["....kkkk....", "...kyyyok...", "...kyyyok...", "...kyyyok...", "...kyyyok...", "....kyok....", "....kyok....", "....kkkk....", "...kyyyok...", "...kyyyok...", "....kkkk....", "............"],
        ["drapeau"] = ["..kk........", "..kwkkkkk...", "..kwrrrrrkk.", "..kwrwwrrrrk", "..kwrrrrrRk.", "..kwrrrrRk..", "..kwrrRkk...", "..kwkkk.....", "..kwk.......", "..kwk.......", ".kkwkk......", ".kkkkk......"],
        ["objectif"] = [".....kk.....", "....kyyk....", "...kyooyk...", "..kyokkoyk..", ".kyok..koyk.", "kyok.rr.koyk", "kyok.rr.koyk", ".kyok..koyk.", "..kyokkoyk..", "...kyooyk...", "....kyyk....", ".....kk....."],
        ["viseur"] = [".....ww.....", ".....ww.....", "...wwwwww...", "..ww....ww..", ".ww......ww.", "www..rr..www", "www..rr..www", ".ww......ww.", "..ww....ww..", "...wwwwww...", ".....ww.....", ".....ww....."],
        ["agrandir"] = ["wwwww..wwwww", "wwwww..wwwww", "ww........ww", "ww........ww", "ww........ww", "............", "............", "ww........ww", "ww........ww", "ww........ww", "wwwww..wwwww", "wwwww..wwwww"],
        ["reduire"] = ["...ww..ww...", "...ww..ww...", "...ww..ww...", "wwwww..wwwww", "wwwww..wwwww", "............", "............", "wwwww..wwwww", "wwwww..wwwww", "...ww..ww...", "...ww..ww...", "...ww..ww..."],
        ["retour"] = ["............", "....ww......", "...www......", "..wwwwwwww..", ".wwwwwwwwww.", "..wwwwwwwww.", "...www...www", "....ww....ww", "..........ww", ".........www", "....wwwwwww.", "....wwwwww.."],
        ["plus"] = ["............", ".....ww.....", ".....ww.....", ".....ww.....", ".....ww.....", ".wwwwwwwwww.", ".wwwwwwwwww.", ".....ww.....", ".....ww.....", ".....ww.....", ".....ww.....", "............"],
        ["moins"] = ["............", "............", "............", "............", "............", ".wwwwwwwwww.", ".wwwwwwwwww.", "............", "............", "............", "............", "............"],
        ["replier"] = ["............", "....ww...ww.", "...ww...ww..", "..ww...ww...", ".ww...ww....", "ww...ww.....", "ww...ww.....", ".ww...ww....", "..ww...ww...", "...ww...ww..", "....ww...ww.", "............"],
        ["filtre"] = ["............", "..ww........", "wwwwwwwwwwww", "..ww........", "............", ".......ww...", "wwwwwwwwwwww", ".......ww...", "............", "....ww......", "wwwwwwwwwwww", "....ww......"],
        ["monde"] = ["............", "....kkkk....", "..kkccvckk..", ".kccvvvcCck.", ".kcvvvvvcCk.", "kccvvvcccccC", "kcccvvcvvcCk", ".kcccccvvvk.", ".kCccccvvCk.", "..kkCccCkk..", "....kkkk....", "............"]
    };
}
