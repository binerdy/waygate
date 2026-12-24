using System.Globalization;
using System.Text.RegularExpressions;
using Waygate.Core.Rules;
using Waygate.PackImport.Markup;
using Waygate.PackImport.Reading;

namespace Waygate.PackImport.Pirate;

internal static partial class PirateSpellReader
{
    private const string Elsewhere = "This class list names a standard fifth-edition spell. Its rules are in the books you own or in the System Reference Document.";

    public static IReadOnlyList<Spell> Read(MarkdownSection chapter)
    {
        var ids = new UniqueIds();
        var custom = chapter.Require("Custom Spells").Descendants.Where(s => s.Level == 4 && s.Body.Contains("Casting Time", StringComparison.Ordinal)).ToDictionary(s => FeatureLevels.Key(s.Title));
        var listed = Listed(chapter).GroupBy(l => FeatureLevels.Key(l.Name)).ToList();
        var spells = new List<Spell>();
        foreach (var group in listed)
        {
            var classes = group.Select(l => l.ClassId).Distinct().ToList();
            if (!custom.ContainsKey(group.Key))
            {
                spells.Add(Reference(group.First().Name, group.GroupBy(l => l.Level).MaxBy(g => g.Count())!.Key, classes, ids));
            }
        }

        spells.AddRange(custom.Values.Select(s => Full(s, [.. listed.Where(g => g.Key == FeatureLevels.Key(s.Title)).SelectMany(g => g).Select(l => l.ClassId)], ids)));
        return [.. spells.OrderBy(s => s.Level).ThenBy(s => s.Name, StringComparer.Ordinal)];
    }

    private static IEnumerable<(string ClassId, int Level, string Name)> Listed(MarkdownSection chapter)
    {
        foreach (var section in chapter.Descendants.Where(s => ClassList().IsMatch(s.Title)))
        {
            var id = Names.Slug(ClassList().Match(section.Title).Groups["name"].Value);
            foreach (var level in section.Children)
            {
                var number = LevelTitle().Match(level.Title);
                foreach (var line in level.AllLines.Select(l => l.Trim()).Where(l => l.StartsWith('-', StringComparison.Ordinal) || l.StartsWith('*', StringComparison.Ordinal)))
                {
                    yield return (id, number.Success ? int.Parse(number.Value, CultureInfo.InvariantCulture) : 0, line.Trim('-', '*', ' ', '^'));
                }
            }
        }
    }

    private static Spell Reference(string name, int level, IReadOnlyList<string> classes, UniqueIds ids)
    {
        var id = ids.For(name);
        return new Spell
        {
            Id = id,
            Name = name,
            Level = level,
            Text = Elsewhere,
            Classes = classes,
            Action = new ActionDefinition { Id = id, Name = name, Text = Elsewhere, IsSpell = true, SpellLevel = level, RangeFeet = 60 },
        };
    }

    private static Spell Full(MarkdownSection section, IReadOnlyList<string> listedClasses, UniqueIds ids)
    {
        var id = ids.For(section.Title);
        var facts = section.AllLines.Select(l => Fact().Match(l)).Where(m => m.Success).ToDictionary(m => m.Groups["name"].Value, m => m.Groups["value"].Value.Trim(), StringComparer.OrdinalIgnoreCase);
        var kind = Kind().Match(section.Body);
        var level = kind.Success ? int.Parse(kind.Groups["level"].Value, CultureInfo.InvariantCulture) : 0;
        var text = MarkdownSection.Joined(section.AllLines.Where(l => !Fact().IsMatch(l) && !Kind().IsMatch(l)));
        var range = facts.GetValueOrDefault("Range", string.Empty);
        var castingTime = facts.GetValueOrDefault("Casting Time", "1 action");
        var duration = facts.GetValueOrDefault("Duration", string.Empty);
        var isConcentration = duration.Contains("Concentration", StringComparison.OrdinalIgnoreCase);
        var isSelf = Ranges.IsSelf(range);
        var effect = EffectReader.Read(text);
        var action = (effect with { RangeFeet = Ranges.Feet(range), ReachFeet = effect.ReachFeet is null ? null : Ranges.Feet(range), IsAroundSelf = isSelf }).ToAction(id, section.Title, text, Costs.Parse(castingTime));
        return new Spell
        {
            Id = id,
            Name = section.Title,
            Level = level,
            School = Names.Capitalized(kind.Groups["school"].Value),
            CastingTime = castingTime,
            Range = range,
            Duration = duration,
            Components = facts.GetValueOrDefault("Components", string.Empty),
            NeedsConcentration = isConcentration,
            Text = text,
            Classes = [.. facts.GetValueOrDefault("Classes", string.Empty).Split(',').Select(Names.Slug).Where(c => c.Length > 0).Union(listedClasses)],
            Action = action with { IsSpell = true, SpellLevel = level, NeedsConcentration = isConcentration },
        };
    }

    [GeneratedRegex(@"^(?<name>Chemist|Devilforged|Hybrid|Marksman|Priest|Skald|Tinkerer) Spells(?: \(Continued\))?$")]
    private static partial Regex ClassList();

    [GeneratedRegex(@"\d+")]
    private static partial Regex LevelTitle();

    [GeneratedRegex(@"^\*\*(?<name>Casting Time|Range|Target|Components|Duration|Classes):?\*\*:?\s*(?<value>.*)$")]
    private static partial Regex Fact();

    [GeneratedRegex(@"^\*(?<level>\d)\w* level (?<school>\w+)\*\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex Kind();
}
