namespace Waygate.App.Controls;

public sealed class TokenEventArgs(string tokenId) : EventArgs
{
    public string TokenId { get; } = tokenId;
}
