using Waygate.Core.Rules;
using Waygate.PackImport.Markup;
using Waygate.PackImport.Reading;

namespace Waygate.PackImport.Wizard;

internal static class WizardBackgroundReader
{
    public static Background Read(CompendiumEntry entry, IReadOnlyList<CompendiumEntry> features, IReadOnlyList<RuleText> tables, UniqueIds ids)
    {
        var outline = MarkdownOutline.Parse(entry.Body);
        var facts = NamedParagraphs.Read(outline.Lines, out var intro);
        var featureIds = new UniqueIds();
        var own = facts.Where(f => f.Name.EndsWith("Feature", StringComparison.OrdinalIgnoreCase)).Select(f => Feature(f.Text, features, f.Name.StartsWith("Variant", StringComparison.OrdinalIgnoreCase)));
        var wand = outline.Find("Wand Characteristics")?.Lines.Select(l => tables.FirstOrDefault(t => t.Name.Equals(l.Trim(), StringComparison.OrdinalIgnoreCase))).OfType<RuleText>().ToList() ?? [];
        var variant = outline.Find("Variant")?.Body;
        return new Background
        {
            Id = ids.For(entry.Title),
            Name = entry.Title,
            Text = MarkdownSection.Joined([intro, .. facts.Where(f => f.Name.StartsWith("Tool", StringComparison.OrdinalIgnoreCase)).Select(f => $"\n**{f.Name}:** {f.Text}"), variant is { Length: > 0 } ? $"\n**Variant:** {variant}" : string.Empty]),
            Skills = SkillNames.Ids(facts.FirstOrDefault(f => f.Name.StartsWith("Skill", StringComparison.OrdinalIgnoreCase)).Text ?? string.Empty),
            EquipmentText = facts.FirstOrDefault(f => f.Name.StartsWith("Equipment", StringComparison.OrdinalIgnoreCase)).Text ?? string.Empty,
            Features =
            [
                .. own.Select(f => f with { Id = featureIds.For(f.Name) }),
                .. wand.Count == 0 ? [] : new[] { new RuleFeature { Id = featureIds.For("Wand Characteristics"), Name = "Wand Characteristics", Text = string.Join("\n\n", wand.Select(t => $"**{t.Name}**\n\n{t.Text}")) } },
            ],
        };
    }

    private static RuleFeature Feature(string name, IReadOnlyList<CompendiumEntry> features, bool isVariant)
    {
        var title = name.Trim();
        var text = features.FirstOrDefault(f => f.Title.Equals(title, StringComparison.OrdinalIgnoreCase))?.Body ?? string.Empty;
        return new RuleFeature { Id = string.Empty, Name = isVariant ? $"{title} (variant)" : title, Text = text };
    }
}
