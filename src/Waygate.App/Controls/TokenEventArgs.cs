namespace Waygate.App.Controls;

public sealed class TokenEventArgs(string tokenId, bool isAdding) : EventArgs
{
    public string TokenId { get; } = tokenId;

    public bool IsAdding { get; } = isAdding;
}
