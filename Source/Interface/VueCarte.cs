using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DungeonsTrainer.Moteur;

namespace DungeonsTrainer.Interface;

/// <summary>
/// La carte elle-même : on la fait glisser, on zoome là où est la souris, et tout reste net. Les places sont comptées en blocs du jeu
/// depuis le coin haut gauche de l'image ; l'échelle, en points d'écran par bloc.
/// </summary>
public sealed class VueCarte : FrameworkElement
{
    const double Loin = .72, Pres = 2.3, ZoomMax = 14;
    /// <summary>De loin, les lieux nombreux deviennent de simples points ; donjons et failles gardent leur image plus longtemps.</summary>
    static bool EnPoint(Calque c, double z) => c.Rang >= 6 && z < (c.Rang <= 10 ? .5 : Loin);
    [Flags] enum Couche { Aucune, Fond = 1, Brume = 2, Marques = 4, Vifs = 8, Toutes = 15 }

    readonly DrawingVisual _fond = new(), _brume = new(), _marques = new(), _vifs = new(); readonly DrawingVisual[] _couches; readonly ImagesCarte _images;
    double _ecran = 1, _x, _y, _z = .4; Couche _sales = Couche.Toutes; bool _branche; TimeSpan _avant;
    static readonly bool Anime = SystemParameters.ClientAreaAnimation;

    public VueCarte(ImagesCarte images)
    {
        _images = images; _couches = [_fond, _brume, _marques, _vifs]; foreach (var c in _couches) AddVisualChild(c); ClipToBounds = true; Focusable = true; FocusVisualStyle = null;
        RenderOptions.SetBitmapScalingMode(_fond, BitmapScalingMode.LowQuality); RenderOptions.SetBitmapScalingMode(_brume, BitmapScalingMode.Linear); RenderOptions.SetBitmapScalingMode(_marques, BitmapScalingMode.NearestNeighbor); RenderOptions.SetBitmapScalingMode(_vifs, BitmapScalingMode.NearestNeighbor);
        images.Arrivee += () => Salir(Couche.Fond); IsVisibleChanged += (_, _) => { if (IsVisible) Salir(Couche.Toutes); else Dormir(); }; SizeChanged += (_, e) => { if (e.PreviousSize.Width == 0) { _cadrer = _cadrer || !_place; } Borner(); Salir(Couche.Toutes); };
    }
    protected override int VisualChildrenCount => _couches.Length;
    protected override Visual GetVisualChild(int i) => _couches[i];
    protected override HitTestResult HitTestCore(PointHitTestParameters p) => new PointHitTestResult(this, p.HitPoint);
    protected override void OnDpiChanged(DpiScale a, DpiScale b) { base.OnDpiChanged(a, b); Salir(Couche.Toutes); }

    // ---------------------------------------------------------------- ce qu'elle montre
    Region? _region; bool _place, _cadrer;
    public Region? Region { get => _region; set { if (Equals(_region, value)) return; _region = value; _contenu = null; _vol = null; _elan = default; _survol = null; _cadrer = true; _place = false; Salir(Couche.Toutes); } }

    IReadOnlyList<Epingle> _epingles = [];
    public IReadOnlyList<Epingle> Epingles { get => _epingles; set { _epingles = value; if (_region is { } r) foreach (var e in value) (e.X, e.Y) = r.Projeter(e.Position); _nomsZ = 0; if (_survol != null && !value.Contains(_survol)) _survol = null; Salir(Couche.Marques | Couche.Vifs); } }
    public IReadOnlyList<Zone> Contrees { get => _contrees; set { _contrees = value; _nomsZ = 0; Salir(Couche.Marques); } }
    IReadOnlyList<Zone> _contrees = [];
    /// <summary>Famille mise en avant : les autres s'effacent le temps de la montrer.</summary>
    public Calque? Accent { get => _accent; set { if (_accent == value) return; _accent = value; Salir(Couche.Marques); } }
    Calque? _accent;
    public Epingle? Choisie { get => _choisie; set { if (_choisie == value) return; _choisie = value; Salir(Couche.Marques | Couche.Vifs); } }
    Epingle? _choisie;
    /// <summary>Repère qui va avec le choisi, pour le montrer d'un trait : la serrure d'un golem, le golem d'une serrure.</summary>
    public Epingle? Liee { get => _liee; set { if (_liee == value) return; _liee = value; Salir(Couche.Vifs); } }
    Epingle? _liee;
    /// <summary>Où mener le joueur : un tracé le relie à cet endroit.</summary>
    public Vec3? Cible { get => _cible; set { _cible = value; Salir(Couche.Vifs); } }
    Vec3? _cible;
    /// <summary>Tempête en cours, en blocs, pour l'entourer.</summary>
    public Vec3? Tempete { get => _tempete; set { _tempete = value; Salir(Couche.Vifs); } }
    Vec3? _tempete;

