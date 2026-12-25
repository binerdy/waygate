namespace Waygate.Core.Rules;

public static class ActionKinds
{
    public static bool Fits(this Trigger trigger, ActionDefinition? action)
    {
        ArgumentNullException.ThrowIfNull(trigger);
        return trigger.Kinds.Count == 0 || (action is not null && trigger.Kinds.All(action.Is));
    }

    public static bool Is(this ActionDefinition action, AttackKind kind)
    {
        ArgumentNullException.ThrowIfNull(action);
        return kind switch
        {
            AttackKind.Melee => action is { IsAttack: true, IsRanged: false },
            AttackKind.Ranged => action is { IsAttack: true, IsRanged: true },
            AttackKind.Weapon => action is { IsAttack: true, IsSpell: false },
            AttackKind.Spell => action.IsSpell,
            AttackKind.Precise => action.IsPrecise,
            AttackKind.Strength => action.UsesStrength,
            AttackKind.Unarmed => action.IsUnarmedStrike,
            _ => false,
        };
    }
}
