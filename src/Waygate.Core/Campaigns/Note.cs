namespace Waygate.Core.Campaigns;

public sealed record Note : Document
{
    // Null for the Dungeon Master's own notes.
    public string? CharacterId { get; init; }

    public string Title { get; init; } = string.Empty;

    public string Text { get; init; } = string.Empty;

    public DateTimeOffset UpdatedAt { get; init; }

    public bool IsShared { get; init; }
}
