namespace Waygate.App.Views;

internal static class MomentNames
{
    public static string Of(Core.Rules.Moment? moment) => moment switch
    {
        null or Core.Rules.Moment.None => Tr("I choose it on my turn"),
        Core.Rules.Moment.AnyRoll => Tr("I roll a d20"),
        Core.Rules.Moment.Check => Tr("I make a check"),
        Core.Rules.Moment.CheckFails => Tr("My check fails"),
        Core.Rules.Moment.SavingThrow => Tr("I make a saving throw"),
        Core.Rules.Moment.SaveFails => Tr("My saving throw fails"),
        Core.Rules.Moment.Attacks => Tr("I attack"),
        Core.Rules.Moment.Attacked => Tr("Somebody attacks me"),
        Core.Rules.Moment.AttackHits => Tr("My attack hits"),
        Core.Rules.Moment.AttackMisses => Tr("My attack misses"),
        Core.Rules.Moment.WhenHit => Tr("An attack hits me"),
        Core.Rules.Moment.WhenMissed => Tr("An attack misses me"),
        Core.Rules.Moment.WhenDamaged => Tr("I take damage"),
        Core.Rules.Moment.WhenFalling => Tr("I would drop to 0 hit points"),
        Core.Rules.Moment.FoeFalls => Tr("I bring a foe down"),
        Core.Rules.Moment.AllyAttacked => Tr("A friend is attacked"),
        Core.Rules.Moment.AllyHit => Tr("A friend is hit"),
        Core.Rules.Moment.AllyFalls => Tr("A friend goes down"),
        Core.Rules.Moment.LeavesReach => Tr("A foe leaves my reach"),
        Core.Rules.Moment.EntersReach => Tr("A foe comes within my reach"),
        Core.Rules.Moment.FoeCasts => Tr("A foe casts a spell"),
        Core.Rules.Moment.TurnStarts => Tr("My turn begins"),
        Core.Rules.Moment.BattleStarts => Tr("A battle begins"),
        _ => string.Empty,
    };
}
