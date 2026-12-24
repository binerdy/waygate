using Waygate.Core.Catalog;

namespace Waygate.App.Controls;

public sealed class TokenDroppedEventArgs(string tokenId, Cell cell) : EventArgs
{
    public string TokenId { get; } = tokenId;

    public Cell Cell { get; } = cell;
}
