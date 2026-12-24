namespace Waygate.Core.Characters;

public sealed record ReviewComment
{
    public string Id { get; init; } = Ids.New();

    public string Topic { get; init; } = string.Empty;

    public string Text { get; init; } = string.Empty;

    public string Reply { get; init; } = string.Empty;

    public bool IsResolved { get; init; }
}
