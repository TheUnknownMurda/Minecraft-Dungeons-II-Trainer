using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using DungeonsTrainer.Mods;

namespace DungeonsTrainer.Interface;

public partial class Styles : ResourceDictionary
{
    public Styles() => InitializeComponent();

    static Compteur? Cible(object s) => (s as FrameworkElement)?.Tag as Compteur ?? Remonter(s as DependencyObject);
    static Compteur? Remonter(DependencyObject? o) { while (o != null) { if (o is FrameworkElement { DataContext: Compteur c }) return c; o = System.Windows.Media.VisualTreeHelper.GetParent(o); } return null; }

    void Ajouter(object s, RoutedEventArgs e) { if (Cible(s) is { } c && s is FrameworkElement { DataContext: int n } && EtatApp.Instance.Pret(c)) c.Fixer(Math.Max(0, c.Actuel) + n); }
    void Fixer(object s, RoutedEventArgs e) => Valider(Cible(s));
    void ToucheSaisie(object s, KeyEventArgs e) { if (e.Key == Key.Enter) { Valider(Cible(s)); e.Handled = true; } }
    static void Valider(Compteur? c)
    {
        if (c == null || !EtatApp.Instance.Pret(c)) return;
        string t = string.Concat(c.Saisie.Where(x => !char.IsWhiteSpace(x)));
        if (!int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out int v)) { EtatApp.Instance.Dire(c.Nom, Trf($"Écris un nombre entre 0 et {c.Max:N0}."), false); return; }
        c.Fixer(v); c.Saisie = "";
    }
}

public sealed class SiFaux : IValueConverter
{
    public object Convert(object v, Type t, object p, CultureInfo c) => v is true ? Visibility.Collapsed : Visibility.Visible;
    public object ConvertBack(object v, Type t, object p, CultureInfo c) => throw new NotSupportedException();
}
public sealed class SiTexte : IValueConverter
{
    public object Convert(object? v, Type t, object p, CultureInfo c) => string.IsNullOrEmpty(v as string) ? Visibility.Collapsed : Visibility.Visible;
    public object ConvertBack(object v, Type t, object p, CultureInfo c) => throw new NotSupportedException();
}
public sealed class Inverse : IValueConverter
{
    public object Convert(object v, Type t, object p, CultureInfo c) => v is not true;
    public object ConvertBack(object v, Type t, object p, CultureInfo c) => throw new NotSupportedException();
}
