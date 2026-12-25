namespace Waygate.Core.Campaigns;

// What happened on one evening, in the words of the Dungeon Master.
public sealed record SessionRecord : Document
{
    public DateOnly Day { get; init; }

    public string Title { get; init; } = string.Empty;

    public string Text { get; init; } = string.Empty;

    public bool IsPublished { get; init; }

    public DateTimeOffset? PublishedAt { get; init; }
}
