using Waygate.Core.Rules;
using Waygate.PackImport.Markup;
using Waygate.PackImport.Reading;

namespace Waygate.PackImport.Pirate;

internal static class PirateBackgroundReader
{
    public static Background Read(MarkdownSection section, UniqueIds ids)
    {
        var facts = NamedParagraphs.Read(section.Lines, out var intro);
        var featureIds = new UniqueIds();
        var name = section.Title;
        return new Background
        {
            Id = ids.For(name),
            Name = name,
            Text = MarkdownSection.Joined([intro, .. facts.Where(f => !IsSkill(f.Name) && !IsEquipment(f.Name)).Select(f => $"\n**{f.Name}:** {f.Text}"), .. section.Children.Where(c => !IsFeature(c)).Select(c => $"\n### {c.Title}\n\n{c.FullText}")]),
            Skills = SkillNames.Ids(facts.FirstOrDefault(f => IsSkill(f.Name)).Text ?? string.Empty),
            EquipmentText = facts.FirstOrDefault(f => IsEquipment(f.Name)).Text ?? string.Empty,
            Features = [.. section.Children.Where(IsFeature).Select(c => Feature(c, featureIds))],
        };
    }

    private static RuleFeature Feature(MarkdownSection section, UniqueIds ids)
    {
        var name = section.Title[(section.Title.IndexOf(':', StringComparison.Ordinal) + 1)..].Trim();
        return new RuleFeature { Id = ids.For(name), Name = section.Title.StartsWith("Variant", StringComparison.OrdinalIgnoreCase) ? $"{name} (variant)" : name, Text = section.FullText };
    }

    private static bool IsFeature(MarkdownSection section) => section.Title.Contains("Feature:", StringComparison.OrdinalIgnoreCase);

    private static bool IsSkill(string name) => name.StartsWith("Skill", StringComparison.OrdinalIgnoreCase);

    private static bool IsEquipment(string name) => name.StartsWith("Equipment", StringComparison.OrdinalIgnoreCase);
}
