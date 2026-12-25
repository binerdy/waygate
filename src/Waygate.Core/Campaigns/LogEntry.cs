using Waygate.Core.Dice;

namespace Waygate.Core.Campaigns;

public sealed record LogEntry : Document
{
    public DateTimeOffset At { get; init; }

    public LogKind Kind { get; init; }

    public string Text { get; init; } = string.Empty;

    public DiceRoll? Roll { get; init; }

    public string? EntryId { get; init; }

    public string? SnippetId { get; init; }

    public string? PictureId { get; init; }

    public IReadOnlyList<string> CharacterIds { get; init; } = [];

    public bool IsForEveryone { get; init; }

    // Only in a player's copy, which names nobody else.
    public bool IsForOthersToo { get; init; }
}
