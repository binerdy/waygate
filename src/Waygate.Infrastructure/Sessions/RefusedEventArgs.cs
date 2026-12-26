using Waygate.Core.Table;

namespace Waygate.Infrastructure.Sessions;

public sealed class RefusedEventArgs(Command? command, string message) : EventArgs
{
    // Nothing for a picture, which is no command.
    public Command? Command { get; } = command;

    public string Message { get; } = message;
}
