using Waygate.Core.Catalog;

namespace Waygate.App.Controls;

public sealed class CellsEventArgs(IReadOnlyCollection<Cell> cells) : EventArgs
{
    public IReadOnlyCollection<Cell> Cells { get; } = cells;
}
