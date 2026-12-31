using System.Globalization;
using System.Windows.Markup;
using PcCleaner.Core.Storage;

namespace PcCleaner;

/// <summary>
/// Språket i programmet: svenska eller engelska. Varje text skrivs på båda språken på samma ställe:
/// <c>L.T("Minne", "Memory")</c> i koden och <c>{l:T 'Minne', 'Memory'}</c> i XAML.
/// Språket läses in vid start, så programmet startar om när det byts under "Inställningar → Språk".
/// Använd aldrig en text från L.T för att avgöra något i koden – den ser olika ut på olika språk.
/// </summary>
public static class L
{
    public const string Swedish = "sv";
    public const string English = "en";

    /// <summary>"sv" eller "en". Samma under hela körningen.</summary>
    public static string Language { get; } = Choose(AppSettings.Current.Language);

    public static bool IsEnglish => Language == English;

    /// <summary>Kultur för tal: decimalkomma på svenska, decimalpunkt på engelska.</summary>
    public static CultureInfo Culture { get; } = CultureInfo.GetCultureInfo(IsEnglish ? "en-GB" : "sv-SE");

    public static string T(string sv, string en) => IsEnglish ? en : sv;

    /// <summary>
    /// Inget valt: svenska om Windows visas på svenska eller har svenska regionsinställningar, annars engelska.
    /// </summary>
    private static string Choose(string saved)
    {
        if (saved is Swedish or English) return saved;
        return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == Swedish
               || CultureInfo.CurrentCulture.TwoLetterISOLanguageName == Swedish
            ? Swedish
            : English;
    }
}

/// <summary>Text på det valda språket i XAML: <c>Text="{l:T 'Minne', 'Memory'}"</c>. En apostrof i texten skrivs \'.</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class TExtension(string sv, string en) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider serviceProvider) => L.T(sv, en);
}
