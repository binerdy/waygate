using Waygate.Core.Catalog;

namespace Waygate.Core.Table;

public sealed record UseAction(string BattleId, string CombatantId, string ActionId, IReadOnlyList<string> TargetIds) : Command
{
    public Cell? AreaCell { get; init; }

    public int SpellLevel { get; init; }

    public bool IgnoresRules { get; init; }
}
