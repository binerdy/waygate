namespace Waygate.App.Controls;

public sealed class NodeEventArgs(string nodeId) : EventArgs
{
    public string NodeId { get; } = nodeId;
}
