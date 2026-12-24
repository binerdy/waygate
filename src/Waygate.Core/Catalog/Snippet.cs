namespace Waygate.Core.Catalog;

public sealed record Snippet
{
    public string Id { get; init; } = Ids.New();

    public string Title { get; init; } = string.Empty;

    public string Text { get; init; } = string.Empty;
}
