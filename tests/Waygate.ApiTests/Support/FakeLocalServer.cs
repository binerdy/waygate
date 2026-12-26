using Waygate.Infrastructure.LocalAi;

namespace Waygate.ApiTests.Support;

internal sealed class FakeLocalServer(LocalUse use, string program, IReadOnlyList<string> arguments) : ILocalServer
{
    public LocalUse Use => use;

    public string Program => program;

    public IReadOnlyList<string> Arguments => arguments;

    public Uri Address { get; } = new("http://127.0.0.1:4711/", UriKind.Absolute);

    public string Key => "key-of-" + use;

    public bool IsRunning { get; private set; } = true;

    public void Dispose() => this.IsRunning = false;
}
