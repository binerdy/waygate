using Waygate.Core.Battles;
using Waygate.Core.Dice;
using Waygate.Core.Rules;

namespace Waygate.App.Views;

// Says what happened and what each answer would change.
internal static class ReactionTexts
{
    public static string Happened(Battle battle, PendingReaction reaction)
    {
        var about = reaction.About;
        var source = NameIn(battle, about?.SourceId ?? reaction.SourceId);
        var target = NameIn(battle, about?.TargetId ?? reaction.ReactorId);
        var total = about?.Roll?.Total;
        return reaction.Moment switch
        {
            Moment.LeavesReach => Tr($"{source} leaves your reach."),
            Moment.EntersReach => Tr($"{source} comes within your reach."),
            Moment.WhenHit when total is not null => Tr($"{source} hits you with {total}."),
            Moment.WhenHit => Tr($"{source} hits you."),
            Moment.WhenMissed => Tr($"{source} misses you."),
            Moment.WhenDamaged => Tr($"{source} hurts you."),
            Moment.AllyHit => Tr($"{source} hits {target}."),
            Moment.AllyAttacked => Tr($"{source} attacks {target}."),
            Moment.AllyFalls => Tr($"{target} goes down."),
            Moment.AttackHits => Tr($"You hit {target}."),
            Moment.AttackMisses => Tr($"You miss {target} with {total}."),
            Moment.FoeFalls => Tr($"{target} falls by your hand."),
            Moment.FoeCasts => Tr($"{source} casts {Read(about?.Title ?? string.Empty)}."),
            Moment.SaveFails => Tr($"{Read(about?.Title ?? string.Empty)} gets the better of you with {total}."),
            Moment.SavingThrow => Tr($"{source}: {Read(about?.Title ?? string.Empty)}. Resist?"),
            Moment.TurnStarts => Tr("Your turn begins."),
            Moment.BattleStarts => Tr("The battle begins."),
            _ => string.Empty,
        };
    }

    public static string Consequence(PendingReaction reaction, Combatant reactor, ActionDefinition rule, ActionDefinition? strike, int level)
    {
        if (strike is not null)
        {
            return ActionListEditor.Summarize(strike);
        }

        List<string> parts = [];
        if (rule.ArmorClassBonus > 0)
        {
            parts.Add(Defence(reaction.About?.Roll, reactor.ArmorClass + reactor.ArmorClassBonusUntilTurn + rule.ArmorClassBonus));
        }

        parts.Add(rule.HalvesDamage ? Tr("Half the damage") : string.Empty);
        parts.Add(rule.Change is { } change ? Changed(reaction.Moment, change) : string.Empty);
        parts.AddRange(rule.Damage.Select((d, i) => $"{BattleTurn.WithHigherLevel(rule, d.Dice, level, i == 0)} {Tr(d.Type)}".Trim()));
        parts.Add(rule.Save is { Dc: { } dc } save ? Tr($"{save.Ability} save {dc}") : string.Empty);
        parts.Add(rule.Healing is { } healing ? Tr($"heals {healing}") : string.Empty);
        parts.Add(rule.TemporaryHitPoints is { } extra ? Tr($"{extra} temporary hit points") : string.Empty);
        parts.AddRange(rule.Conditions.Select(ConditionNames.Of));
        return string.Join(" · ", parts.Where(p => p.Length > 0));
    }

    public static string Extra(ActionDefinition rule)
    {
        var added = rule.Damage.Count > 0 ? rule.Damage[0].Dice : rule.Change?.Bonus ?? string.Empty;
        return added.Length > 0 ? $"{ChallengeCard.WithSign(added)} {Read(rule.Name)}" : Read(rule.Name);
    }

    private static string NameIn(Battle battle, string id) => battle.Find(id)?.Name ?? Tr("Somebody");

    private static string Defence(DiceRoll? roll, int armorClass)
    {
        if (roll is null)
        {
            return Tr($"AC {armorClass}");
        }

        return roll.Natural != 20 && roll.Total < armorClass ? Tr($"AC {armorClass}: the attack misses") : Tr($"AC {armorClass}: still a hit");
    }

    private static string Changed(Moment moment, RollChange change) => change switch
    {
        { Counters: true } => Tr("The spell fails"),
        { ReducesDamage: { } less } => Tr($"{less} less damage"),
        { Bonus: { } bonus } when moment is Moment.WhenHit or Moment.AllyHit => Tr($"{ChallengeCard.WithSign(bonus)} on the attack"),
        { Bonus: { } bonus } => Tr($"{ChallengeCard.WithSign(bonus)} on your roll"),
        { Rerolls: true } => Tr("Roll again"),
        { Succeeds: true } => Tr("Counts as a success"),
        { AtLeast: { } least } => Tr($"The die counts as {least} at least"),
        { Mode: RollMode.Disadvantage } => Tr("Disadvantage on the attack"),
        { Mode: RollMode.Advantage } => Tr("Advantage"),
        _ => string.Empty,
    };
}
