namespace Waygate.App.Services;

public sealed class OpenedEventArgs(string id) : EventArgs
{
    public string Id { get; } = id;
}
