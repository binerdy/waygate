using Waygate.Core.Rules;

namespace Waygate.Core.Battles;

public sealed class EndlessPurse : IPurse
{
    public static EndlessPurse Instance { get; } = new();

    public int LevelFor(Combatant combatant, ActionDefinition action, int wanted)
    {
        ArgumentNullException.ThrowIfNull(action);
        return Math.Max(action.SpellLevel, wanted);
    }

    public bool CanPay(Combatant combatant, ActionDefinition action, int level) => true;

    public void Pay(Combatant combatant, ActionDefinition action, int level)
    {
    }
}
