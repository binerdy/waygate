namespace Waygate.Infrastructure.Ai;

public sealed class ProposedEventArgs(string proposalId) : EventArgs
{
    public string ProposalId { get; } = proposalId;
}
