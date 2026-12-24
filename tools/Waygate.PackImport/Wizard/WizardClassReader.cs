using System.Text.RegularExpressions;
using Waygate.Core.Rules;
using Waygate.PackImport.Markup;
using Waygate.PackImport.Reading;

namespace Waygate.PackImport.Wizard;

internal static partial class WizardClassReader
{
    public static IReadOnlyList<ClassDefinition> Read(MarkdownSection chapter, IReadOnlyList<Subclass> schools)
    {
        var shared = chapter.Require("Base Sorcerer Features");
        var slots = new ClassTable(MarkdownTables.Read(shared.Require("Spell Slots per Level").Lines)[0]).SpellSlots();
        var ids = new UniqueIds();
        return [.. chapter.Children.SelectMany(c => c.Children.Prepend(c)).Where(s => s.Title.EndsWith("Caster", StringComparison.Ordinal)).Select(s => Read(s, shared, slots, schools, ids))];
    }

    private static ClassDefinition Read(MarkdownSection section, MarkdownSection shared, IReadOnlyList<IReadOnlyList<int>> slots, IReadOnlyList<Subclass> schools, UniqueIds ids)
    {
        var name = section.Title.Replace("The ", string.Empty, StringComparison.Ordinal);
        var parts = section.Require("Class Features").Children;
        var table = new ClassTable(MarkdownTables.Read(section.Find(s => s.Title.EndsWith("Class Table", StringComparison.Ordinal))!.Lines)[0]);
        var proficiencies = Part(parts, "Proficiencies").Body;
        var resource = new ResourceDefinition("sorcery-points", "Sorcery points", table.Numbers(h => h == "Sorcery Points"));
        var featureIds = new UniqueIds();
        var features = parts.Where(p => p.Title is not ("Hit Points" or "Proficiencies" or "Equipment") && !p.Title.StartsWith("Font of Magic", StringComparison.Ordinal))
            .Select(p => new RuleFeature { Id = featureIds.For(p.Title), Name = p.Title, Level = FeatureLevels.InTable(MetamagicPrefix().Replace(p.Title, string.Empty), table.Features()) ?? FeatureLevels.InText(p.FullText) ?? 1, Text = p.FullText })
            .Concat(Shared(shared, table, featureIds))
            .Select(f => FeatureActions.WithAction(f, [resource]))
            .Concat(Improvements.At(table, featureIds))
            .ToList();
        features.AddRange(Improvements.Later(table, features, featureIds).ToList());
        return new ClassDefinition
        {
            Id = ids.For(name),
            Name = name,
            Text = MarkdownSection.Joined([section.Body, string.Empty, "### Class table", string.Empty, .. section.Find(s => s.Title.EndsWith("Class Table", StringComparison.Ordinal))!.Lines]),
            HitDie = Facts.FirstNumber(HitDie().Match(Part(parts, "Hit Points").Body).Groups["die"].Value, 8),
            SaveProficiencies = Abilities.In(Line(proficiencies, "Saving Throws")),
            SkillChoiceCount = 2,
            SkillChoices = SkillNames.Ids(Line(proficiencies, "Skills")),
            ProficiencyText = proficiencies,
            EquipmentText = Part(parts, "Equipment").Body,
            SpellAbility = Abilities.In(Part(parts, "Spellcasting").Body)[0],
            SpellSlots = slots,
            CantripsKnown = table.Numbers(h => h == "Cantrips Known"),
            SpellsKnown = table.Numbers(h => h == "Spells Known"),
            Features = [.. features.OrderBy(f => f.Level)],
            Resources = [resource],
            SubclassTerm = "School of magic",
            SubclassLevel = 1,
            Subclasses = schools,
        };
    }

    private static IEnumerable<RuleFeature> Shared(MarkdownSection shared, ClassTable table, UniqueIds ids)
    {
        var levels = table.Features();
        foreach (var part in new[] { shared.Require("Sorcery Points"), shared.Require("Flexible Casting") })
        {
            yield return new RuleFeature { Id = ids.For(part.Title), Name = part.Title, Level = FeatureLevels.InTable("Font of Magic", levels) ?? 2, Text = part.FullText };
        }

        var metamagic = shared.Require("Metamagic");
        var known = table.Numbers(h => h == "Metamagic");
        var steps = known.Select((count, i) => (Count: count, Level: i + 1)).Where(k => k.Count > 0).GroupBy(k => k.Count).Select(g => $"{g.Key} from level {g.First().Level}");
        yield return new RuleFeature
        {
            Id = ids.For("Metamagic"),
            Name = "Metamagic",
            Level = FeatureLevels.InTable("Metamagic", levels) ?? 3,
            Text = $"**Options known:** {string.Join(", ", steps)}.\n\n{metamagic.FullText}",
        };
    }

    private static MarkdownSection Part(IEnumerable<MarkdownSection> parts, string title) => parts.First(p => p.Title.Equals(title, StringComparison.OrdinalIgnoreCase));

    private static string Line(string text, string name) => text.Split('\n').FirstOrDefault(l => l.Contains($"**{name}", StringComparison.OrdinalIgnoreCase)) ?? string.Empty;

    [GeneratedRegex(@"1d(?<die>\d+)")]
    private static partial Regex HitDie();

    [GeneratedRegex(@"^Metamagic:\s*")]
    private static partial Regex MetamagicPrefix();
}
