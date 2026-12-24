using System.Globalization;
using System.Text.RegularExpressions;
using Waygate.Core.Rules;
using Waygate.PackImport.Markup;

namespace Waygate.PackImport.Reading;

internal static partial class Improvements
{
    public const string Name = "Ability Score Improvement";

    private const string DefaultText = "Raise one ability score by 2 or two ability scores by 1, up to 20. With the Dungeon Master's approval you can take a feat instead.";

    public static IEnumerable<RuleFeature> At(ClassTable table, UniqueIds ids, string? text = null) => table.Features()
        .Where(f => f.Name.Contains(Name, StringComparison.OrdinalIgnoreCase))
        .Select(f => new RuleFeature { Id = ids.For(Name), Name = Name, Level = f.Level, Text = text is { Length: > 0 } ? text : DefaultText });

    // The table names a feature again where it grows; without an entry the level would look empty.
    public static IEnumerable<RuleFeature> Later(ClassTable table, IReadOnlyList<RuleFeature> features, UniqueIds ids)
    {
        foreach (var (level, name) in table.Features().Where(f => !f.Name.Contains(Name, StringComparison.OrdinalIgnoreCase) && !SubclassStep().IsMatch(f.Name)))
        {
            var related = features.Where(f => FeatureLevels.AreSame(Growth().Replace(name, string.Empty), f.Name)).ToList();
            if (related.Count > 0 && related.TrueForAll(f => f.Level < level))
            {
                var origin = related.MinBy(f => f.Name.Length)!;
                yield return new RuleFeature { Id = ids.For(name), Name = name, Level = level, Text = string.Create(CultureInfo.InvariantCulture, $"Builds on **{origin.Name}** from level {origin.Level}.") };
            }
        }
    }

    [GeneratedRegex(@"\bfeature\b", RegexOptions.IgnoreCase)]
    private static partial Regex SubclassStep();

    [GeneratedRegex(@"\s*\bimprovements?\b", RegexOptions.IgnoreCase)]
    private static partial Regex Growth();
}
