using Waygate.Core.Catalog;

namespace Waygate.App.Controls;

public sealed class CellEventArgs(Cell cell) : EventArgs
{
    public Cell Cell { get; } = cell;
}
