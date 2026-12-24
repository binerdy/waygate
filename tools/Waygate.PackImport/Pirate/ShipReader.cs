using System.Globalization;
using System.Text.RegularExpressions;
using Waygate.Core.Rules;
using Waygate.PackImport.Markup;
using Waygate.PackImport.Reading;

namespace Waygate.PackImport.Pirate;

internal static partial class ShipReader
{
    public static Creature Read(StatBlock block, UniqueIds ids)
    {
        var hull = Part(block, "Hull");
        var hitPoints = hull.FirstOrDefault(p => p.Name.StartsWith("Hit Points", StringComparison.OrdinalIgnoreCase)).Text ?? string.Empty;
        var speedText = block.Parts.SelectMany(p => NamedParagraphs.Read(p.Lines, out _)).Where(p => p.Name.StartsWith("Locomotion", StringComparison.OrdinalIgnoreCase)).Select(p => p.Text).FirstOrDefault() ?? string.Empty;
        var speed = SpeedText().Match(speedText);
        var ship = new Creature
        {
            Id = ids.For(block.Name),
            Name = block.Name,
            Category = "Ship",
            Text = string.Join("\n\n", block.Facts.Where(f => !f.Key.Contains("Immunities", StringComparison.OrdinalIgnoreCase)).Select(f => $"**{f.Key}.** {f.Value}")),
            Size = Facts.Size(block.Kind),
            Type = block.Kind.Replace(Facts.Size(block.Kind), string.Empty, StringComparison.OrdinalIgnoreCase).Trim(),
            ArmorClass = Facts.FirstNumber(hull.FirstOrDefault(p => p.Name.StartsWith("Armor Class", StringComparison.OrdinalIgnoreCase)).Text ?? string.Empty, 10),
            HitPoints = Facts.FirstNumber(hitPoints, 1),
            HitDice = Facts.FirstNumber(hitPoints, 1).ToString(CultureInfo.InvariantCulture),
            Speed = speed.Success ? Facts.FirstNumber(speed.Value) : 0,
            SpeedText = speedText,
            Abilities = Facts.Scores(block.Scores),
            Immunities = Facts.List(block.Fact("Damage Immunities")),
            ConditionImmunities = Facts.Conditions(block.Fact("Condition Immunities")),
        };
        return CreatureActions.Apply(ship, block.Parts.Where(p => p.Title.Length > 0).Select(Entry));
    }

    private static CreatureEntry Entry(MarkdownSection part) => part.Title.StartsWith("Weapon", StringComparison.OrdinalIgnoreCase)
        ? new CreatureEntry(part.Title[(part.Title.IndexOf(':', StringComparison.Ordinal) + 1)..].Trim(), part.Body, ActionCost.Action)
        : new CreatureEntry(part.Title, part.Body, null);

    private static IReadOnlyList<(string Name, string Text)> Part(StatBlock block, string title) =>
        block.Parts.FirstOrDefault(p => p.Title.StartsWith(title, StringComparison.OrdinalIgnoreCase)) is { } part ? NamedParagraphs.Read(part.Lines, out _) : [];

    [GeneratedRegex(@"speed \d+", RegexOptions.IgnoreCase)]
    private static partial Regex SpeedText();
}
