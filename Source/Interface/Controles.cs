using System.Globalization;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using DungeonsTrainer.Mods;

namespace DungeonsTrainer.Interface;

public static class Teintes
{
    static SolidColorBrush B(string c) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)); b.Freeze(); return b; }
    public static readonly SolidColorBrush Fond = B("#15171C"), Panneau = B("#1D2027"), Creux = B("#121419"), Survol = B("#262A33"), Trait = B("#2E333E"), Texte = B("#ECE9E2"), Doux = B("#9BA2AE"), Eteint = B("#5D6472"),
        Ambre = B("#FFC35C"), Lueur = B("#FFE3A3"), Rouge = B("#FF4B3A"), RougeEteint = B("#8A3229"), RougeSourd = B("#47201B"), Cuivre = B("#C9785A"), CuivreSombre = B("#6B4434"), Patine = B("#62B8A0"), Vide = B("#00000000");
}

public abstract class Pixels : FrameworkElement
{
    protected Pixels() { SnapsToDevicePixels = true; RenderOptions.SetEdgeMode(this, EdgeMode.Aliased); }
    protected static void Bloc(DrawingContext d, Brush b, double x, double y, double l, double h) => d.DrawRectangle(b, null, new Rect(x, y, l, h));
}

/// <summary>Titre dans la police en pixels du trainer.</summary>
public sealed class TextePixel : Pixels
{
    public static readonly DependencyProperty TexteProperty = DependencyProperty.Register(nameof(Texte), typeof(string), typeof(TextePixel), new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty PointProperty = DependencyProperty.Register(nameof(Point), typeof(double), typeof(TextePixel), new FrameworkPropertyMetadata(2.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty CouleurProperty = DependencyProperty.Register(nameof(Couleur), typeof(Brush), typeof(TextePixel), new FrameworkPropertyMetadata(Teintes.Texte, FrameworkPropertyMetadataOptions.AffectsRender));
    public string Texte { get => (string)GetValue(TexteProperty); set => SetValue(TexteProperty, value); }
    public double Point { get => (double)GetValue(PointProperty); set => SetValue(PointProperty, value); }
    public Brush Couleur { get => (Brush)GetValue(CouleurProperty); set => SetValue(CouleurProperty, value); }
    protected override Size MeasureOverride(Size s) { var (p, l) = Dessins.Tracer(Texte ?? ""); return new(l * Point, 11 * Point); }
    protected override void OnRender(DrawingContext d) { foreach (var (x, y, l) in Dessins.Tracer(Texte ?? "").Points) Bloc(d, Couleur, x * Point, y * Point, l * Point, Point); }
    protected override AutomationPeer OnCreateAutomationPeer() => new Pair(this);
    sealed class Pair(TextePixel t) : FrameworkElementAutomationPeer(t) { protected override string GetNameCore() => t.Texte; protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text; }
}

/// <summary>Icône 12 × 12 en pixels.</summary>
public sealed class Icone : Pixels
{
    public static readonly DependencyProperty NomProperty = DependencyProperty.Register(nameof(Nom), typeof(string), typeof(Icone), new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty TerneProperty = DependencyProperty.Register(nameof(Terne), typeof(bool), typeof(Icone), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
    public string Nom { get => (string)GetValue(NomProperty); set => SetValue(NomProperty, value); }
    public bool Terne { get => (bool)GetValue(TerneProperty); set => SetValue(TerneProperty, value); }
    static readonly Dictionary<(char, bool), SolidColorBrush> Pinceaux = [];
    static SolidColorBrush Pinceau(char c, bool terne)
    {
        if (Pinceaux.TryGetValue((c, terne), out var b)) return b;
        var k = Dessins.Palette[c];
        if (terne) { double g = 0.3 * k.R + 0.59 * k.G + 0.11 * k.B; k = Color.FromRgb((byte)(k.R * .25 + g * .45), (byte)(k.G * .25 + g * .47), (byte)(k.B * .25 + g * .52)); }
        b = new SolidColorBrush(k); b.Freeze(); return Pinceaux[(c, terne)] = b;
    }
    protected override Size MeasureOverride(Size s) => new(double.IsNaN(Width) ? 24 : Width, double.IsNaN(Height) ? 24 : Height);
    protected override void OnRender(DrawingContext d)
    {
        if (!Dessins.Icones.TryGetValue(Nom ?? "", out var l)) return; double p = Math.Min(ActualWidth, ActualHeight) / 12;
        for (int y = 0; y < l.Length; y++)
            for (int x = 0; x < l[y].Length; x++)
            {
                char c = l[y][x]; if (c == '.') continue; int x0 = x; while (x + 1 < l[y].Length && l[y][x + 1] == c) x++;
                Bloc(d, Pinceau(c, Terne), x0 * p, y * p, (x - x0 + 1) * p, p);
            }
    }
}

/// <summary>Fond d'ardoise : quelques blocs à peine plus clairs ou plus sombres.</summary>
public static class Ardoise
{
    public static Brush Creer(string clair, string sombre, int graine, double pas = 8)
    {
        var g = new DrawingGroup(); var a = new Random(graine); const int n = 16;
        SolidColorBrush Bc(string c) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)); b.Freeze(); return b; }
        var c1 = Bc(clair); var c2 = Bc(sombre);
        using (var d = g.Open())
        {
            d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, n * pas, n * pas));
            for (int i = 0; i < 34; i++) { int l = a.Next(1, 4), x = a.Next(0, n - l), y = a.Next(0, n); d.DrawRectangle(i % 2 == 0 ? c1 : c2, null, new Rect(x * pas, y * pas, l * pas, pas)); }
        }
        g.Freeze(); var r = new DrawingBrush(g) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, n * pas, n * pas), ViewportUnits = BrushMappingMode.Absolute, Stretch = Stretch.None };
        RenderOptions.SetCachingHint(r, CachingHint.Cache); r.Freeze(); return r;
    }
}

