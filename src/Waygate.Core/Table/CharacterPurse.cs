using Waygate.Core.Battles;
using Waygate.Core.Rules;

namespace Waygate.Core.Table;

internal sealed class CharacterPurse(CommandContext context) : IPurse
{
    public int LevelFor(Combatant combatant, ActionDefinition action, int wanted) => Expenses.LevelFor(context, combatant.CharacterId, action, wanted);

    public bool CanPay(Combatant combatant, ActionDefinition action, int level) => Expenses.Lack(context, combatant.CharacterId, action, level) is null;

    public void Pay(Combatant combatant, ActionDefinition action, int level) => Expenses.Spend(context, combatant.CharacterId, action, level);
}
