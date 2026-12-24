namespace Waygate.Infrastructure.Sessions;

public enum ConnectionStatus
{
    Offline,
    Connecting,
    WaitingForApproval,
    Online,
}
