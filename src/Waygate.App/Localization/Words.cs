using System.Globalization;
using Waygate.Core.Catalog;
using Waygate.Core.Localization;

namespace Waygate.App.Localization;

public static class Words
{
    private static Wording wording = Wording.For(CultureInfo.CurrentUICulture);

    public static event EventHandler? Changed;

    // The culture of a thread does not last beyond one asynchronous step, so the chosen one is kept here.
    public static CultureInfo Culture { get; private set; } = CultureInfo.CurrentCulture;

    public static string Language => wording.Language;

    public static StringComparer Order { get; private set; } = OrderIn(CultureInfo.CurrentCulture);

    // An empty language follows the computer.
    public static void Use(string language)
    {
        Culture = language.Length == 0 ? CultureInfo.CurrentCulture : CultureInfo.GetCultureInfo(language);
        Order = OrderIn(Culture);
        wording = Wording.For(language.Length == 0 ? CultureInfo.CurrentUICulture : Culture);
        Changed?.Invoke(null, EventArgs.Empty);
    }

    // Players see people and places they have not learned yet under a stand-in name.
    public static string NameOf(CatalogEntry entry) => Known(entry.Name);

    public static string Known(string name) => EntryKind.BuiltIn.FirstOrDefault(k => name == $"Unknown {k}") is { } kind ? Tr($"Unknown: {Tr(kind)}") : name;

    // German writes nouns with a capital letter in the middle of a sentence too.
    public static string Inline(string term) => wording.Language == "de" ? Tr(term) : Culture.TextInfo.ToLower(Tr(term));

    public static string Tr(string text) => wording.Of(text);

    public static string Tr(Phrase phrase) => string.Format(Culture, Tr(phrase.Pattern), [.. phrase.Values]);

    public static string Tr<TValue>(TValue value)
        where TValue : struct, Enum => Tr(value.ToString());

    // For finished English sentences that come from the rules, the table or the disk.
    public static string Read(string sentence) => wording.Read(sentence);

    private static StringComparer OrderIn(CultureInfo culture) => StringComparer.Create(culture, CompareOptions.IgnoreCase | CompareOptions.NumericOrdering);
}
