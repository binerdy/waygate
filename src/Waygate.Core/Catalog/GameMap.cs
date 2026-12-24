using Waygate.Core.Campaigns;

namespace Waygate.Core.Catalog;

public sealed record GameMap : Document
{
    public string Name { get; init; } = string.Empty;

    public string? PictureId { get; init; }

    public MapGrid Grid { get; init; } = new();

    public IReadOnlyList<MapMarker> Markers { get; init; } = [];

    public IReadOnlyList<Cell> Walls { get; init; } = [];

    public IReadOnlyList<Cell> DifficultTerrain { get; init; } = [];
}