    BitmapSource? _voile; Rect _voileOu;
    /// <summary>Assombrit ce que le joueur n'a pas exploré.</summary>
    public void Voiler(Brume? b)
    {
        if (b == null || _region is not { } r) { if (_voile != null) { _voile = null; Salir(Couche.Brume); } return; }
        var p = new uint[b.Cases.Length]; for (int i = 0; i < p.Length; i++) { uint a = (uint)((255 - b.Cases[i]) * .80); p[i] = a << 24 | a * 0x0E / 255 << 16 | a * 0x10 / 255 << 8 | a * 0x14 / 255; }
        _voile = BitmapSource.Create(b.Colonnes, b.Lignes, 96, 96, PixelFormats.Pbgra32, null, p, b.Colonnes * 4); _voile.Freeze();
        var (x, y) = r.Projeter(new(b.X1 * 100, b.Y0 * 100, 0)); _voileOu = new(x, y, b.Colonnes * Brume.Pas, b.Lignes * Brume.Pas); Salir(Couche.Brume);
    }

    /// <summary>Position lissée du joueur, ou rien s'il n'est pas sur cette carte.</summary>
    Pose? _pose, _posePrec; bool _ici; double _jx, _jy, _cap, _camera; long _quand;
    public void Situer(Pose? p, bool ici)
    {
        if (p == null || !ici) { if (_ici) { _ici = false; Salir(Couche.Vifs); } _pose = p; return; }
        if (ReferenceEquals(p, _pose) && _ici) return;
        bool saut = !_ici || _pose == null || _pose.Position.Distance(p.Position) > 3000; _posePrec = saut ? p : _pose; _pose = p; _quand = Environment.TickCount64; _ici = true; bool bouge = saut || _posePrec != _pose && (_posePrec!.Position.Distance(p.Position) > 1 || Math.Abs(_posePrec.Cap - p.Cap) > .5 || Math.Abs(_posePrec.Camera - p.Camera) > .5);
        if (bouge) Salir(Couche.Vifs);
    }
    public bool JoueurVisible => _ici;
    /// <summary>Garder le joueur au centre. Faire glisser la carte y met fin.</summary>
    public bool Suivre { get => _suivre; set { if (_suivre == value) return; _suivre = value; if (value) { _vol = null; _elan = default; } SuiviChange?.Invoke(); Salir(Couche.Vifs); } }
    bool _suivre;
    public bool Atenue { get; set; }                                                // le joueur est à l'intérieur : sa place est celle de l'entrée

    public event Action? SuiviChange, VueChange; public event Action<Epingle?>? Choix; public event Action<Vec3>? Pointe;

    // ---------------------------------------------------------------- places
    double Arrondir(double v) => Math.Round(v * _ecran) / _ecran;
    double OrigineX => Arrondir(ActualWidth / 2 - _x * _z); double OrigineY => Arrondir(ActualHeight / 2 - _y * _z);
    Point Ecran(double x, double y) => new(OrigineX + x * _z, OrigineY + y * _z);
    /// <summary>Place d'un repère à l'écran.</summary>
    public Point Ou(Epingle e) => Ecran(e.X, e.Y);
    internal (double X, double Y) Bloc(Point p) => ((p.X - OrigineX) / _z, (p.Y - OrigineY) / _z);
    public double Echelle => _z;

    /// <summary>Étendue des contrées sur l'image.</summary>
    Rect Etendue { get { if (_region is not { } r) return new(0, 0, 1, 1); var (x0, y0) = r.Projeter(new(r.MaxX * 100, r.MinY * 100, 0)); var (x1, y1) = r.Projeter(new(r.MinX * 100, r.MaxY * 100, 0)); return new(new Point(x0, y0), new Point(x1, y1)); } }
    /// <summary>Endroits où il y a quelque chose, avec de la marge : c'est ce que « toute la carte » veut dire.</summary>
    public IEnumerable<Vec3> Contenu
    {
        set
        {
            _contenu = null; if (_region is not { } r) return; var o = Rect.Empty; int n = 0; foreach (var p in value) { var (x, y) = r.Projeter(p); o.Union(new Point(x, y)); n++; } if (n < 6) return;
            o.Inflate(55, 55); o.Intersect(Etendue); if (!o.IsEmpty && o.Width > 60 && o.Height > 60) _contenu = o;
        }
    }
    Rect? _contenu; Rect Utile => _contenu ?? Etendue;
    /// <summary>Largeur cachée par le volet de gauche : on cadre dans ce qui reste.</summary>
    public double Reserve { get; set; }
    double Tenir(Rect e) => Math.Min(Math.Max(100, ActualWidth - Reserve - 30) / e.Width, Math.Max(100, ActualHeight - 30) / e.Height);
    double ZoomMin => Math.Min(Tenir(Etendue), Tenir(Utile) * .8);