/// <summary>Lampe de cuivre : allumée quand le mod est actif.</summary>
public sealed class Lampe : ButtonBase
{
    public static readonly DependencyProperty AllumeeProperty = DependencyProperty.Register(nameof(Allumee), typeof(bool), typeof(Lampe), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender, (o, _) => ((Lampe)o).Animer()));
    public static readonly DependencyProperty AlimenteeProperty = DependencyProperty.Register(nameof(Alimentee), typeof(bool), typeof(Lampe), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender, (o, _) => ((Lampe)o).Animer()));
    static readonly DependencyProperty HaloProperty = DependencyProperty.Register("Halo", typeof(double), typeof(Lampe), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public bool Allumee { get => (bool)GetValue(AllumeeProperty); set => SetValue(AllumeeProperty, value); }
    /// <summary>Vrai quand le jeu est relié : sinon la lampe est seulement armée.</summary>
    public bool Alimentee { get => (bool)GetValue(AlimenteeProperty); set => SetValue(AlimenteeProperty, value); }

    public Lampe() { SnapsToDevicePixels = true; RenderOptions.SetEdgeMode(this, EdgeMode.Aliased); Cursor = Cursors.Hand; FocusVisualStyle = null; Template = null; IsMouseDirectlyOverChanged += (_, _) => InvalidateVisual(); GotKeyboardFocus += (_, _) => InvalidateVisual(); LostKeyboardFocus += (_, _) => InvalidateVisual(); }
    void Animer() => BeginAnimation(HaloProperty, new DoubleAnimation(Allumee && Alimentee ? 1 : 0, TimeSpan.FromMilliseconds(Allumee ? 160 : 110)));

    static readonly Color[] Eteinte = [C("#0E1014"), C("#6B4A3B"), C("#4A3329"), C("#262A31"), C("#1B1E24"), C("#30353F")], Allume = [C("#0E1014"), C("#E09A6E"), C("#A9674A"), C("#FFC24D"), C("#FF9E2C"), C("#FFF3CF")], Armee = [C("#0E1014"), C("#A9674A"), C("#6B4434"), C("#6E5326"), C("#4C3A1D"), C("#8F6E33")];
    static Color C(string s) => (Color)ColorConverter.ConvertFromString(s);
    static readonly string[] Motif = [".000000000000.", "01111111111110", "01222222222210", "01203333330210", "01233555533210", "01235555553210", "01235544553210", "01235544553210", "01235555553210", "01233555533210", "01203333330210", "01222222222210", "01111111111110", ".000000000000."];

    protected override Size MeasureOverride(Size s) => new(double.IsNaN(Width) ? 42 : Width, double.IsNaN(Height) ? 42 : Height);
    protected override void OnRender(DrawingContext d)
    {
        double l = ActualWidth, h = ActualHeight, halo = (double)GetValue(HaloProperty), p = Math.Min(l, h) / 20, o = (l - 14 * p) / 2; d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, l, h));
        if (halo > 0)
        {
            var lueur = new RadialGradientBrush(Color.FromArgb((byte)(135 * halo), 255, 176, 60), Color.FromArgb(0, 255, 150, 40)); d.DrawEllipse(lueur, null, new Point(l / 2, h / 2), l * .72, h * .72);
        }
        var pal = Allumee ? (Alimentee ? Allume : Armee) : Eteinte;
        for (int y = 0; y < 14; y++)
            for (int x = 0; x < 14; x++)
            {
                char c = Motif[y][x]; if (c == '.') continue; int x0 = x; while (x + 1 < 14 && Motif[y][x + 1] == c) x++;
                var k = pal[c - '0']; if (IsMouseOver && c is '1' or '2') k = Color.FromRgb((byte)Math.Min(255, k.R + 26), (byte)Math.Min(255, k.G + 22), (byte)Math.Min(255, k.B + 18));
                d.DrawRectangle(new SolidColorBrush(k), null, new Rect(o + x0 * p, o + y * p, (x - x0 + 1) * p, p));
            }
        if (IsKeyboardFocused) d.DrawRectangle(null, new Pen(Teintes.Lueur, 1.5), new Rect(o - 3, o - 3, 14 * p + 6, 14 * p + 6));
    }
    protected override void OnMouseEnter(MouseEventArgs e) { base.OnMouseEnter(e); InvalidateVisual(); }
    protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); InvalidateVisual(); }
    protected override AutomationPeer OnCreateAutomationPeer() => new Pair(this);
    sealed class Pair(Lampe l) : ButtonBaseAutomationPeer(l), System.Windows.Automation.Provider.IToggleProvider
    {
        public override object GetPattern(PatternInterface p) => p == PatternInterface.Toggle ? this : base.GetPattern(p);
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.CheckBox;
        protected override string GetClassNameCore() => "Lampe";
        public System.Windows.Automation.ToggleState ToggleState => l.Allumee ? System.Windows.Automation.ToggleState.On : System.Windows.Automation.ToggleState.Off;
        public void Toggle() => l.Dispatcher.BeginInvoke(l.OnClick);
    }
}

