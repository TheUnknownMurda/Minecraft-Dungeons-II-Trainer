using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using DungeonsTrainer.Mods;
using DungeonsTrainer.Moteur;

namespace DungeonsTrainer.Interface;

/// <summary>Fenêtre transparente posée sur le jeu, sans jamais prendre la souris ni le clavier.</summary>
public abstract class Fantome : Window
{
    protected Fantome()
    {
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false; Topmost = true; IsHitTestVisible = false; Focusable = false; ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.Manual; Left = -3000; Top = 0; FontFamily = (FontFamily)Application.Current.FindResource("Corps"); UseLayoutRounding = true;
        SourceInitialized += (_, _) => { var h = new WindowInteropHelper(this).Handle; const int style = -20; Natif.SetWindowLongPtr(h, style, Natif.GetWindowLongPtr(h, style) | 0x20 | 0x80 | 0x08000000); };
    }

    /// <summary>Se place sur le jeu : x et y partent du bord gauche ou haut s'ils sont positifs, du bord opposé sinon.</summary>
    protected void Placer(double x, double y)
    {
        if (!Natif.GetWindowRect(EtatApp.Instance.Machine.FenetreDuJeu, out var r)) return;
        double e = VisualTreeHelper.GetDpi(this).DpiScaleX; int l = (int)(Width * e), h = (int)(Height * e);
        Natif.SetWindowPos(new WindowInteropHelper(this).Handle, -1, x >= 0 ? r.G + (int)(x * e) : r.D - l + (int)(x * e), y >= 0 ? r.H + (int)(y * e) : r.B - h + (int)(y * e), l, h, 0x10);
    }
}

/// <summary>Radar : ce qui entoure le joueur, dans le sens de l'écran.</summary>
public sealed class Radar : Fantome
{
    readonly DispatcherTimer _t; readonly Ecran _e = new();
    public Radar()
    {
        Width = Height = 208; Content = _e; Title = Tr("Radar du trainer"); var app = EtatApp.Instance; int tour = 0;
        _t = new DispatcherTimer(TimeSpan.FromMilliseconds(90), DispatcherPriority.Background, (_, _) =>
        {
            bool voulu = app.Liste.RadarAllume && app.Etat == Etat.EnJeu && app.Machine.JeuDevant;
            if (!voulu) { if (IsVisible) Hide(); return; }
            if (!IsVisible) { Show(); tour = 0; } if (tour++ % 12 == 0) Placer(26, -26);
            _e.Montrer(app.Liste.Echos);
        }, Dispatcher); _t.Start(); Closed += (_, _) => _t.Stop();
    }

    public sealed class Ecran : Pixels
    {
        Echo[] _echos = [];
        public void Montrer(Echo[] e) { if (ReferenceEquals(e, _echos)) return; _echos = e; InvalidateVisual(); }
        static readonly SolidColorBrush Fond = new(Color.FromArgb(0xD2, 0x10, 0x12, 0x16)), Grille = new(Color.FromArgb(0x55, 0x62, 0xB8, 0xA0)), Bord = new(Color.FromArgb(0xE0, 0xA9, 0x67, 0x4A));
        const int N = 52;
        protected override void OnRender(DrawingContext d)
        {
            double p = ActualWidth / N;                                         // un « pixel » du radar
            for (int y = 0; y < N; y++)
            {
                double v = y + .5 - N / 2.0; int demi = (int)Math.Sqrt(Math.Max(0, N * N / 4.0 - v * v)); if (demi == 0) continue;
                int dedans = (int)Math.Sqrt(Math.Max(0, (N / 2.0 - 2) * (N / 2.0 - 2) - v * v)), bord = demi - dedans;
                Bloc(d, Bord, (N / 2 - demi) * p, y * p, bord * p, p); Bloc(d, Bord, (N / 2 + dedans) * p, y * p, bord * p, p); if (dedans > 0) Bloc(d, Fond, (N / 2 - dedans) * p, y * p, 2 * dedans * p, p);
            }
            for (int i = 4; i < N - 4; i += 3) { Bloc(d, Grille, (N / 2) * p, i * p, p, p); Bloc(d, Grille, i * p, (N / 2) * p, p, p); }
            for (int k = 0; k < 72; k++) { double a = k * Math.Tau / 72; Bloc(d, Grille, Math.Floor(N / 2 + Math.Cos(a) * N / 4) * p, Math.Floor(N / 2 + Math.Sin(a) * N / 4) * p, p, p); }
            foreach (var e in _echos.OrderBy(e => e.Genre))
            {
                double x = Math.Floor(N / 2 + e.X * (N / 2 - 4)), y = Math.Floor(N / 2 + e.Y * (N / 2 - 4)); var b = e.Genre switch { GenreEcho.Ennemi => Teintes.Rouge, GenreEcho.Coffre => Teintes.Ambre, _ => Teintes.Patine };
                Bloc(d, Brushes.Black, (x - 1) * p, (y - 1) * p, 4 * p, 4 * p); Bloc(d, b, x * p, y * p, 2 * p, 2 * p);
            }
            Bloc(d, Brushes.Black, (N / 2 - 2) * p, (N / 2 - 2) * p, 5 * p, 5 * p); Bloc(d, Teintes.Texte, (N / 2 - 1) * p, (N / 2 - 1) * p, 3 * p, 3 * p);
        }
    }
}

/// <summary>Messages affichés par-dessus le jeu.</summary>
public sealed class Surimpression : Fantome
{
    readonly StackPanel _pile = new() { VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left };

    public Surimpression()
    {
        Width = 420; Height = 260; Content = _pile; Title = Tr("Messages du trainer");
    }

    /// <summary>Bandeau d'un message.</summary>
    public static FrameworkElement Creer(string titre, string detail, bool bon)
    {
        var t = new StackPanel { Margin = new Thickness(12, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
        t.Children.Add(new TextBlock { Text = titre, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Teintes.Texte }); t.Children.Add(new TextBlock { Text = detail, FontSize = 12.5, Foreground = bon ? Teintes.Lueur : Teintes.Doux, TextWrapping = TextWrapping.Wrap, MaxWidth = 300 });
        var l = new StackPanel { Orientation = Orientation.Horizontal }; l.Children.Add(new Lampe { Width = 32, Height = 32, Allumee = bon, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center }); l.Children.Add(t);
        return new Cadre { Fond = new SolidColorBrush(Color.FromArgb(0xF2, 0x15, 0x17, 0x1C)), Bord = bon ? Teintes.Cuivre : Teintes.Trait, Trait = 2, Coin = 4, Marge = new Thickness(11, 8, 14, 9), Child = l };
    }

    public void Montrer(string titre, string detail, bool bon)
    {
        var m = EtatApp.Instance.Machine; if (!EtatApp.Instance.Preferences.Messages || !m.JeuDevant) return;
        if (!IsVisible) Show();
        Placer(26, 26);                                                         // le seul coin que le jeu laisse libre, avec celui du radar
        var b = Creer(titre, detail, bon); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 0, 0, 8); _pile.Children.Insert(0, b); while (_pile.Children.Count > 3) _pile.Children.RemoveAt(3);
        b.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(120)));
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(bon ? 2 : 3.5) };
        t.Tick += (_, _) => { t.Stop(); var f = new DoubleAnimation(0, TimeSpan.FromMilliseconds(250)); f.Completed += (_, _) => { _pile.Children.Remove(b); if (_pile.Children.Count == 0) Hide(); }; b.BeginAnimation(OpacityProperty, f); }; t.Start();
    }
}
