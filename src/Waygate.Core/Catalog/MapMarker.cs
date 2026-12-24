namespace Waygate.Core.Catalog;

public sealed record MapMarker
{
    public string Id { get; init; } = Ids.New();

    public string Label { get; init; } = string.Empty;

    public string Icon { get; init; } = "📍";

    public string Color { get; init; } = "#C9A227";

    public Cell Cell { get; init; }

    public int Size { get; init; } = 1;

    public bool IsHidden { get; init; }

    // A character, catalog entry or nothing.
    public string? TargetId { get; init; }
}