    void Borner()
    {
        if (_region == null || ActualWidth < 1) return; _z = Math.Clamp(_z, ZoomMin, ZoomMax); var e = Etendue; _x = Math.Clamp(_x, e.Left - Reserve / 2 / _z, e.Right); _y = Math.Clamp(_y, e.Top, e.Bottom);
    }

    // ---------------------------------------------------------------- mouvements
    sealed record Vol(double X0, double Y0, double Z0, double X1, double Y1, double Z1, double Duree, double Recul) { public double T; }
    Vol? _vol; Vector _elan; double _zVise; Point _ancre; (double X, double Y) _bloc; bool _zoome; readonly HashSet<Key> _fleches = [];

    /// <summary>Montre toute la carte.</summary>
    public void Cadrer(bool anime = true) { Suivre = false; Embrasser(anime); }
    void Embrasser(bool anime) { var e = Utile; double z = Math.Min(Tenir(e), 3); Aller(e.Left + e.Width / 2 - Reserve / 2 / z, e.Top + e.Height / 2, z, anime); }
    /// <summary>Amène un endroit au centre de la partie libre. L'échelle ne baisse jamais, pour ne pas perdre ses repères.</summary>
    public void AllerA(Vec3 p, double echelle = 0, bool anime = true)
    {
        if (_region is not { } r) return; var (x, y) = r.Projeter(p); double z = Math.Max(echelle, _z); Aller(x - Reserve / 2 / z, y, z, anime);
    }
    void Aller(double x, double y, double z, bool anime)
    {
        _cadrer = false; _place = true; _zoome = false; _elan = default; z = Math.Clamp(z, ZoomMin, ZoomMax); if (!anime || !Anime || ActualWidth < 1) { (_x, _y, _z) = (x, y, z); Borner(); Salir(Couche.Toutes); return; }
        double loin = Math.Sqrt((x - _x) * (x - _x) + (y - _y) * (y - _y)) * Math.Min(z, _z) / Math.Max(300, ActualWidth); _vol = new(_x, _y, _z, x, y, z, Math.Clamp(.28 + loin * .12, .28, .85), Math.Clamp((loin - 1) * .35, 0, 1.3)); Reveiller();
    }
    public void Zoomer(double facteur, Point? ou = null)
    {
        if (_region == null) return; var p = ou ?? new Point(Reserve / 2 + ActualWidth / 2, ActualHeight / 2); if (_suivre && _ici) p = Ecran(_jx, _jy);
        _vol = null; _elan = default; _zVise = Math.Clamp((_zoome ? _zVise : _z) * facteur, ZoomMin, ZoomMax); _ancre = p; _bloc = Bloc(p); _zoome = true; if (!Anime) { _z = _zVise; Ancrer(); _zoome = false; Borner(); Salir(Couche.Toutes); } else Reveiller();
    }
    void Ancrer() { _x = _bloc.X - (_ancre.X - ActualWidth / 2) / _z; _y = _bloc.Y - (_ancre.Y - ActualHeight / 2) / _z; }

    void Salir(Couche c) { _sales |= c; Reveiller(); }
    bool _eveillee = true; /// <summary>Faux quand la fenêtre est réduite : plus rien ne se dessine.</summary>
    public bool Eveillee { get => _eveillee; set { _eveillee = value; if (value) Salir(Couche.Toutes); else Dormir(); } }
    /// <summary>De nouvelles images sont arrivées.</summary>
    public void Rafraichir() => Salir(Couche.Fond);
    void Reveiller() { if (_branche || !IsVisible || !_eveillee) return; _branche = true; _avant = TimeSpan.Zero; CompositionTarget.Rendering += Image; }
    void Dormir() { if (!_branche) return; _branche = false; CompositionTarget.Rendering -= Image; }

