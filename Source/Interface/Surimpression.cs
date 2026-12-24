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
    Size _taille; double _grandeur = 1;
    /// <summary>Se centre sur le jeu, là où est le personnage, et grandit avec l'image comme le font les textes du jeu.</summary>
    protected void Centrer()
    {
        if (!Natif.GetWindowRect(EtatApp.Instance.Machine.FenetreDuJeu, out var r)) return; if (_taille.IsEmpty || _taille.Width == 0) _taille = new(Width, Height);
        double e = VisualTreeHelper.GetDpi(this).DpiScaleX, g = Math.Round(Math.Clamp((r.B - r.H) / e / 900, 1, 2.4), 2); if (g != _grandeur && Content is FrameworkElement c) { _grandeur = g; c.LayoutTransform = new ScaleTransform(g, g); }
        int l = (int)(_taille.Width * e * g), h = (int)(_taille.Height * e * g); Natif.SetWindowPos(new WindowInteropHelper(this).Handle, -1, (r.G + r.D - l) / 2, (r.H + r.B - h) / 2, l, h, 0x10);
    }
}

/// <summary>Flèche autour du personnage : elle mène à l'endroit choisi sur la carte.</summary>
public sealed class Boussole : Fantome
{
    readonly DispatcherTimer _t; readonly Aiguille _a = new(); int _tour; string _mention = ""; long _depuis;
    public Boussole()
    {
        Width = 720; Height = 420; Content = _a; Title = Tr("Guide du trainer"); var app = EtatApp.Instance; _t = new DispatcherTimer(DispatcherPriority.Render, Dispatcher) { Interval = TimeSpan.FromMilliseconds(30) }; _t.Tick += (_, _) => Battre(app);
        app.Guide.PropertyChanged += Suivre; Closed += (_, _) => { _t.Stop(); app.Guide.PropertyChanged -= Suivre; }; void Suivre(object? s, System.ComponentModel.PropertyChangedEventArgs e) { _mention = ""; _t.IsEnabled = app.Guide.Actif; if (!app.Guide.Actif && IsVisible) Hide(); }
    }

    void Battre(EtatApp app)
    {
        if (app is not { Etat: Etat.EnJeu, Machine: { JeuDevant: true, Pose: { } p }, Guide: { Vers: { } but } g }) { if (IsVisible) Hide(); return; }
        var (point, mention) = g.Etape(Atlas.Instance.Plan, Atlas.Instance.Situation); double x = 0, y = 0, n = -1;
        if (point is { } v)
        {
            x = v.X - p.Position.X; y = v.Y - p.Position.Y; n = Math.Sqrt(x * x + y * y) / 100;
            if (n < 7 && mention == "") { g.Arreter(); app.Dire(but.Titre, Tr("Tu y es.")); return; }
        }
        long t = Environment.TickCount64; if (mention != _mention) { _mention = mention; _depuis = t; } if (point == null && t - _depuis > 7000) { if (IsVisible) Hide(); return; } // rien à pointer : le dire une fois suffit
        if (!IsVisible) { Show(); _tour = 0; } if (_tour++ % 30 == 0) Centrer();
        double a = Math.Atan2(y, x) - p.Camera * Math.PI / 180, pente = Math.Clamp(Math.Sin(p.Plongee * Math.PI / 180), .45, 1); _a.Montrer(point == null ? null : new Vector(Math.Sin(a), -Math.Cos(a) * pente), but.Titre, mention != "" ? n < 0 ? mention : Trf($"{mention} · {n:N0} blocs") : Trf($"{n:N0} blocs"));
    }

    /// <summary>La flèche et ce vers quoi elle pointe.</summary>
    public sealed class Aiguille : FrameworkElement
    {
        const double Rayon = 118; Vector? _vers; string _titre = "", _detail = ""; static readonly Typeface Gras = new(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        static readonly Geometry Forme = Geometry.Parse("M 0,-19 L 17,13 L 0,5 L -17,13 Z"), Clair = Geometry.Parse("M 0,-11 L 0,1 L -9,6.5 Z"); static readonly Pen Bord = new(new SolidColorBrush(Color.FromRgb(0x0E, 0x10, 0x14)), 4) { LineJoin = PenLineJoin.Round }; static readonly SolidColorBrush Plaque = new(Color.FromArgb(0xC8, 0x10, 0x12, 0x16));
        public void Montrer(Vector? vers, string titre, string detail) { if (_vers == vers && _titre == titre && _detail == detail) return; (_vers, _titre, _detail) = (vers, titre, detail); InvalidateVisual(); }

        protected override void OnRender(DrawingContext d)
        {
            double cx = ActualWidth / 2, cy = ActualHeight / 2, e = VisualTreeHelper.GetDpi(this).PixelsPerDip; FormattedText T(string s, double taille, Brush b) => new(s, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Gras, taille, b, e) { MaxTextWidth = 230, MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
            var a = T(_titre, 14.5, Teintes.Texte); var b = T(_detail, 13, Teintes.Lueur); double l = Math.Ceiling(Math.Max(a.Width, b.Width)) + 20, h = 44; var u = _vers ?? new Vector(0, 1.1); var pointe = new Point(cx + u.X * Rayon, cy + u.Y * Rayon); var sens = u; if (sens.Length > 0) sens.Normalize();
            var c = _vers == null ? pointe : pointe + sens * 33; double x = Math.Round(c.X + sens.X * l / 2 - l / 2), y = Math.Round(c.Y + sens.Y * h / 2 - h / 2); d.DrawRectangle(Plaque, null, new Rect(x, y, l, h)); d.DrawText(a, new Point(x + (l - a.Width) / 2, y + 3)); d.DrawText(b, new Point(x + (l - b.Width) / 2, y + 23));
            if (_vers == null) return; d.PushTransform(new TranslateTransform(pointe.X, pointe.Y)); d.PushTransform(new RotateTransform(Math.Atan2(sens.X, -sens.Y) * 180 / Math.PI)); d.DrawGeometry(Teintes.Ambre, Bord, Forme); d.DrawGeometry(Teintes.Lueur, null, Clair); d.Pop(); d.Pop();
        }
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
