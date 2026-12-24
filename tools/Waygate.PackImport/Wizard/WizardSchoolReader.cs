using System.Globalization;
using System.Text.RegularExpressions;
using Waygate.Core.Rules;
using Waygate.PackImport.Markup;

namespace Waygate.PackImport.Wizard;

internal static partial class WizardSchoolReader
{
    public static IReadOnlyList<Subclass> Read(MarkdownSection chapter)
    {
        var ids = new UniqueIds();
        return [.. chapter.Children.Where(s => s.Children.Any(IsFeatureList)).Select(s => Read(s, ids))];
    }

    private static Subclass Read(MarkdownSection school, UniqueIds ids)
    {
        var featureIds = new UniqueIds();
        var features = school.Children.First(IsFeatureList).Children.Select(f =>
        {
            var match = Level().Match(f.Title);
            var name = match.Success ? f.Title[..match.Index].Trim() : f.Title;
            return new RuleFeature { Id = featureIds.For(name), Name = name, Level = match.Success ? int.Parse(match.Groups["level"].Value, CultureInfo.InvariantCulture) : 1, Text = f.FullText };
        });
        var about = school.Children.Where(c => !IsFeatureList(c)).Select(c => $"\n### {c.Title}\n\n{c.FullText}");
        return new Subclass { Id = ids.For(school.Title), Name = school.Title, Text = MarkdownSection.Joined([school.Body, .. about]), Features = [.. features] };
    }

    private static bool IsFeatureList(MarkdownSection section) => section.Title.Equals("Subclass Features", StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"\((?<level>\d+)(?:st|nd|rd|th) Level\)", RegexOptions.IgnoreCase)]
    private static partial Regex Level();
}
