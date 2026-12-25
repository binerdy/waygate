namespace Waygate.Core.Campaigns;

public sealed record Note : Document
{
    // Null for the Dungeon Master's own notes.
    public string? CharacterId { get; init; }

    public string Title { get; init; } = string.Empty;

    public string Text { get; init; } = string.Empty;

    public DateTimeOffset UpdatedAt { get; init; }

    public bool IsShared { get; init; }

    // A note of the Dungeon Master is part of the campaign unless it is only about this playthrough.
    public bool IsOnlyThisPlaythrough { get; init; }

    // Written for a hero whose player did not get to it.
    public bool IsByDungeonMaster { get; init; }
}
