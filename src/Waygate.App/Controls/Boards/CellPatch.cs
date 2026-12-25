using SkiaSharp;
using Waygate.Core.Catalog;

namespace Waygate.App.Controls.Boards;

internal sealed class CellPatch(IReadOnlyCollection<Cell> cells)
{
    private readonly Lazy<SKPath> traced = new(() => CellOutline.Trace(cells));

    private readonly Lazy<HashSet<Cell>> known = new(() => [.. cells]);

    public static CellPatch Empty { get; } = new([]);

    public IReadOnlyCollection<Cell> Cells => cells;

    public SKPath Outline => this.traced.Value;

    public bool IsEmpty => cells.Count == 0;

    public bool Has(Cell? cell) => cell is { } at && this.known.Value.Contains(at);
}