    (double, double, double) _dite; // dernière vue annoncée
    void Image(object? s, EventArgs a)
    {
        var t = ((RenderingEventArgs)a).RenderingTime; if (t == _avant || ActualWidth < 1) return; double dt = _avant == TimeSpan.Zero ? 1 / 60.0 : Math.Min(.1, (t - _avant).TotalSeconds); _avant = t;
        _ecran = VisualTreeHelper.GetDpi(this).DpiScaleX; if (_cadrer && _region != null) Embrasser(false);
        bool vit = Avancer(dt); Borner(); if (_dite != (_x, _y, _z)) { _dite = (_x, _y, _z); _sales = Couche.Toutes; VueChange?.Invoke(); }
        var c = _sales; _sales = 0; if (c.HasFlag(Couche.Fond)) DessinerFond(); if (c.HasFlag(Couche.Brume)) DessinerBrume(); if (c.HasFlag(Couche.Marques)) DessinerMarques(); if (c != 0) DessinerVifs();
        if (!vit && _sales == 0) Dormir();
    }

    /// <summary>Fait avancer tout ce qui bouge. Vrai tant qu'il faut continuer.</summary>
    bool Avancer(double dt)
    {
        bool vit = false;
        if (_ici && _pose != null)
        {   // entre deux lectures du jeu, le joueur glisse au lieu de sauter
            double k = Anime ? Math.Clamp((Environment.TickCount64 - _quand) / 45.0, 0, 1) : 1; var a = _posePrec!; var (x0, y0) = _region!.Projeter(a.Position); var (x1, y1) = _region.Projeter(_pose.Position); (_jx, _jy) = (x0 + (x1 - x0) * k, y0 + (y1 - y0) * k); _cap = Tourner(a.Cap, _pose.Cap, k); _camera = Tourner(a.Camera, _pose.Camera, k);
            if (k < 1) { vit = true; _sales |= Couche.Vifs; }
        }
        if (_vol is { } v)
        {
            v.T = Math.Min(1, v.T + dt / v.Duree); double e = v.T < .5 ? 4 * v.T * v.T * v.T : 1 - Math.Pow(-2 * v.T + 2, 3) / 2; _x = v.X0 + (v.X1 - v.X0) * e; _y = v.Y0 + (v.Y1 - v.Y0) * e; _z = Math.Exp(Math.Log(v.Z0) + (Math.Log(v.Z1) - Math.Log(v.Z0)) * e - Math.Sin(Math.PI * e) * v.Recul); if (v.T >= 1) _vol = null; vit = true;
        }
        if (_zoome) { double r = _zVise / _z; if (Math.Abs(Math.Log(r)) < .002) { _z = _zVise; _zoome = false; } else { _z *= Math.Pow(r, 1 - Math.Exp(-dt * 17)); vit = true; } Ancrer(); }
        if (_fleches.Count > 0) { double p = 620 * dt / _z; Rompre(); if (_fleches.Contains(Key.Left)) _x -= p; if (_fleches.Contains(Key.Right)) _x += p; if (_fleches.Contains(Key.Up)) _y -= p; if (_fleches.Contains(Key.Down)) _y += p; vit = true; }
        if (_elan.LengthSquared > 100) { _x -= _elan.X * dt / _z; _y -= _elan.Y * dt / _z; _elan *= Math.Exp(-dt * 5.5); vit = true; } else _elan = default;
        if (_suivre && _ici && _vol == null)
        {
            double cx = _jx - Reserve / 2 / _z, cy = _jy, k = Anime ? 1 - Math.Exp(-dt * 9) : 1; if (Math.Abs(cx - _x) * _z + Math.Abs(cy - _y) * _z < .4) (_x, _y) = (cx, cy); else { _x += (cx - _x) * k; _y += (cy - _y) * k; vit = true; }
        }
        if (_tempete != null && Anime) { _onde = (_onde + dt * .55) % 1; _sales |= Couche.Vifs; vit = true; }
        return vit;
    }
    double _onde;
#if ESSAIS
    internal void Mesurer() { DessinerFond(); DessinerBrume(); DessinerMarques(); DessinerVifs(); }
#endif
    static double Tourner(double a, double b, double k) { double d = (b - a) % 360; if (d > 180) d -= 360; if (d < -180) d += 360; return a + d * k; }
    void Rompre() { _vol = null; if (_suivre) Suivre = false; }

