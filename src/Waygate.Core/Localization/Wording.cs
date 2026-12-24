using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Waygate.Core.Localization;

public sealed partial class Wording
{
    public const string English = "en";

    private const int MostKept = 4000;

    private static readonly ConcurrentDictionary<string, Wording> Loaded = new(StringComparer.Ordinal);

    private readonly WordingFile file;
    private readonly List<SentencePattern> patterns;
    private readonly ConcurrentDictionary<string, string> answers = new(StringComparer.Ordinal);

    private Wording(string language, WordingFile file)
    {
        this.Language = language;
        this.file = file;
        this.patterns = [.. file.Sentences.Where(s => s.Key.Contains('{', StringComparison.Ordinal)).Select(s => new SentencePattern(s.Key, s.Value)).OrderByDescending(p => p.Weight)];
    }

    public static IReadOnlyList<string> Languages { get; } = [English, "de", "fr", "it"];

    public string Language { get; }

    public IReadOnlyDictionary<string, string> Texts => this.file.Texts;

    public IReadOnlyDictionary<string, string> Sentences => this.file.Sentences;

    // Switzerland writes ss where Germany writes ß.
    public static Wording For(CultureInfo culture)
    {
        var language = Languages.Contains(culture.TwoLetterISOLanguageName) ? culture.TwoLetterISOLanguageName : English;
        return Loaded.GetOrAdd(language == "de" && culture.Name.EndsWith("-CH", StringComparison.Ordinal) ? "de-CH" : language, Load);
    }

    public string Of(string text) => this.file.Texts.GetValueOrDefault(text, text);

    // Log lines, questions and refusals arrive as finished English sentences from the Dungeon Master's Waygate.
    public string Read(string sentence)
    {
        if (this.Language == English || sentence.Length == 0)
        {
            return sentence;
        }

        if (this.answers.Count > MostKept)
        {
            this.answers.Clear();
        }

        return this.answers.GetOrAdd(sentence, s => this.Translate(s, 0));
    }

    private static Wording Load(string name)
    {
        var language = name[..2];
        if (language == English)
        {
            return new Wording(English, new WordingFile());
        }

        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"Waygate.Core.Localization.{language}.json")!;
        var file = JsonSerializer.Deserialize<WordingFile>(stream, JsonSerializerOptions.Web)!;
        return new Wording(language, name == "de-CH" ? new WordingFile { Texts = Swiss(file.Texts), Sentences = Swiss(file.Sentences) } : file);
    }

    private static Dictionary<string, string> Swiss(IReadOnlyDictionary<string, string> words) => words.ToDictionary(w => w.Key, w => w.Value.Replace("ß", "ss", StringComparison.Ordinal), StringComparer.Ordinal);

    [GeneratedRegex(@"^(\d+) (\D.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Quantity();

    private string Translate(string text, int depth)
    {
        if (this.file.Sentences.TryGetValue(text, out var known))
        {
            return known;
        }

        foreach (var pattern in this.patterns)
        {
            if (pattern.Match(text) is { } values)
            {
                return string.Format(CultureInfo.InvariantCulture, pattern.Translation, [.. values.Select(v => this.Value(v, depth + 1))]);
            }
        }

        return text;
    }

    private string Value(string text, int depth)
    {
        if (this.file.Sentences.TryGetValue(text, out var known))
        {
            return known;
        }

        if (Quantity().Match(text) is { Success: true } counted)
        {
            var (amount, unit) = (counted.Groups[1].Value, counted.Groups[2].Value);
            if (this.file.Sentences.TryGetValue($"{{0}} {unit}", out var phrase))
            {
                return string.Format(CultureInfo.InvariantCulture, phrase, amount);
            }

            if (this.file.Sentences.TryGetValue(unit, out var word))
            {
                return $"{amount} {word}";
            }
        }

        foreach (var (separator, translated) in new[] { (" and ", this.file.Sentences.GetValueOrDefault(" and ", " and ")), (", ", ", ") })
        {
            if (text.Contains(separator, StringComparison.Ordinal))
            {
                return string.Join(translated, text.Split(separator).Select(p => this.Value(p, depth)));
            }
        }

        return depth < 2 ? this.Translate(text, depth) : text;
    }
}
