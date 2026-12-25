using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Characters;
using Waygate.Core.Dice;
using Waygate.Core.Rules;

namespace Waygate.Core.Checks;

// What a hero can bring to a check, read from the triggers of everything they have.
public static class CheckRules
{
    public static int BonusFor(CharacterSheet sheet, CheckKind kind, CheckWay way)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(way);
        return kind == CheckKind.Save && way.SkillId is null ? sheet.SaveBonus(way.Ability) : sheet.CheckBonus(way.Ability, way.SkillId);
    }

    public static IReadOnlyList<ActionDefinition> AlwaysOn(CharacterSheet sheet, CheckKind kind, CheckWay way) =>
        [.. Fitting(sheet, Before(kind, way), way).Where(IsCertain).Concat(sheet.Triggers.Where(t => t.Trigger is { When: Moment.AnyRoll, IsAutomatic: true }))];

    // Also spells and features that prepare the hero for the roll.
    public static IReadOnlyList<ActionDefinition> Helps(CharacterSheet sheet, CheckKind kind, CheckWay way)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        return
        [
            .. Fitting(sheet, Before(kind, way), way).Where(t => !IsCertain(t) && ActionMenu.Exhausted(sheet, t) is null),
            .. sheet.Actions.Where(a => a is { Trigger: null, IsForOthers: false, IsForRests: false, Effect.EndsWithBattle: false } && ActionMenu.Exhausted(sheet, a) is null && Prepares(a.Effect, sheet, kind, way)),
        ];
    }

    public static IReadOnlyList<ActionDefinition> SecondChances(CharacterSheet sheet, CheckKind kind, CheckWay way) =>
        [.. Fitting(sheet, After(kind, way), way).Where(t => ActionMenu.Exhausted(sheet, t) is null)];

    public static RollMode ModeOf(IEnumerable<RollMode> modes)
    {
        var all = modes.ToHashSet();
        return (all.Contains(RollMode.Advantage), all.Contains(RollMode.Disadvantage)) switch
        {
            (true, false) => RollMode.Advantage,
            (false, true) => RollMode.Disadvantage,
            _ => RollMode.Normal,
        };
    }

    public static DiceRoll Roll(int bonus, RollMode mode, IReadOnlyList<RollChange> changes, IDiceSource dice, int? physicalRoll = null)
    {
        ArgumentNullException.ThrowIfNull(changes);
        var expression = DiceExpression.D20(bonus);
        var roll = physicalRoll is { } natural
            ? new DiceRoll(expression.ToString(), [new DieResult(20, natural)], bonus, natural + bonus)
            : expression.Roll(dice, ModeOf(changes.Select(c => c.Mode).Append(mode)));
        if (physicalRoll is null && roll.Natural == 1 && changes.Any(c => c.Rerolls))
        {
            roll = expression.Roll(dice, roll.Mode);
        }

        return changes.Aggregate(roll, (r, c) => Changed(r, c with { Rerolls = false }, dice));
    }

    public static DiceRoll Changed(DiceRoll roll, RollChange change, IDiceSource dice)
    {
        ArgumentNullException.ThrowIfNull(roll);
        ArgumentNullException.ThrowIfNull(change);
        if (change.Rerolls)
        {
            roll = DiceExpression.Parse(roll.Expression).Roll(dice, roll.Mode);
        }

        if (change.AtLeast is { } least)
        {
            roll = roll.WithNaturalAtLeast(least);
        }

        return change.Bonus is { } bonus ? roll.Plus(DiceExpression.Parse(bonus).Roll(dice)) : roll;
    }

    public static bool Mattered(RollChange? change, DiceRoll roll)
    {
        ArgumentNullException.ThrowIfNull(roll);
        return change is not null && (change.Bonus is not null || change.Mode != RollMode.Normal || roll.Natural < change.AtLeast);
    }

    // How likely the target number is, from 0 to 1.
    public static double Chance(int targetNumber, int bonus, RollMode mode, IReadOnlyList<RollChange> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);
        var added = new Dictionary<int, double> { [bonus] = 1 };
        foreach (var expression in changes.Select(c => c.Bonus).OfType<string>().Select(DiceExpression.Parse))
        {
            added = Spread(added, expression);
        }

        var least = changes.Select(c => c.AtLeast ?? 1).DefaultIfEmpty(1).Max();
        var rerollsOnes = changes.Any(c => c.Rerolls);
        var final = ModeOf(changes.Select(c => c.Mode).Append(mode));
        return added.Sum(a => a.Value * DieChance(targetNumber - a.Key, least, final, rerollsOnes));
    }

    private static Moment Before(CheckKind kind, CheckWay way) => IsSave(kind, way) ? Moment.SavingThrow : Moment.Check;

    private static Moment After(CheckKind kind, CheckWay way) => IsSave(kind, way) ? Moment.SaveFails : Moment.CheckFails;

    private static bool IsSave(CheckKind kind, CheckWay way) => kind == CheckKind.Save && way.SkillId is null;

    // What a saving throw is against is known at the table only, so whatever depends on it is a choice.
    private static bool IsCertain(ActionDefinition rule) => rule.Trigger is { IsAutomatic: true, Against.Count: 0, Kinds.Count: 0 };

    private static IEnumerable<ActionDefinition> Fitting(CharacterSheet sheet, Moment moment, CheckWay way)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(way);
        return sheet.Triggers.Where(t => t.Trigger!.When == moment && Fits(t.Trigger, sheet, way) && t.Change is { AvoidsDamage: false });
    }

    private static bool Fits(Trigger trigger, CharacterSheet sheet, CheckWay way) =>
        (trigger.Abilities.Count == 0 || trigger.Abilities.Contains(way.Ability)) &&
        (trigger.Skills.Count == 0 || (way.SkillId is { } skill && trigger.Skills.Contains(skill))) &&
        (trigger.IsTrained is not { } isTrained || isTrained == sheet.Skills.Any(s => s.Id == way.SkillId && s.IsProficient)) &&
        (trigger.Holding is null || sheet.Gear.Contains(trigger.Holding, StringComparer.OrdinalIgnoreCase)) &&
        (!trigger.NeedsLowHitPoints || sheet.Character.HitPoints * 2 <= sheet.MaxHitPoints);

    private static bool Prepares(LastingEffect effect, CharacterSheet sheet, CheckKind kind, CheckWay way) =>
        sheet.Character.Effects.All(e => e.Id != effect.Id) &&
        effect.Triggers.Any(t => (t.Trigger!.When == Before(kind, way) || t.Trigger.When == After(kind, way)) && Fits(t.Trigger, sheet, way));

    private static Dictionary<int, double> Spread(Dictionary<int, double> known, DiceExpression expression)
    {
        var result = known.ToDictionary(k => k.Key + expression.Modifier, k => k.Value);
        foreach (var term in expression.Terms.SelectMany(t => Enumerable.Repeat(t, t.Count)))
        {
            result = result
                .SelectMany(r => Enumerable.Range(1, term.Sides).Select(side => (Sum: r.Key + (term.IsNegative ? -side : side), Chance: r.Value / term.Sides)))
                .GroupBy(r => r.Sum)
                .ToDictionary(g => g.Key, g => g.Sum(r => r.Chance));
        }

        return result;
    }

    private static double DieChance(int needed, int least, RollMode mode, bool rerollsOnes)
    {
        if (needed <= least)
        {
            return 1;
        }

        var once = Math.Clamp(21 - needed, 0, 20) / 20d;
        var chance = mode switch
        {
            RollMode.Advantage => 1 - ((1 - once) * (1 - once)),
            RollMode.Disadvantage => once * once,
            _ => once,
        };
        return rerollsOnes ? chance + (ChanceOfOne(mode) * chance) : chance;
    }

    private static double ChanceOfOne(RollMode mode) => mode switch
    {
        RollMode.Advantage => 1 / 400d,
        RollMode.Disadvantage => 39 / 400d,
        _ => 1 / 20d,
    };
}