    // ---------------------------------------------------------------- dessin
    /// <summary>Couleur du vide autour du monde.</summary>
    internal static readonly Color Fond = Color.FromRgb(0x0E, 0x11, 0x16);
    static readonly SolidColorBrush Vide = Gele("#0E1116"), Plaque = Gele("#E0101216"); static SolidColorBrush Gele(string c) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)); b.Freeze(); return b; }
    static Pen Trait(Brush b, double e) { var p = new Pen(b, e) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; p.Freeze(); return p; }

    void DessinerFond()
    {
        using var d = _fond.RenderOpen(); double l = ActualWidth, h = ActualHeight; d.DrawRectangle(Vide, null, new Rect(0, 0, l, h)); if (_region is not { } r) return;
        double pas = Region.Carreau * _z, ox = OrigineX, oy = Arrondir(OrigineY - r.Debord * _z); int n = r.Carreaux, c0 = Math.Max(0, (int)Math.Floor(-ox / pas)), c1 = Math.Min(n - 1, (int)Math.Floor((l - ox) / pas)), l0 = Math.Max(0, (int)Math.Floor(-oy / pas)), l1 = Math.Min(n - 1, (int)Math.Floor((h - oy) / pas)), t = ImagesCarte.Pour(pas * _ecran);
        RenderOptions.SetBitmapScalingMode(_fond, pas * _ecran > Copiste.Cote * 1.9 ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.LowQuality); _images.Commencer();
        var vues = new List<(BitmapSource Image, Rect Ou)>(); for (int y = l0; y <= l1; y++)
            for (int c = c0; c <= c1; c++)
                if (_images.Donner(r.Nom, c, y, t) is { } b) { double x0 = ox + Arrondir(c * pas), y0 = oy + Arrondir(y * pas); vues.Add((b, new Rect(x0, y0, ox + Arrondir((c + 1) * pas) - x0, oy + Arrondir((y + 1) * pas) - y0))); }
        double bord = 1 / _ecran; foreach (var (b, ou) in vues) { var o = ou; o.Inflate(bord, bord); d.DrawImage(b, o); } foreach (var (b, ou) in vues) d.DrawImage(b, ou); // le lissage pâlit le bord de chaque image : la même, un peu plus grande, comble la jointure
        var (bx, by) = Bloc(new(l / 2, h / 2)); _images.Lancer(bx / Region.Carreau, (by + r.Debord) / Region.Carreau);
    }

    void DessinerBrume()
    {
        using var d = _brume.RenderOpen(); if (_voile == null) return; var a = Ecran(_voileOu.Left, _voileOu.Top); d.DrawImage(_voile, new Rect(a.X, a.Y, _voileOu.Width * _z, _voileOu.Height * _z));
    }

    readonly List<(Rect Ou, Epingle E)> _touches = [];
    int Points(double cible, int cote) => Math.Max(1, (int)Math.Round(cible * _ecran / cote));

    void DessinerMarques()
    {
        using var d = _marques.RenderOpen(); _touches.Clear(); if (_region is not { } r) return; double l = ActualWidth, h = ActualHeight; bool pres = _z >= Pres; int k = Points(pres ? 34 : 21, 18), kp = Points(pres ? 12 : 8.5, 7);
        double cote = Jetons.Cote * k / _ecran, petit = 7 * kp / _ecran, utile = (Jetons.Cote - 2) * k / _ecran; var places = new List<Rect>(); var noms = new List<(Epingle E, Rect Jeton)>();
        foreach (var e in _epingles.OrderBy(e => ReferenceEquals(e, _choisie) ? -1 : e.Calque.Rang).ThenBy(e => e.Aspect == Aspect.Ouvert ? 0 : 1))
        {
            var p = Ecran(e.X, e.Y); if (p.X < -30 || p.Y < -30 || p.X > l + 30 || p.Y > h + 30) continue; bool choisi = ReferenceEquals(e, _choisie), accent = _accent == null || e.Calque == _accent;
            var ou = new Rect(Arrondir(p.X - utile / 2), Arrondir(p.Y - utile / 2), utile, utile); bool point = !choisi && (EnPoint(e.Calque, _z) && _accent != e.Calque || places.Any(o => Couvre(o, ou)));
            double voile = accent ? choisi || e.Connu && e.Aspect is Aspect.Normal or Aspect.Ouvert ? 1 : .62 : .16; if (voile < 1) d.PushOpacity(voile);
            if (point) { var o = new Rect(Arrondir(p.X - petit / 2), Arrondir(p.Y - petit / 2), petit, petit); d.DrawImage(Jetons.Point(e.Calque.Teinte, e.Aspect, kp, _ecran), o); o.Inflate(2, 2); _touches.Add((o, e)); }
            else { double m = k / _ecran; d.DrawImage(Jetons.Jeton(e.Icone != "" ? e.Icone : e.Calque.Icone, e.Calque.Teinte, e.Aspect, k, _ecran), new Rect(ou.X - m, ou.Y - m, cote, cote)); places.Add(ou); _touches.Add((ou, e)); if (accent && (pres && e.Calque.Rang < 13 || _z >= 1.35 && e.Calque.Rang is 0 or 2 or 3)) noms.Add((e, ou)); }
            if (voile < 1) d.Pop();
        }
        foreach (var (e, ou) in noms)
        {
            var t = Ecrire(e.Titre, 12, e.Aspect is Aspect.Ferme or Aspect.Fait || !e.Connu ? Teintes.Doux : Teintes.Texte); var o = new Rect(Math.Round(ou.X + ou.Width / 2 - t.Width / 2) - 5, Math.Round(ou.Bottom) + 2, Math.Ceiling(t.Width) + 10, 18); if (places.Any(x => x.IntersectsWith(o))) continue;
            d.DrawRectangle(Plaque, null, o); d.DrawText(t, new Point(o.X + 5, o.Y + 1)); places.Add(o);
        }
        if (_z < 1.5)
        {
            double voile = Math.Clamp((1.5 - _z) / .35, 0, 1); d.PushOpacity(voile); int kt = Points(_z < .55 ? 2 : 3, 1);
            ArrangerNoms(r, kt); var ecrits = new List<Rect>(); foreach (var (z, x, y, u) in _noms)
            {   // un nom que le bord couperait glisse vers l'intérieur, et ne sort qu'avec le centre de sa contrée
                var b = Jetons.Titre(z.Titre, Teintes.Texte.Color, kt, _ecran); var c = Ecran(x, y); var p = c + u; var q = new Point(Retenir(p.X, c.X, b.Width / 2, Reserve + 9, ActualWidth - 9), Retenir(p.Y, c.Y, b.Height / 2, 9, ActualHeight - 9)); Rect Autour(Point m) => new(Arrondir(m.X - b.Width / 2), Arrondir(m.Y - b.Height / 2), b.Width, b.Height);
                var o = Autour(q); if (ecrits.Any(e => e.IntersectsWith(o))) o = Autour(p); ecrits.Add(o); d.DrawImage(b, o);
            }
            d.Pop();
        }
    }
    readonly List<(Zone Zone, double X, double Y, Vector Ecart)> _noms = []; double _nomsZ; int _nomsK;
    /// <summary>Pose chaque nom de contrée près de son centre, là où il cache le moins de repères et aucun autre nom. Refait par paliers de zoom, pour que rien ne sautille.</summary>
    void ArrangerNoms(Region r, int k)
    {
        double z = Math.Pow(2, Math.Round(Math.Log2(_z) * 3) / 3); if (z == _nomsZ && k == _nomsK) return; _nomsZ = z; _nomsK = k; _noms.Clear(); var points = _epingles.Select(e => new Point(e.X * z, e.Y * z)).ToList(); var pris = new List<Rect>();
        foreach (var c in _contrees.Select(c => (Zone: c, P: r.Projeter(c.Position))).OrderBy(c => c.P.Y).ThenBy(c => c.P.X))
        {
            var b = Jetons.Titre(c.Zone.Titre, Teintes.Texte.Color, k, _ecran); double mieux = 1e9; Vector ou = default; Rect place = default;
            for (int dy = -6; dy <= 6; dy++)
                for (int dx = -4; dx <= 4; dx++)
                {
                    var u = new Vector(dx * 26, dy * 15); var o = new Rect(c.P.X * z + u.X - b.Width / 2, c.P.Y * z + u.Y - b.Height / 2, b.Width, b.Height); double prix = u.Length * .16; if (prix >= mieux || pris.Any(p => p.IntersectsWith(o))) continue;
                    var large = o; large.Inflate(5, 5); prix += points.Count(large.Contains) * 5; if (prix < mieux) (mieux, ou, place) = (prix, u, o);
                }
            if (mieux < 1e9) { place.Inflate(7, 3); pris.Add(place); _noms.Add((c.Zone, c.P.X, c.P.Y, ou)); }
        }
    }
    static double Retenir(double p, double centre, double demi, double de, double a) => Math.Min(Math.Max(p, de + demi - 2 * Math.Max(0, de - centre)), a - demi + 2 * Math.Max(0, centre - a));
    static bool Couvre(Rect a, Rect b) { double x = Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left), y = Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Top, b.Top); return x > 0 && y > 0 && x * y > a.Width * a.Height * .3; }

    static readonly Typeface Police = new(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal); readonly Dictionary<(string, double, Brush, double), FormattedText> _textes = [];
    FormattedText Ecrire(string s, double taille, Brush c)
    {
        if (_textes.TryGetValue((s, taille, c, _ecran), out var t)) return t; if (_textes.Count > 900) _textes.Clear(); return _textes[(s, taille, c, _ecran)] = new(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Police, taille, c, _ecran) { MaxLineCount = 1, MaxTextWidth = 260, Trimming = TextTrimming.CharacterEllipsis };
    }

    static readonly Pen Cerne = Trait(Gele("#F00E1014"), 5), Contour = Trait(Gele("#0E1014"), 2.2), Selection = Trait(Teintes.Lueur, 2); static readonly SolidColorBrush Tirets = Gele("#FFE3A3"), Ombre = Gele("#B00E1014");
    static readonly Geometry Fleche = Geometry.Parse("M 0,-12 L 9,9 L 0,4.5 L -9,9 Z"), Eclat = Geometry.Parse("M 0,-7.5 L 0,2.6 L -5,5.2 Z"); static VueCarte() { Fleche.Freeze(); Eclat.Freeze(); }

    /// <summary>Petits carrés d'un point à l'autre, en laissant de la place aux deux bouts.</summary>
    void Pointiller(DrawingContext d, Point a, Point b, double debut, double fin)
    {
        var u = b - a; double n = u.Length; if (n <= debut + fin) return; u /= n;
        for (double s = debut; s < Math.Min(n - fin, 6000); s += 11) { var p = a + u * s; if (p.X < -9 || p.Y < -9 || p.X > ActualWidth + 9 || p.Y > ActualHeight + 9) continue; double q = Arrondir(p.X - 2.5), w = Arrondir(p.Y - 2.5); d.DrawRectangle(Ombre, null, new Rect(q - 1, w - 1, 7, 7)); d.DrawRectangle(Tirets, null, new Rect(q, w, 5, 5)); }
    }

    void DessinerVifs()
    {
        using var d = _vifs.RenderOpen(); if (_region is not { } r) return;
        if (_tempete is { } o) { var (x, y) = r.Projeter(o); var c = Ecran(x, y); for (int i = 0; i < 2; i++) { double t = (_onde + i * .5) % 1, ray = 14 + 46 * t; var b = new SolidColorBrush(Color.FromArgb((byte)(210 * (1 - t)), 0x5B, 0xD3, 0xC4)); d.DrawEllipse(null, new Pen(b, 3), c, ray, ray); } }
        var moi = Ecran(_jx, _jy);
        if (_ici && _cible is { } v)
        {
            var (x, y) = r.Projeter(v); Pointiller(d, moi, Ecran(x, y), 20, 14);
        }
        if (_ici)
        {
            if (!Atenue)
            {
                double a = (_camera - 90) * Math.PI / 180, o2 = 34 * Math.PI / 180, ray = 86; Point P(double t) => new(moi.X + Math.Cos(t) * ray, moi.Y + Math.Sin(t) * ray); var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(moi, true, true); c.LineTo(P(a - o2), false, false); c.ArcTo(P(a + o2), new Size(ray, ray), 0, false, SweepDirection.Clockwise, false, false); }
                var lueur = new RadialGradientBrush { MappingMode = BrushMappingMode.Absolute, Center = moi, GradientOrigin = moi, RadiusX = ray, RadiusY = ray, GradientStops = { new(Color.FromArgb(120, 255, 236, 190), .08), new(Color.FromArgb(0, 255, 226, 160), 1) } }; d.DrawGeometry(lueur, null, g);
            }
            d.PushTransform(new TranslateTransform(moi.X, moi.Y)); d.DrawEllipse(Ombre, null, new Point(0, 1), 17, 17); d.PushTransform(new RotateTransform(_cap)); d.DrawGeometry(Atenue ? Teintes.Doux : Teintes.Texte, Contour, Fleche); d.DrawGeometry(Atenue ? Teintes.Eteint : Teintes.Ambre, null, Eclat); d.Pop(); d.Pop();
        }
        if (_choisie is { } un && Liee is { } autre) { d.PushOpacity(.85); Pointiller(d, Ou(un), Ou(autre), 24, 22); d.Pop(); }
        if (_choisie is { } ch) { var p = Ou(ch); double q = (Points(_z >= Pres ? 34 : 21, 18) * 18 / _ecran) / 2 + 4; d.DrawRectangle(null, Selection, new Rect(Arrondir(p.X - q), Arrondir(p.Y - q), q * 2, q * 2)); }
        if (_survol is { } e && !ReferenceEquals(e, _choisie))
        {
            var p = Ou(e); var t = Ecrire(e.Titre, 13, Teintes.Texte); var s = Ecrire(SousTitre?.Invoke(e) ?? e.Calque.Nom, 11.5, Teintes.Doux); double w = Math.Ceiling(Math.Max(t.Width, s.Width)) + 20, x = Math.Clamp(Math.Round(p.X - w / 2), 4, Math.Max(4, ActualWidth - w - 4)), y = Math.Round(p.Y - 22 - 42); if (y < 4) y = Math.Round(p.Y + 22);
            d.DrawRectangle(Teintes.Cuivre, null, new Rect(x - 1, y - 1, w + 2, 42)); d.DrawRectangle(Teintes.Creux, null, new Rect(x, y, w, 40)); d.DrawText(t, new Point(x + 10, y + 3)); d.DrawText(s, new Point(x + 10, y + 21));
        }
    }
    /// <summary>Seconde ligne de l'étiquette au passage de la souris.</summary>
    public Func<Epingle, string>? SousTitre { get; set; }

    // ---------------------------------------------------------------- souris et clavier
    Epingle? _survol; Point _depart, _dernier; bool _presse, _glisse; Vector _vitesse; int _instant;

    Epingle? Sous(Point p) => _touches.Where(t => t.Ou.Contains(p)).OrderBy(t => (new Point(t.Ou.X + t.Ou.Width / 2, t.Ou.Y + t.Ou.Height / 2) - p).LengthSquared).Select(t => t.E).FirstOrDefault();
    void Survoler(Epingle? e) { if (ReferenceEquals(e, _survol)) return; _survol = e; Cursor = e != null ? Cursors.Hand : null; Salir(Couche.Vifs); }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { Focus(); if (Appuyer(e.GetPosition(this), e.ClickCount, e.Timestamp)) CaptureMouse(); e.Handled = true; }
    protected override void OnMouseMove(MouseEventArgs e) => Bouger(e.GetPosition(this), e.Timestamp);
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (!_presse) return; Lacher(e.GetPosition(this), e.Timestamp); ReleaseMouseCapture(); e.Handled = true; }
    protected override void OnLostMouseCapture(MouseEventArgs e) { base.OnLostMouseCapture(e); _presse = _glisse = false; Cursor = null; }
    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e) { Focus(); Designer(e.GetPosition(this)); e.Handled = true; }
    protected override void OnMouseWheel(MouseWheelEventArgs e) { Zoomer(Math.Pow(1.28, e.Delta / 120.0), e.GetPosition(this)); e.Handled = true; }
    protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); if (!_presse) Survoler(null); }

    /// <summary>Bouton enfoncé. Vrai si un glissement peut commencer.</summary>
    internal bool Appuyer(Point p, int clics, int t)
    {
        if (clics == 2 && Sous(p) == null) { Zoomer(2, p); return false; } _presse = true; _glisse = false; _depart = _dernier = p; _elan = _vitesse = default; _instant = t; return true;
    }
    internal void Bouger(Point p, int t)
    {
        if (!_presse) { Survoler(Sous(p)); return; }
        if (!_glisse && (p - _depart).Length < 5) return; if (!_glisse) { _glisse = true; _zoome = false; Rompre(); Survoler(null); Cursor = Cursors.SizeAll; }
        var u = p - _dernier; int dt = Math.Max(1, t - _instant); if (u.LengthSquared == 0) return; _x -= u.X / _z; _y -= u.Y / _z; Borner(); _vitesse = _vitesse * .6 + u / dt * 1000 * .4; _dernier = p; _instant = t; _sales = Couche.Toutes; Reveiller(); VueChange?.Invoke();
    }
    internal void Lacher(Point p, int t)
    {
        bool glisse = _glisse; _presse = _glisse = false; Cursor = null; if (!glisse) { Choix?.Invoke(Sous(p)); return; }
        if (Anime && t - _instant < 60 && _vitesse.Length > 120) { _elan = _vitesse; if (_elan.Length > 4200) _elan *= 4200 / _elan.Length; Reveiller(); }
    }
    /// <summary>Clic droit : un repère s'il y en a un dessous, l'endroit pointé sinon.</summary>
    internal void Designer(Point p) { if (_region is not { } r) return; if (Sous(p) is { } m) { Choix?.Invoke(m); return; } var (x, y) = Bloc(p); Pointe?.Invoke(r.Situer(x, y)); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e); switch (e.Key)
        {
            case Key.Left or Key.Right or Key.Up or Key.Down: _fleches.Add(e.Key); Reveiller(); e.Handled = true; break;
            case Key.Add or Key.OemPlus: Zoomer(1.5); e.Handled = true; break;
            case Key.Subtract or Key.OemMinus: Zoomer(1 / 1.5); e.Handled = true; break;
            case Key.End: Cadrer(); e.Handled = true; break;
        }
    }
    protected override void OnKeyUp(KeyEventArgs e) { base.OnKeyUp(e); if (_fleches.Remove(e.Key)) e.Handled = true; }
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) { base.OnLostKeyboardFocus(e); _fleches.Clear(); }
}
