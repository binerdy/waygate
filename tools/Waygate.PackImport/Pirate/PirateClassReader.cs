using System.Text.RegularExpressions;
using Waygate.Core.Rules;
using Waygate.PackImport.Markup;
using Waygate.PackImport.Reading;

namespace Waygate.PackImport.Pirate;

internal static partial class PirateClassReader
{
    private static readonly string[] Basics = ["Hit Points", "Proficiencies", "Equipment", "Quick Build"];

    public static ClassDefinition Read(MarkdownSection chapter, ClassSpec spec, UniqueIds ids)
    {
        var start = chapter.Children.FindIndex(s => s.Title.Equals(spec.Heading, StringComparison.OrdinalIgnoreCase));
        var end = chapter.Children.FindIndex(start, s => s.Title.Equals(spec.SubclassHeading, StringComparison.OrdinalIgnoreCase));
        var heading = chapter.Children[start];
        var area = chapter.Children[start..end];
        var tableSection = area.SelectMany(s => s.Descendants.Prepend(s)).First(s => MarkdownTables.Read(s.Lines).Any(t => t.Headers[0] == "Level"));
        var table = new ClassTable(MarkdownTables.Read(tableSection.Lines).First(t => t.Headers[0] == "Level"));
        var parts = area.SelectMany(s => s.Descendants).ToList();
        var proficiencies = Part(parts, "Proficiencies").Body;
        IReadOnlyList<ResourceDefinition> resources = [.. TableResources(spec, table), .. spec.Resources];
        var featureIds = new UniqueIds();
        var features = Features(area, table, spec, chapter, featureIds).ToList();
        features.AddRange(Improvements.Later(table, features, featureIds).ToList());
        var skills = Line(proficiencies, "Skills");
        return new ClassDefinition
        {
            Id = ids.For(spec.Name),
            Name = spec.Name,
            Text = MarkdownSection.Joined([heading.Body, .. tableSection == heading ? [] : tableSection.Lines.Prepend("\n### Class table\n"), .. area.SelectMany(s => s.Children).Where(IsAdvice).Select(s => $"\n### {s.Title}\n\n{s.FullText}")]),
            HitDie = Facts.FirstNumber(HitDie().Match(Part(parts, "Hit Points").Body).Groups["die"].Value, 8),
            SaveProficiencies = Abilities.In(Line(proficiencies, "Saving Throws")),
            SkillChoiceCount = Names.Number(ChoiceCount().Match(skills).Groups["count"].Value) ?? 2,
            SkillChoices = SkillNames.Ids(skills),
            ProficiencyText = proficiencies,
            EquipmentText = Part(parts, "Equipment").Body,
            SpellAbility = spec.SpellAbility,
            SpellSlots = table.SpellSlots(),
            CantripsKnown = table.KnownCounts(h => h.Contains("Cantrips", StringComparison.OrdinalIgnoreCase)),
            SpellsKnown = table.KnownCounts(h => (h.Contains("(Spells) Known", StringComparison.OrdinalIgnoreCase) || h.StartsWith("Tactics", StringComparison.OrdinalIgnoreCase)) && !h.Contains("Cantrips", StringComparison.OrdinalIgnoreCase)),
            Features = [.. features.Select(f => f.Name == Improvements.Name ? f : FeatureActions.WithAction(f, resources)).OrderBy(f => f.Level)],
            Resources = resources,
            SubclassTerm = spec.SubclassTerm,
            SubclassLevel = spec.SubclassLevel,
            Subclasses = Subclasses(chapter.Children[end], spec.SubclassLevel, resources),
        };
    }

    private static IEnumerable<RuleFeature> Features(List<MarkdownSection> area, ClassTable table, ClassSpec spec, MarkdownSection chapter, UniqueIds ids)
    {
        var rows = table.Features();
        var level = 1;
        var improvement = string.Empty;
        foreach (var section in area.SelectMany(s => s.Children.Count > 0 && s.Level == 2 ? s.Children : []).Where(s => s.Level == 3 && !IsAdvice(s) && !s.Title.Equals("Class Features", StringComparison.OrdinalIgnoreCase)))
        {
            var text = section.FullText;
            if (section.Title.Contains(Improvements.Name, StringComparison.OrdinalIgnoreCase))
            {
                improvement = text;
                continue;
            }

            level = FeatureLevels.InTable(section.Title, rows) ?? FeatureLevels.InText(text) ?? level;
            var options = chapter.Children.Find(s => s.Level == 2 && s.Title.Equals(section.Title, StringComparison.OrdinalIgnoreCase) && !s.Title.Equals(spec.SubclassHeading, StringComparison.OrdinalIgnoreCase));
            yield return new RuleFeature { Id = ids.For(section.Title), Name = section.Title, Level = level, Text = options is null ? text : $"{text}\n\n{options.FullText}" };
        }

        foreach (var step in Improvements.At(table, ids, improvement))
        {
            yield return step;
        }
    }

    private static IReadOnlyList<Subclass> Subclasses(MarkdownSection section, int firstLevel, IReadOnlyList<ResourceDefinition> resources)
    {
        var groups = new List<(MarkdownSection Heading, List<MarkdownSection> Features)>();
        foreach (var child in section.Children)
        {
            if (child.Children.Count > 0 || groups.Count == 0 || groups[^1].Heading.Children.Count > 0)
            {
                groups.Add((child, [.. child.Children]));
            }
            else
            {
                groups[^1].Features.Add(child);
            }
        }

        var ids = new UniqueIds();
        return
        [
            .. groups.Select(g => new Subclass
            {
                Id = ids.For(g.Heading.Title),
                Name = g.Heading.Title,
                Text = g.Heading.Body,
                Features = [.. SubclassFeatures(g.Features, firstLevel).Select(f => FeatureActions.WithAction(f, resources)).OrderBy(f => f.Level)],
            }),
        ];
    }

    private static IEnumerable<RuleFeature> SubclassFeatures(IEnumerable<MarkdownSection> sections, int firstLevel)
    {
        var ids = new UniqueIds();
        var level = firstLevel;
        foreach (var section in sections)
        {
            level = Math.Max(firstLevel, FeatureLevels.InText(section.FullText) ?? level);
            yield return new RuleFeature { Id = ids.For(section.Title), Name = section.Title, Level = level, Text = section.FullText };
        }
    }

    private static IEnumerable<ResourceDefinition> TableResources(ClassSpec spec, ClassTable table) => table.Headers
        .Where(h => h is "Fury" or "Hybrid Points" or "Ki Points")
        .Select(h => new ResourceDefinition(Names.Slug(h), h == "Fury" ? "Fury points" : h, table.Numbers(x => x == h), spec.SpellAbility is null ? RestKind.ShortRest : RestKind.LongRest));

    private static bool IsAdvice(MarkdownSection section) => section.Title.StartsWith("Creating", StringComparison.OrdinalIgnoreCase) || section.Title.StartsWith("Quick Build", StringComparison.OrdinalIgnoreCase);

    private static MarkdownSection Part(IEnumerable<MarkdownSection> parts, string title) => parts.First(p => Basics.Contains(title) && p.Title.Equals(title, StringComparison.OrdinalIgnoreCase));

    private static string Line(string text, string name) => text.Split('\n').FirstOrDefault(l => l.Contains($"**{name}", StringComparison.OrdinalIgnoreCase)) ?? string.Empty;

    [GeneratedRegex(@"1?d(?<die>\d+)")]
    private static partial Regex HitDie();

    [GeneratedRegex(@"choose (?:any )?(?<count>\w+)", RegexOptions.IgnoreCase)]
    private static partial Regex ChoiceCount();
}
