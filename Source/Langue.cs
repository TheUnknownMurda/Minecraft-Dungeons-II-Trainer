using System.Globalization;
using System.Windows.Markup;

namespace DungeonsTrainer
{
    /// <summary>
    /// Langue de l'interface : celle de Windows, en français ou en anglais (l'anglais sert pour toutes les autres).
    /// Le texte français écrit dans le code sert de clé ; sa traduction est dans Anglais.cs.
    /// </summary>
    public static class Langue
    {
        public static bool Francais { get; private set; }

        static Langue() => Choisir(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);

        /// <summary>Les nombres et les dates suivent la région de Windows, sauf si elle parle une autre langue que l'interface.</summary>
        internal static void Choisir(string code)
        {
            Francais = code == "fr"; var c = CultureInfo.CurrentCulture;
            if (c.TwoLetterISOLanguageName != (Francais ? "fr" : "en")) c = CultureInfo.GetCultureInfo(Francais ? "fr-FR" : "en-US");
            CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = c;
        }

        /// <summary>Traduit un texte.</summary>
        public static string Tr(string francais)
        {
            if (Francais || francais == "") return francais;
            if (Anglais.Textes.TryGetValue(francais, out var anglais)) return anglais;
#if ESSAIS
            lock (Manquants) Manquants.Add(francais);
#endif
            return francais;
        }

        /// <summary>Traduit une phrase à trous : sa clé est le texte avec {0}, {1}… à la place des valeurs.</summary>
        public static string Trf(FormattableString f) => string.Format(CultureInfo.CurrentCulture, Tr(f.Format), f.GetArguments());

#if ESSAIS
        /// <summary>Textes affichés sans traduction depuis le lancement.</summary>
        internal static readonly SortedSet<string> Manquants = new(StringComparer.Ordinal);
#endif
    }
}

namespace DungeonsTrainer.Interface
{
    /// <summary>Texte traduit dans un fichier XAML : {i:Texte 'Lancer le jeu'}.</summary>
    [MarkupExtensionReturnType(typeof(string))]
    public sealed class TexteExtension(string francais) : MarkupExtension
    {
        public override object ProvideValue(IServiceProvider services) => Tr(francais);
    }
}
