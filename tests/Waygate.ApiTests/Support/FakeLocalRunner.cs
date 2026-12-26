using Waygate.Core;
using Waygate.Infrastructure.LocalAi;

namespace Waygate.ApiTests.Support;

internal sealed class FakeLocalRunner : ILocalRunner
{
    public List<FakeLocalServer> Started { get; } = [];

    public string Broken { get; set; } = "none";

    public string NotStarting { get; set; } = "none";

    // The random name of the test folder may contain a version such as "b2", so only whole folder names count.
    public static string[] FoldersOf(string program) => program.Split(Path.DirectorySeparatorChar);

    public Task<bool> CanRunAsync(string program, CancellationToken cancellationToken) => Task.FromResult(!FoldersOf(program).Contains(this.Broken));

    public Task<ILocalServer> StartAsync(LocalUse use, string program, IEnumerable<string> arguments, string runFolder, CancellationToken cancellationToken)
    {
        if (FoldersOf(program).Contains(this.NotStarting))
        {
            throw new RuleException("It did not start.");
        }

        this.Started.Add(new FakeLocalServer(use, program, [.. arguments]));
        return Task.FromResult<ILocalServer>(this.Started[^1]);
    }
}
