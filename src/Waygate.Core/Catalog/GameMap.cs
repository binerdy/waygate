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

    public bool HasFog { get; init; }

    // Only counts while there is fog; everything else is dark for the players, also what lies outside of the grid.
    public IReadOnlyList<Cell> Uncovered { get; init; } = [];
}
