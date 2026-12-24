using Waygate.Core.Table;

namespace Waygate.Infrastructure.Sessions;

public sealed class RevisionEventArgs(CommandOutcome outcome) : EventArgs
{
    public CommandOutcome Outcome { get; } = outcome;
}
