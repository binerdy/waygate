namespace Waygate.Core.Table;

// The Dungeon Master's quick edits during a battle; only the values that are set change.
public sealed record ChangeCombatant(string BattleId, string CombatantId) : Command
{
    public string? Name { get; init; }

    public int? HitPointChange { get; init; }

    public int? HitPoints { get; init; }

    public int? MaxHitPoints { get; init; }

    public int? ArmorClass { get; init; }

    public int? Initiative { get; init; }

    public bool? IsHidden { get; init; }

    public bool? IsDead { get; init; }

    public bool RestoresTurn { get; init; }

    public bool TakesTurnNow { get; init; }

    public bool LeavesBattle { get; init; }

    public IReadOnlyList<string>? Conditions { get; init; }
}
