using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using DungeonsTrainer.Mods;

namespace DungeonsTrainer.Interface;

/// <summary>Cadre aux coins entaillés, comme un bloc : bord, fond et relief.</summary>
public sealed class Cadre : Decorator
{
    static DependencyProperty Dp<T>(string n, T v) => DependencyProperty.Register(n, typeof(T), typeof(Cadre), new FrameworkPropertyMetadata(v, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty FondProperty = Dp<Brush?>("Fond", null), BordProperty = Dp<Brush?>("Bord", null), MotifProperty = Dp<Brush?>("Motif", null), CoinProperty = Dp("Coin", 4.0), TraitProperty = Dp("Trait", 1.0), ReliefProperty = Dp("Relief", 0.0);
    public static readonly DependencyProperty MargeProperty = DependencyProperty.Register("Marge", typeof(Thickness), typeof(Cadre), new FrameworkPropertyMetadata(new Thickness(), FrameworkPropertyMetadataOptions.AffectsMeasure));
    public Brush? Fond { get => (Brush?)GetValue(FondProperty); set => SetValue(FondProperty, value); }
    public Brush? Bord { get => (Brush?)GetValue(BordProperty); set => SetValue(BordProperty, value); }
    public Brush? Motif { get => (Brush?)GetValue(MotifProperty); set => SetValue(MotifProperty, value); }
    public double Coin { get => (double)GetValue(CoinProperty); set => SetValue(CoinProperty, value); }
    public double Trait { get => (double)GetValue(TraitProperty); set => SetValue(TraitProperty, value); }
    /// <summary>Force du relief : positif en saillie, négatif enfoncé.</summary>
    public double Relief { get => (double)GetValue(ReliefProperty); set => SetValue(ReliefProperty, value); }
    public Thickness Marge { get => (Thickness)GetValue(MargeProperty); set => SetValue(MargeProperty, value); }

    public Cadre() { SnapsToDevicePixels = true; RenderOptions.SetEdgeMode(this, EdgeMode.Aliased); }

    static StreamGeometry Forme(double l, double h, double m, double c)
    {
        var g = new StreamGeometry(); double x0 = m, y0 = m, x1 = l - m, y1 = h - m;
        using (var d = g.Open())
        {
            d.BeginFigure(new(x0 + c, y0), true, true);
            d.PolyLineTo([new(x1 - c, y0), new(x1 - c, y0 + c), new(x1, y0 + c), new(x1, y1 - c), new(x1 - c, y1 - c), new(x1 - c, y1), new(x0 + c, y1), new(x0 + c, y1 - c), new(x0, y1 - c), new(x0, y0 + c), new(x0 + c, y0 + c)], false, false);
        }
        g.Freeze(); return g;
    }

    protected override Size MeasureOverride(Size s)
    {
        var m = Marge; double mx = m.Left + m.Right, my = m.Top + m.Bottom; if (Child == null) return new(mx, my);
        Child.Measure(new(Math.Max(0, s.Width - mx), Math.Max(0, s.Height - my))); return new(Child.DesiredSize.Width + mx, Child.DesiredSize.Height + my);
    }
    protected override Size ArrangeOverride(Size s)
    {
        var m = Marge; Child?.Arrange(new(m.Left, m.Top, Math.Max(0, s.Width - m.Left - m.Right), Math.Max(0, s.Height - m.Top - m.Bottom))); return s;
    }
    protected override void OnRender(DrawingContext d)
    {
        double l = ActualWidth, h = ActualHeight, c = Coin, t = Bord == null ? 0 : Trait; if (l < 2 * c + 2 || h < 2 * c + 2) return;
        if (Bord != null) d.DrawGeometry(Bord, null, Forme(l, h, 0, c));
        var f = Forme(l, h, t, c); if (Fond != null) d.DrawGeometry(Fond, null, f); if (Motif != null) d.DrawGeometry(Motif, null, f);
        if (Relief == 0) return;
        byte a = (byte)Math.Min(255, Math.Abs(Relief) * 255); Brush haut = new SolidColorBrush(Relief > 0 ? Color.FromArgb(a, 255, 255, 255) : Color.FromArgb(a, 0, 0, 0)), bas = new SolidColorBrush(Relief > 0 ? Color.FromArgb((byte)Math.Min(255, a * 2), 0, 0, 0) : Color.FromArgb((byte)(a / 3), 255, 255, 255));
        d.DrawRectangle(haut, null, new Rect(t + c, t, l - 2 * (t + c), 2)); d.DrawRectangle(bas, null, new Rect(t + c, h - t - 3, l - 2 * (t + c), 3));
    }
}

/// <summary>Bloc titré qui regroupe des lignes.</summary>
public class Panneau : HeaderedContentControl
{
    public static readonly DependencyProperty NoteProperty = DependencyProperty.Register(nameof(Note), typeof(string), typeof(Panneau), new PropertyMetadata(""));
    public static readonly DependencyProperty OutilsProperty = DependencyProperty.Register(nameof(Outils), typeof(object), typeof(Panneau));
    public string Note { get => (string)GetValue(NoteProperty); set => SetValue(NoteProperty, value); }
    public object? Outils { get => GetValue(OutilsProperty); set => SetValue(OutilsProperty, value); }
}

/// <summary>Bandeau d'un endroit où tout demande d'être l'hôte, visible tant que la partie est hébergée ailleurs.</summary>
public sealed class Reserve : Decorator
{
    public Reserve()
    {
        var p = new DockPanel(); p.Children.Add(new Icone { Nom = "cadenas", Width = 24, Height = 24, Margin = new Thickness(0, 0, 11, 0) });
        p.Children.Add(new TextBlock { Text = Tr("Bloqué en ligne. Avec un héros hors ligne, tu es l'hôte et tout marche."), Foreground = Teintes.Texte, FontSize = 13.5, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
        Child = new Cadre { Fond = Teintes.Creux, Bord = Teintes.Cuivre, Coin = 3, Marge = new Thickness(12, 7, 12, 8), Child = p };
        SetBinding(VisibilityProperty, new System.Windows.Data.Binding(nameof(EtatApp.Distante)) { Source = EtatApp.Instance, Converter = new BooleanToVisibilityConverter() });
    }
}

/// <summary>Ligne d'un mod. Un clic n'importe où sur un interrupteur le bascule ; sur un mod verrouillé, il explique pourquoi.</summary>
public sealed class LigneMod : ContentControl
{
    public static readonly DependencyProperty DroiteProperty = DependencyProperty.Register(nameof(Droite), typeof(object), typeof(LigneMod));
    public object? Droite { get => GetValue(DroiteProperty); set => SetValue(DroiteProperty, value); }
    bool _presse;
    public LigneMod() { Focusable = false; }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { base.OnMouseLeftButtonDown(e); _presse = !e.Handled; }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { base.OnMouseLeftButtonUp(e); if (_presse && !e.Handled && DataContext is Interrupteur or Mod { Verrouille: true }) Commandes.Basculer.Execute(DataContext); _presse = false; }
}

/// <summary>Levier « tout éteindre » : levé tant qu'un mod est actif.</summary>
public sealed class Levier : ButtonBase
{
    public static readonly DependencyProperty LeveProperty = DependencyProperty.Register(nameof(Leve), typeof(bool), typeof(Levier), new FrameworkPropertyMetadata(false, (o, e) => ((Levier)o).BeginAnimation(AngleProperty, new DoubleAnimation((bool)e.NewValue ? 34 : -34, TimeSpan.FromMilliseconds(170)) { EasingFunction = new BackEase { Amplitude = .5, EasingMode = EasingMode.EaseOut } })));
    static readonly DependencyProperty AngleProperty = DependencyProperty.Register("Angle", typeof(double), typeof(Levier), new FrameworkPropertyMetadata(-34.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public bool Leve { get => (bool)GetValue(LeveProperty); set => SetValue(LeveProperty, value); }
    public Levier() { Cursor = Cursors.Hand; Template = null; FocusVisualStyle = null; }
    protected override Size MeasureOverride(Size s) => new(44, 44);
    static readonly SolidColorBrush Bois = new(Color.FromRgb(0x9A, 0x6A, 0x3E)), BoisSombre = new(Color.FromRgb(0x5E, 0x3C, 0x20)), Pierre = new(Color.FromRgb(0x7B, 0x82, 0x8E)), PierreClaire = new(Color.FromRgb(0x9A, 0xA2, 0xAE)), PierreSombre = new(Color.FromRgb(0x4B, 0x51, 0x5C));
    protected override void OnRender(DrawingContext d)
    {
        d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight)); double a = (double)GetValue(AngleProperty);
        d.PushTransform(new RotateTransform(a, 22, 33));
        d.DrawRectangle(Brushes.Black, null, new Rect(17.5, 4, 9, 30)); d.DrawRectangle(Bois, null, new Rect(19, 5.5, 3, 27)); d.DrawRectangle(BoisSombre, null, new Rect(22, 5.5, 3, 27));
        if (Leve) { d.DrawRectangle(Teintes.Rouge, null, new Rect(19, 5.5, 6, 6)); d.DrawRectangle(Teintes.Lueur, null, new Rect(19, 5.5, 3, 2.5)); }
        d.Pop();
        d.DrawRectangle(Brushes.Black, null, new Rect(6, 29, 32, 12)); d.DrawRectangle(Pierre, null, new Rect(7.5, 30.5, 29, 9)); d.DrawRectangle(PierreClaire, null, new Rect(7.5, 30.5, 29, 2.5)); d.DrawRectangle(PierreSombre, null, new Rect(7.5, 37, 29, 2.5));
        if (IsKeyboardFocused) d.DrawRectangle(null, new Pen(Teintes.Lueur, 1.5), new Rect(1, 1, 42, 42));
    }
}
