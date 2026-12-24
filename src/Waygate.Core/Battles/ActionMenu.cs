using Waygate.Core.Catalog;
using Waygate.Core.Rules;

namespace Waygate.Core.Battles;

public static class ActionMenu
{
    private static readonly string[] Helpless = ["incapacitated", "paralyzed", "petrified", "stunned", "unconscious"];

    public static bool CanAct(Combatant combatant)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        return !combatant.IsDown && !combatant.IsDead && !Helpless.Any(combatant.Has);
    }

    public static IReadOnlyList<ActionOption> For(Battle battle, GameMap? map, Combatant combatant)
    {
        ArgumentNullException.ThrowIfNull(battle);
        ArgumentNullException.ThrowIfNull(combatant);
        var board = new Board(battle, map);
        return
        [
            .. combatant.Actions.Concat(BasicActions.Standard)
                .Where(a => a.Id != BasicActions.StandUp || combatant.Has("prone"))
                .Select(a => Describe(battle, board, combatant, a)),
        ];
    }

    public static string? Obstacle(Battle battle, Combatant combatant, ActionDefinition action)
    {
        ArgumentNullException.ThrowIfNull(battle);
        ArgumentNullException.ThrowIfNull(combatant);
        ArgumentNullException.ThrowIfNull(action);
        if (!CanAct(combatant))
        {
            return "cannot act right now";
        }

        if (action.Cost != ActionCost.Reaction && battle.CurrentId != combatant.Id)
        {
            return "not your turn";
        }

        return action.Cost switch
        {
            ActionCost.Action when IsFollowUp(combatant, action) => null,
            ActionCost.Action when !combatant.Turn.HasAction => "action already used",
            ActionCost.BonusAction when !combatant.Turn.HasBonusAction => "bonus action already used",
            ActionCost.Reaction when !combatant.HasReaction => "reaction already used",
            ActionCost.Reaction when action.Trigger != ReactionTrigger.None => "offered when it applies",
            _ => null,
        };
    }

    public static bool IsFollowUp(Combatant combatant, ActionDefinition action)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        ArgumentNullException.ThrowIfNull(action);
        return action is { IsAttack: true, IsSpell: false } && combatant.Turn.AttacksLeft > 0;
    }

    public static bool IsHelpful(ActionDefinition action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return action.Healing is not null || (!action.IsAttack && action.Save is null && action.Damage.Count == 0);
    }

    private static ActionOption Describe(Battle battle, Board board, Combatant combatant, ActionDefinition action)
    {
        if (action.IsSelfOnly && action.Area is null)
        {
            var blocked = Obstacle(battle, combatant, action);
            return new ActionOption(action, blocked is null, blocked ?? string.Empty, [combatant.Id]);
        }

        var reach = action.LongRangeFeet ?? action.RangeFeet;
        var targets = battle.Combatants
            .Where(c => !c.IsDead && !c.IsHidden)
            .Where(c => IsHelpful(action) ? !Board.AreHostile(c, combatant) : c.Id != combatant.Id && c.Side != combatant.Side)
            .Where(c => board.DistanceFeet(combatant, c) <= reach)
            .Select(c => c.Id)
            .ToList();
        var obstacle = Obstacle(battle, combatant, action);
        if (obstacle is null && targets.Count == 0 && action.Area is null && !IsHelpful(action))
        {
            obstacle = "nobody in reach";
        }

        return new ActionOption(action, obstacle is null, obstacle ?? string.Empty, targets);
    }
}
