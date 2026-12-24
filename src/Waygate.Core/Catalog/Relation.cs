namespace Waygate.Core.Catalog;

public sealed record Relation
{
    public string Id { get; init; } = Ids.New();

    public required string TargetId { get; init; }

    public string Label { get; init; } = string.Empty;
}
