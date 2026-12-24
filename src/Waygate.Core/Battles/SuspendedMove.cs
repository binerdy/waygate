using Waygate.Core.Catalog;

namespace Waygate.Core.Battles;

public sealed record SuspendedMove(string CombatantId, IReadOnlyList<Cell> Path)
{
    // Whoever let the mover go once is not asked again for the same move.
    public IReadOnlyList<string> PassedIds { get; init; } = [];
}