/// <summary>Fil de redstone qui relie les lampes d'un groupe : allumé jusqu'au dernier mod actif.</summary>
public sealed class Fil : Pixels
{
    public static readonly DependencyProperty HautProperty = Dp("Haut"), BasProperty = Dp("Bas"), BrancheProperty = Dp("Branche"), DernierProperty = Dp("Dernier"), AlimenteProperty = Dp("Alimente");
    static DependencyProperty Dp(string n) => DependencyProperty.Register(n, typeof(bool), typeof(Fil), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
    /// <summary>Le courant arrive jusqu'à cette ligne.</summary>
    public bool Haut { get => (bool)GetValue(HautProperty); set => SetValue(HautProperty, value); }
    /// <summary>Le courant continue vers la suivante.</summary>
    public bool Bas { get => (bool)GetValue(BasProperty); set => SetValue(BasProperty, value); }
    public bool Branche { get => (bool)GetValue(BrancheProperty); set => SetValue(BrancheProperty, value); }
    public bool Dernier { get => (bool)GetValue(DernierProperty); set => SetValue(DernierProperty, value); }
    public bool Alimente { get => (bool)GetValue(AlimenteProperty); set => SetValue(AlimenteProperty, value); }

    protected override void OnRender(DrawingContext d)
    {
        double x = 6, m = Math.Round(Math.Min(ActualHeight, 64) / 2), e = 4; Brush on = Alimente ? Teintes.Rouge : Teintes.RougeEteint, off = Teintes.RougeSourd;
        void Vertical(double y0, double y1, bool vif) { for (double y = y0; y < y1; y += 8) { Bloc(d, vif ? on : off, x, y, e, Math.Min(6, y1 - y)); } if (vif && Alimente) Bloc(d, new SolidColorBrush(Color.FromArgb(40, 255, 75, 58)), x - 3, y0, e + 6, y1 - y0); }
        Vertical(0, m, Haut); if (!Dernier) Vertical(m, ActualHeight, Bas);
        for (double i = x + e + 2; i < ActualWidth; i += 8) Bloc(d, Branche ? on : off, i, m - e / 2, Math.Min(6, ActualWidth - i), e);
        Bloc(d, Haut ? on : off, x - 1, m - 3, e + 2, 6);
    }
}

/// <summary>Curseur en force de signal : quinze crans de redstone, comme dans le jeu.</summary>
public sealed class Signal : FrameworkElement
{
    const int Crans = 15;
    public static readonly DependencyProperty CibleProperty = DependencyProperty.Register(nameof(Cible), typeof(Reglage), typeof(Signal), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (o, e) =>
    {
        var s = (Signal)o; if (e.OldValue is Reglage a) a.PropertyChanged -= s.Bouge; if (e.NewValue is Reglage b) b.PropertyChanged += s.Bouge;
    }));
    public static readonly DependencyProperty AlimenteProperty = DependencyProperty.Register(nameof(Alimente), typeof(bool), typeof(Signal), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));
    public Reglage? Cible { get => (Reglage?)GetValue(CibleProperty); set => SetValue(CibleProperty, value); }
    public bool Alimente { get => (bool)GetValue(AlimenteProperty); set => SetValue(AlimenteProperty, value); }
    void Bouge(object? _, System.ComponentModel.PropertyChangedEventArgs e) { if (e.PropertyName is "Part" or "Actif") Dispatcher.BeginInvoke(InvalidateVisual); }
    double Part => Cible?.Part ?? 0; double Repos => Cible?.PartRepos ?? 0;

    public Signal() { SnapsToDevicePixels = true; Focusable = true; FocusVisualStyle = null; Cursor = Cursors.Hand; Height = 22; RenderOptions.SetEdgeMode(this, EdgeMode.Aliased); }
    void Demander(double part) { if (Cible is { } c) c.Valeur = c.Min + part * (c.Max - c.Min); }
    void Avancer(int n) { if (Cible is { } c) c.Valeur += n * c.Pas; }
    void Remettre() { if (Cible is { } c) c.Valeur = c.Repos; }

    static readonly Color Faible = Color.FromRgb(0x8E, 0x24, 0x1C), Fort = Color.FromRgb(0xFF, 0x5A, 0x3C);
    static Color Entre(Color a, Color b, double t) => Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

    protected override void OnRender(DrawingContext d)
    {
        double l = ActualWidth, h = ActualHeight, vide = 3, c = (l - vide * (Crans - 1)) / Crans, y = 4, hc = h - 8; d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, l, h));
        double a = Math.Min(Repos, Part) * l, b = Math.Max(Repos, Part) * l; bool actif = Math.Abs(Part - Repos) > 1e-6;
        for (int i = 0; i < Crans; i++)
        {
            double x = i * (c + vide); d.DrawRectangle(Teintes.Creux, null, new Rect(x, y, c, hc)); d.DrawRectangle(Teintes.RougeSourd, null, new Rect(x, y + hc - 2, c, 2));
            double g = Math.Max(x, a), r = Math.Min(x + c, b); if (!actif || r <= g) continue;
            double force = Repos > 0.02 ? Math.Abs((x + c / 2) / l - Repos) / Math.Max(Repos, 1 - Repos) : (i + 1.0) / Crans; var k = Entre(Faible, Fort, Math.Clamp(force, 0, 1)); if (!Alimente) k = Entre(k, Color.FromRgb(0x30, 0x20, 0x20), .55);
            d.DrawRectangle(new SolidColorBrush(k), null, new Rect(g, y, r - g, hc)); d.DrawRectangle(new SolidColorBrush(Entre(k, Colors.White, .28)), null, new Rect(g, y, r - g, 2));
        }
        if (Repos > 0.02) d.DrawRectangle(Teintes.Eteint, null, new Rect(Repos * l - 1, 0, 2, 3));
        double p = Math.Clamp(Part * l, 3, l - 3); d.DrawRectangle(Teintes.Creux, null, new Rect(p - 5, 0, 10, h)); d.DrawRectangle(actif ? (Alimente ? Teintes.Ambre : Teintes.Cuivre) : Teintes.Doux, null, new Rect(p - 3, 2, 6, h - 4));
        if (IsKeyboardFocused) d.DrawRectangle(null, new Pen(Teintes.Lueur, 1), new Rect(-2, -2, l + 4, h + 4));
    }

    void Vers(MouseEventArgs e) => Demander(Math.Clamp(e.GetPosition(this).X / ActualWidth, 0, 1));
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { Focus(); if (e.ClickCount == 2) { Remettre(); e.Handled = true; return; } CaptureMouse(); Vers(e); e.Handled = true; }
    protected override void OnMouseMove(MouseEventArgs e) { if (IsMouseCaptured) Vers(e); }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { ReleaseMouseCapture(); }
    protected override void OnMouseWheel(MouseWheelEventArgs e) { if (!IsKeyboardFocused) return; Avancer(Math.Sign(e.Delta)); e.Handled = true; }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        int n = e.Key switch { Key.Right or Key.Up => 1, Key.Left or Key.Down => -1, Key.PageUp => 5, Key.PageDown => -5, _ => 0 };
        if (n != 0) { Avancer(n); e.Handled = true; } else if (e.Key is Key.Home or Key.Delete or Key.Back) { Remettre(); e.Handled = true; }
    }
    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) => InvalidateVisual();
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) => InvalidateVisual();
    protected override AutomationPeer OnCreateAutomationPeer() => new Pair(this);
    sealed class Pair(Signal s) : FrameworkElementAutomationPeer(s), System.Windows.Automation.Provider.IRangeValueProvider
    {
        public override object? GetPattern(PatternInterface p) => p == PatternInterface.RangeValue ? this : base.GetPattern(p);
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Slider;
        public bool IsReadOnly => false; public double LargeChange => .1; public double SmallChange => .02; public double Maximum => 1; public double Minimum => 0; public double Value => s.Part; public void SetValue(double v) => s.Demander(v);
    }
}

