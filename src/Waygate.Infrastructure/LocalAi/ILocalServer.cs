namespace Waygate.Infrastructure.LocalAi;

internal interface ILocalServer : IDisposable
{
    LocalUse Use { get; }

    Uri Address { get; }

    string Key { get; }

    bool IsRunning { get; }
}
