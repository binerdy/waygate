using Waygate.Core;
using Waygate.Infrastructure.LocalAi;

namespace Waygate.ApiTests.Support;

internal sealed class FakeLocalRunner : ILocalRunner
{
    public List<FakeLocalServer> Started { get; } = [];

    public string Broken { get; set; } = "none";

    public string NotStarting { get; set; } = "none";

    public Task<bool> CanRunAsync(string program, CancellationToken cancellationToken) => Task.FromResult(!program.Contains(this.Broken, StringComparison.Ordinal));

    public Task<ILocalServer> StartAsync(LocalUse use, string program, IEnumerable<string> arguments, string runFolder, CancellationToken cancellationToken)
    {
        if (program.Contains(this.NotStarting, StringComparison.Ordinal))
        {
            throw new RuleException("It did not start.");
        }

        this.Started.Add(new FakeLocalServer(use, program, [.. arguments]));
        return Task.FromResult<ILocalServer>(this.Started[^1]);
    }
}
