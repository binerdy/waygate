namespace Waygate.Core.Table;

// Only the values that are set change.
public sealed record TrackCharacter(string CharacterId) : Command
{
    public int? HitPoints { get; init; }

    public int? TemporaryHitPoints { get; init; }

    public IReadOnlyList<int>? SlotsUsed { get; init; }

    public IReadOnlyDictionary<string, int>? ResourcesUsed { get; init; }

    public IReadOnlyList<string>? Conditions { get; init; }

    public int? HitDiceUsed { get; init; }
}
