namespace Waygate.Core.Catalog;

public sealed record MapGrid
{
    public double CellSize { get; init; } = 64;

    public double OffsetX { get; init; }

    public double OffsetY { get; init; }

    public int Columns { get; init; } = 24;

    public int Rows { get; init; } = 16;

    public int FeetPerCell { get; init; } = 5;

    public bool IsVisible { get; init; } = true;

    public bool Contains(Cell cell, int size = 1) => cell.X >= 0 && cell.Y >= 0 && cell.X + size <= this.Columns && cell.Y + size <= this.Rows;
}
