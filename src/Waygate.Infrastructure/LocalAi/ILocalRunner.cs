namespace Waygate.Infrastructure.LocalAi;

internal interface ILocalRunner
{
    Task<bool> CanRunAsync(string program, CancellationToken cancellationToken);

    Task<ILocalServer> StartAsync(LocalUse use, string program, IEnumerable<string> arguments, string runFolder, CancellationToken cancellationToken);
}
