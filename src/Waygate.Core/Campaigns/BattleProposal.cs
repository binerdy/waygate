using Waygate.Core.Battles;

namespace Waygate.Core.Campaigns;

public sealed record BattleProposal : Document
{
    public string Reason { get; init; } = string.Empty;

    public required Battle Battle { get; init; }

    public DateTimeOffset At { get; init; }
}
