using Waygate.Core.Rules;

namespace Waygate.Core.Battles;

public sealed record PendingReaction
{
    public string Id { get; init; } = Ids.New();

    public Moment Moment { get; init; }

    public required string ReactorId { get; init; }

    public required string SourceId { get; init; }

    // Ids of the triggers on offer; those that answer with an attack add its id: "trigger/attack".
    public IReadOnlyList<string> ActionIds { get; init; } = [];

    public Occasion? About { get; init; }
}