/// <summary>Range les panneaux en colonnes équilibrées selon la largeur disponible.</summary>
public sealed class Colonnes : Panel
{
    public double LargeurMin { get; set; } = 430; public double Ecart { get; set; } = 16;
    (int N, double L) Calculer(double l) { int n = Math.Clamp((int)((l + Ecart) / (LargeurMin + Ecart)), 1, Math.Max(1, Math.Min(3, InternalChildren.Count))); return (n, (l - Ecart * (n - 1)) / n); }
    protected override Size MeasureOverride(Size s)
    {
        double l = double.IsInfinity(s.Width) ? 900 : s.Width; var (n, c) = Calculer(l); var h = new double[n];
        foreach (UIElement e in InternalChildren) { e.Measure(new Size(c, double.PositiveInfinity)); int k = Array.IndexOf(h, h.Min()); h[k] += e.DesiredSize.Height + Ecart; }
        return new(l, Math.Max(0, h.Max() - Ecart));
    }
    protected override Size ArrangeOverride(Size s)
    {
        var (n, c) = Calculer(s.Width); var h = new double[n];
        foreach (UIElement e in InternalChildren) { int k = Array.IndexOf(h, h.Min()); e.Arrange(new Rect(k * (c + Ecart), h[k], c, e.DesiredSize.Height)); h[k] += e.DesiredSize.Height + Ecart; }
        return s;
    }
}

