using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Rules;

namespace Waygate.Core.Battles;

public static class ActionMenu
{
    private const string OfferedLater = "offered when it applies";

    private static readonly string[] Helpless = ["incapacitated", "paralyzed", "petrified", "stunned", "unconscious"];

    public static bool CanAct(Combatant combatant)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        return !combatant.IsDown && !combatant.IsDead && !Helpless.Any(combatant.Has);
    }

    // Works outside a battle as well.
    public static bool IsForAdventures(ActionDefinition action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return action is { IsForRests: false, GrantsAction: false, Trigger: null, IsAttack: false } && (action.Healing is not null || action.Effect is not { EndsWithBattle: true });
    }

    // With the sheet of a hero, actions without a slot or a use left are refused as well.
    public static IReadOnlyList<ActionOption> For(Battle battle, GameMap? map, Combatant combatant, CharacterSheet? sheet = null)
    {
        ArgumentNullException.ThrowIfNull(battle);
        ArgumentNullException.ThrowIfNull(combatant);
        var board = new Board(battle, map);
        return
        [
            .. combatant.Actions.Concat(BasicActions.Standard)
                .Where(a => BasicActions.IsOffered(a, combatant) && !a.IsForRests && (a.Trigger is null || a.Cost == ActionCost.Reaction))
                .Select(a => Describe(battle, board, combatant, a))
                .Where(o => o.Action.Id != BasicActions.Stabilize || o.TargetIds.Count > 0)
                .Select(o => o.IsAvailable && sheet is not null && Exhausted(sheet, o.Action) is { } reason ? o with { IsAvailable = false, Reason = reason } : o),
        ];
    }

    public static string? Exhausted(CharacterSheet sheet, ActionDefinition action)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(action);
        if (action is { IsSpell: true, SpellLevel: > 0 } && !sheet.Slots.Any(s => s.Level >= action.SpellLevel && s.Left > 0))
        {
            return "no spell slot left";
        }

        if (action is { UsesUpItem: true, ItemId: { } itemId } && sheet.Character.Inventory.All(i => !i.Is(itemId) || i.Quantity <= 0))
        {
            return "nothing left of it";
        }

        return action.ResourceId is { } id && sheet.Resources.FirstOrDefault(r => r.Id == id) is { } resource && resource.Left < action.ResourceCost ? "used up until you rest" : null;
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

        if (action.IsForRests)
        {
            return "works while you rest";
        }

        if (action.Trigger is not null && action.Cost != ActionCost.Reaction)
        {
            return OfferedLater;
        }

        if (action.GrantsAction && combatant.Turn.HasAction)
        {
            return "use your action first";
        }

        if (action.IsOffHand && !combatant.Turn.HasAttacked)
        {
            return "attack with your action first";
        }

        return action.Cost switch
        {
            ActionCost.Action when IsFollowUp(combatant, action) => null,
            ActionCost.Action when !combatant.Turn.HasAction => "action already used",
            ActionCost.BonusAction when !combatant.Turn.HasBonusAction => "bonus action already used",
            ActionCost.Reaction when !combatant.HasReaction => "reaction already used",
            ActionCost.Reaction when action.Trigger is not null => OfferedLater,
            _ => null,
        };
    }

    public static bool IsFollowUp(Combatant combatant, ActionDefinition action)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        ArgumentNullException.ThrowIfNull(action);
        return IsAttackAction(action) && combatant.Turn.AttacksLeft > 0;
    }

    // Grabbing and pushing take the place of one attack.
    public static bool IsAttackAction(ActionDefinition action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return action is { IsAttack: true, IsSpell: false } || BasicActions.IsContest(action);
    }

    public static bool IsHelpful(ActionDefinition action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return !BasicActions.IsContest(action) && action.Effect?.DamageFromSource is null && (action.Healing is not null || (!action.IsAttack && action.Save is null && action.Damage.Count == 0 && action.HitPointPool is null));
    }

    private static bool IsFor(ActionDefinition action, Combatant user, Combatant target) => action.Id switch
    {
        _ when action.IsForOthers && (target.Id == user.Id || target.IsDown) => false,
        _ when action.Stabilizes => target is { IsDown: true, IsStable: false },
        BasicActions.Stabilize => target is { IsDown: true, IsStable: false },
        _ => true,
    };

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
            .Where(c => board.DistanceFeet(combatant, c) <= reach && IsFor(action, combatant, c))
            .Select(c => c.Id)
            .ToList();
        var obstacle = Obstacle(battle, combatant, action);
        if (obstacle is null && targets.Count == 0 && action.Area is null && (!IsHelpful(action) || action.Id == BasicActions.Help))
        {
            obstacle = "nobody in reach";
        }

        return new ActionOption(action, obstacle is null, obstacle ?? string.Empty, targets);
    }
}
