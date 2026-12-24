using System.Text.RegularExpressions;
using Waygate.Core.Rules;
using Waygate.PackImport.Markup;
using Waygate.PackImport.Reading;

namespace Waygate.PackImport.Pirate;

internal static partial class PirateSpeciesReader
{
    private static readonly string[] NotFeatures = ["Ability Score Increase", "Size", "Speed", "Subrace"];

    // The pack format has no subspecies, so every subrace becomes a complete species of its own.
    public static IReadOnlyList<Species> Read(MarkdownSection chapter)
    {
        var ids = new UniqueIds();
        return [.. chapter.Children.Where(s => s.Children.Any(IsTraits)).SelectMany(s => Read(s, ids))];
    }

    private static IEnumerable<Species> Read(MarkdownSection race, UniqueIds ids)
    {
        var name = Optional().Replace(race.Title, string.Empty).Trim();
        var traits = race.Children.First(IsTraits);
        var shared = NamedParagraphs.Read(traits.Lines, out _);
        var about = MarkdownSection.Joined([race.Body, .. race.Children.Where(c => c != traits && !IsSubraces(c)).Select(c => $"\n### {c.Title}\n\n{c.FullText}")]);
        var subraces = race.Children.Where(IsSubraces).SelectMany(s => s.Children).ToList();
        var variants = traits.Children.Where(c => c.Level < 6).ToList();
        if (subraces.Count == 0)
        {
            yield return Create(name, about, shared, ids);
        }

        foreach (var subrace in subraces)
        {
            yield return Create(SubraceName(name, subrace.Title), Text(about, subrace), [.. shared, .. NamedParagraphs.Read(subrace.AllLines, out _)], ids);
        }

        foreach (var variant in variants)
        {
            var own = NamedParagraphs.Read(variant.AllLines, out _);
            yield return Create(SubraceName(name, variant.Title), Text(about, variant), [.. shared.Where(t => !Same(t, own, "Ability Score Increase") && !Same(t, own, "Size")), .. own], ids);
        }
    }

    private static Species Create(string name, string text, IReadOnlyList<(string Name, string Text)> traits, UniqueIds ids)
    {
        var (bonuses, free, amount) = Bonuses(traits.Where(t => t.Name.StartsWith("Ability Score", StringComparison.OrdinalIgnoreCase)).Select(t => t.Text));
        var featureIds = new UniqueIds();
        return new Species
        {
            Id = ids.For(name),
            Name = name,
            Text = text,
            Size = Facts.Size(CountsAs().Match(traits.LastOrDefault(t => t.Name == "Size").Text ?? string.Empty).Value),
            Speed = Facts.FirstNumber(traits.LastOrDefault(t => t.Name == "Speed").Text ?? string.Empty, 30),
            AbilityBonuses = bonuses,
            FreeBonusCount = free,
            FreeBonusAmount = amount,
            Features =
            [
                .. traits.Where(t => !NotFeatures.Contains(t.Name) || (t.Name == "Speed" && t.Text.Contains(',', StringComparison.Ordinal)))
                    .Select(t => FeatureActions.WithAction(new RuleFeature { Id = featureIds.For(t.Name), Name = t.Name, Text = t.Text }, [])),
            ],
        };
    }

    private static (Dictionary<Ability, int> Bonuses, int Free, int Amount) Bonuses(IEnumerable<string> texts)
    {
        var bonuses = new Dictionary<Ability, int>();
        var (free, amount) = (0, 1);
        foreach (var clause in texts.SelectMany(t => Clause().Split(t)))
        {
            var number = Facts.FirstNumber(Amount().Match(clause).Value);
            if (number == 0)
            {
                continue;
            }

            if (clause.Contains("choice", StringComparison.OrdinalIgnoreCase) || clause.Contains(" or ", StringComparison.OrdinalIgnoreCase))
            {
                (free, amount) = (clause.Contains("two", StringComparison.OrdinalIgnoreCase) ? 2 : 1, number);
                continue;
            }

            var named = Abilities.In(clause);
            foreach (var ability in named.Count > 0 ? named : Enum.GetValues<Ability>())
            {
                bonuses[ability] = bonuses.GetValueOrDefault(ability) + (clause.Contains("decrease", StringComparison.OrdinalIgnoreCase) ? -number : number);
            }
        }

        return (bonuses, free, amount);
    }

    private static string SubraceName(string race, string title)
    {
        var own = TraitsWord().Replace(title, string.Empty).Trim();
        return race switch
        {
            "Sky Islander" => $"{own.TrimEnd('s')} ({race})",
            "Yokai Tribesman" => own,
            _ when own.StartsWith(race, StringComparison.OrdinalIgnoreCase) => own,
            _ => $"{own} ({race})",
        };
    }

    private static string Text(string about, MarkdownSection variant)
    {
        NamedParagraphs.Read(variant.Lines, out var intro);
        return $"{intro}\n\n{about}".Trim();
    }

    private static bool Same((string Name, string Text) trait, IEnumerable<(string Name, string Text)> own, string name) => trait.Name == name && own.Any(o => o.Name == name);

    private static bool IsTraits(MarkdownSection section) => section.Title.EndsWith("Traits", StringComparison.OrdinalIgnoreCase);

    private static bool IsSubraces(MarkdownSection section) => section.Title.EndsWith("Subraces", StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"\s*\[Optional\]", RegexOptions.IgnoreCase)]
    private static partial Regex Optional();

    [GeneratedRegex(@"\s*\bTraits$", RegexOptions.IgnoreCase)]
    private static partial Regex TraitsWord();

    [GeneratedRegex(@"size (?:is|will count as|counts as)\s+\w+", RegexOptions.IgnoreCase)]
    private static partial Regex CountsAs();

    [GeneratedRegex(@"by (?:\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex Amount();

    [GeneratedRegex(@"\.\s+|,\s+and\s+(?=your|one)|(?<=by \d),\s*(?:and\s+)?", RegexOptions.IgnoreCase)]
    private static partial Regex Clause();
}
