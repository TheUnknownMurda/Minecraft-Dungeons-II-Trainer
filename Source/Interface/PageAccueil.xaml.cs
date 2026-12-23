using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace DungeonsTrainer.Interface;

public partial class PageAccueil : ScrollViewer
{
    public PageAccueil()
    {
        InitializeComponent(); var e = EtatApp.Instance;
        void Compter() => Rien.Visibility = e.ModsActifs.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        e.ModsActifs.CollectionChanged += (_, _) => Compter(); Compter(); IsVisibleChanged += (_, _) => Ecrire(); Ecrire();
    }

    void Ecrire()
    {
        var p = EtatApp.Instance.Preferences; Clavier.Inlines.Clear(); string[] touches = [p.Touches[0], p.Touches[8], p.ToucheFenetre, p.ToucheStop];
        foreach (string m in Regex.Split(Tr("{0} à {1} basculent la barre rapide du bas. {2} montre ou cache le trainer. {3} éteint tout."), @"(\{\d\})"))
            Clavier.Inlines.Add(m is ['{', var c, '}'] ? new Run(LigneTouche.Lisible(touches[c - '0'])) { FontWeight = FontWeights.Bold, Foreground = Teintes.Ambre } : new Run(m));
    }
}
