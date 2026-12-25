using Waygate.Core.Rules;

namespace Waygate.Core.Battles;

// Spell slots, limited uses and carried things of whoever acts.
public interface IPurse
{
    int LevelFor(Combatant combatant, ActionDefinition action, int wanted);

    bool CanPay(Combatant combatant, ActionDefinition action, int level);

    void Pay(Combatant combatant, ActionDefinition action, int level);
}