/// <summary>Vie du personnage en dix cœurs.</summary>
public sealed class Coeurs : Pixels
{
    public static readonly DependencyProperty PartProperty = DependencyProperty.Register(nameof(Part), typeof(double), typeof(Coeurs), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public double Part { get => (double)GetValue(PartProperty); set => SetValue(PartProperty, value); }
    static readonly string[] M = [".kk...kk.", "k11k.k11k", "k1w1k111k", "k1111111k", ".k11112k.", "..k112k..", "...k2k...", "....k...."];
    protected override Size MeasureOverride(Size s) => new(10 * 18, 16);
    protected override void OnRender(DrawingContext d)
    {
        double plein = Part * 10;
        for (int i = 0; i < 10; i++)
        {
            double v = Math.Clamp(plein - i, 0, 1);
            for (int y = 0; y < M.Length; y++) for (int x = 0; x < 9; x++)
                { char c = M[y][x]; if (c == '.') continue; bool on = v >= 0.99 || v > 0.05 && x < 4.5; Bloc(d, c == 'k' ? Brushes.Black : !on ? Teintes.RougeSourd : c == 'w' ? Teintes.Texte : c == '2' ? Fonce : Teintes.Rouge, i * 18 + x * 2, y * 2, 2, 2); }
        }
    }
    static readonly SolidColorBrush Fonce = new(Color.FromRgb(0xB5, 0x26, 0x1C));
}
