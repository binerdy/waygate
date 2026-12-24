using System.Globalization;
using System.Text.RegularExpressions;
using Waygate.Core.Rules;
using Waygate.PackImport.Markup;
using Waygate.PackImport.Reading;

namespace Waygate.PackImport.Wizard;

internal static partial class WizardSpellReader
{
    public static Spell Read(CompendiumEntry entry, UniqueIds ids)
    {
        var meta = entry.Meta;
        var system = entry.Data.At("system");
        var id = ids.For(entry.Title);
        var level = int.TryParse(meta["level"], CultureInfo.InvariantCulture, out var number) ? number : 0;
        var isConcentration = meta["concentration"] == "true";

        // A printed attack bonus belongs to something the spell creates, not to the caster.
        var read = EffectReader.Read(entry.Body);
        var effect = FoundryRolls.Completed(read.AttackBonus is null ? read : new Effect(), system, null, 0);
        effect = AdjustedArea(effect, entry, system);
        effect = effect with
        {
            RangeFeet = Ranges.Feet(meta["range"]),
            ReachFeet = effect.ReachFeet is null ? null : Ranges.Feet(meta["range"]),
            HigherLevelDice = effect.HigherLevelDice ?? Scaling(system),
        };
        var cost = Costs.Parse(meta["casting_time"]);
        effect = cost == ActionCost.Reaction ? ReactionReader.WithDefence(effect, entry.Body) : effect;
        return new Spell
        {
            Id = id,
            Name = entry.Title,
            Level = level,
            School = School(meta["school"]),
            CastingTime = $"{meta["casting_time"].Replace("1 Bonus", "1 Bonus Action", StringComparison.Ordinal)}",
            Range = system.At("target") is var target && Ranges.IsSelf(meta["range"]) && FoundryRolls.Area(system) is { } area
                ? string.Create(CultureInfo.InvariantCulture, $"Self ({area.Feet}-foot {target.At("type").Text()})")
                : meta["range"],
            Duration = meta["duration"],
            Components = meta["components"],
            NeedsConcentration = isConcentration,
            IsRitual = meta["ritual"] == "true",
            Text = entry.Body,
            Action = effect.ToAction(id, entry.Title, entry.Body, cost) with { IsSpell = true, SpellLevel = level, NeedsConcentration = isConcentration, IsSelfOnly = IsSelfOnly(effect, meta["range"], cost) },
        };
    }

    private static bool IsSelfOnly(Effect effect, string range, ActionCost cost) =>
        Ranges.IsSelf(range) || (cost == ActionCost.Reaction && (effect.ArmorClassBonus > 0 || effect.HalvesDamage));

    // "Self" spells keep their size only in the structured data; thrown spells explode at the target point.
    private static Effect AdjustedArea(Effect effect, CompendiumEntry entry, System.Text.Json.JsonElement system)
    {
        if (effect.IsAttack)
        {
            return effect;
        }

        var isSelf = Ranges.IsSelf(entry.Meta["range"]);
        var area = (isSelf ? FoundryRolls.Area(system) ?? effect.Area : effect.Area) ?? FoundryRolls.Area(system);
        return effect with { Area = area, IsAroundSelf = isSelf, MaxTargets = area is null ? effect.MaxTargets : 1 };
    }

    private static string? Scaling(System.Text.Json.JsonElement system) => system.At("activities").Items()
        .Select(a => (Mode: a.At("damage", "parts").Items().FirstOrDefault().At("scaling", "mode").Text(), Formula: a.At("damage", "parts").Items().FirstOrDefault().At("scaling", "formula").Text()))
        .Where(s => s.Mode == "whole" && Dice().IsMatch(s.Formula))
        .Select(s => s.Formula)
        .FirstOrDefault();

    private static string School(string code) => code switch
    {
        "jhc" => "Jinxes, Hexes, and Curses",
        "trf" => "Transfiguration",
        _ => code,
    };

    [GeneratedRegex(@"^\d+d\d+$")]
    private static partial Regex Dice();
}
