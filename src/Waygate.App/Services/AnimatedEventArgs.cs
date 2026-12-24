using Waygate.Core.Table;

namespace Waygate.App.Services;

public sealed class AnimatedEventArgs(TableSignal signal) : EventArgs
{
    public TableSignal Signal { get; } = signal;
}
