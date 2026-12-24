using System.Globalization;
using System.Text.RegularExpressions;
using Waygate.Core.Rules;
using Waygate.PackImport.Markup;
using Waygate.PackImport.Reading;

namespace Waygate.PackImport.Pirate;

internal static partial class PirateCreatureReader
{
    public static Creature Read(StatBlock block, string category, UniqueIds ids)
    {
        var name = Spoiler().Replace(block.Name, string.Empty).Replace("Example: ", string.Empty, StringComparison.Ordinal).Trim();
        var hitPoints = block.Fact("Hit Points");
        var challenge = Facts.Challenge(block.Fact("Challenge"));
        var comma = block.Kind.LastIndexOf(',', StringComparison.Ordinal);
        var kind = comma > 0 ? block.Kind[..comma] : block.Kind;
        var creature = new Creature
        {
            Id = ids.For(name),
            Name = name,
            Category = category,
            Size = Facts.Size(kind),
            Type = SizeWord().Replace(kind, string.Empty).Trim().Lowered(),
            Alignment = comma > 0 ? block.Kind[(comma + 1)..].Trim() : string.Empty,
            ArmorClass = Facts.FirstNumber(block.Fact("Armor Class"), 10),
            HitPoints = Facts.FirstNumber(hitPoints, 1),
            HitDice = Facts.Dice(hitPoints) ?? Facts.FirstNumber(hitPoints, 1).ToString(CultureInfo.InvariantCulture),
            Speed = Facts.FirstNumber(block.Fact("Speed").Split(',')[0], 30),
            SpeedText = block.Fact("Speed"),
            Abilities = Facts.Scores(block.Scores),
            Saves = Facts.Saves(block.Fact("Saving Throws")),
            SkillsText = block.Fact("Skills"),
            SensesText = block.Fact("Senses"),
            LanguagesText = block.Fact("Languages").Trim('-', ' ', '—'),
            Resistances = Facts.List(block.Fact("Damage Resistances")),
            Vulnerabilities = Facts.List(block.Fact("Damage Vulnerabilities")),
            Immunities = Facts.List(block.Fact("Damage Immunities")),
            ConditionImmunities = Facts.Conditions(block.Fact("Condition Immunities")),
            Challenge = challenge,
            Experience = Facts.Experience(challenge, Printed(block.Fact("Challenge"))),
        };
        return CreatureActions.Apply(creature, block.Parts.SelectMany(Entries));
    }

    private static IEnumerable<CreatureEntry> Entries(MarkdownSection part)
    {
        ActionCost? cost = part.Title.ToUpperInvariant() switch
        {
            "" => null,
            "REACTIONS" or "REACTION" => ActionCost.Reaction,
            "BONUS ACTIONS" or "BONUS ACTION" => ActionCost.BonusAction,
            var title when title.Contains("LEGENDARY", StringComparison.Ordinal) || title.Contains("MYTHIC", StringComparison.Ordinal) => ActionCost.Free,
            _ => ActionCost.Action,
        };
        var entries = NamedParagraphs.Read(part.Lines.Select(l => l.StartsWith("- ***", StringComparison.Ordinal) || l.StartsWith("- **", StringComparison.Ordinal) ? l[2..] : l), out var intro);
        if (intro.Length > 0)
        {
            yield return new CreatureEntry(part.Title.Length > 0 ? part.Title : "Description", intro, null);
        }

        foreach (var (name, text) in entries)
        {
            yield return new CreatureEntry(name, text, cost, cost == ActionCost.Free);
        }
    }

    private static int Printed(string challenge)
    {
        var match = Points().Match(challenge);
        return match.Success ? Facts.FirstNumber(match.Value) : 0;
    }

    [GeneratedRegex(@"\s*\(Spoilers?\)", RegexOptions.IgnoreCase)]
    private static partial Regex Spoiler();

    [GeneratedRegex(@"\b(tiny|small|medium|large|huge|gargantuan)\b", RegexOptions.IgnoreCase)]
    private static partial Regex SizeWord();

    [GeneratedRegex(@"[\d,]+\s*XP", RegexOptions.IgnoreCase)]
    private static partial Regex Points();
}
