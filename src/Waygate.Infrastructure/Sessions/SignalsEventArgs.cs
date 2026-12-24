using Waygate.Core.Table;

namespace Waygate.Infrastructure.Sessions;

public sealed class SignalsEventArgs(IReadOnlyList<TableSignal> signals) : EventArgs
{
    public IReadOnlyList<TableSignal> Signals { get; } = signals;
}
