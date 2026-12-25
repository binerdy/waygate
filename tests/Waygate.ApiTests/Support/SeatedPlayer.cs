using System.Collections.Immutable;
using Waygate.Core.Rules;
using Waygate.Core.Table;
using Waygate.Infrastructure.Sessions;
using Waygate.Infrastructure.Storage;

namespace Waygate.ApiTests.Support;

// A player at a table in memory: sees what the hub would send and may do what the hub would allow.
public sealed class SeatedPlayer(TestTable table, string memberId) : IGameSession
{
    private readonly List<Command> commands = [];

    public event EventHandler? Changed;

    public event EventHandler<SignalsEventArgs>? Signalled;

    public CampaignState State => new(table.ViewOf(memberId).ToImmutableDictionary(), table.State.Revision);

    public RulePack Pack => table.Engine.Pack;

    public string? MemberId => memberId;

    public bool IsDungeonMaster => false;

    public IReadOnlyCollection<string> OnlineMemberIds => [memberId];

    public ConnectionStatus Status { get; set; } = ConnectionStatus.Online;

    public IReadOnlyList<Command> Sent => this.commands;

    public Task<CommandOutcome> SendAsync(Command command, CancellationToken cancellationToken = default)
    {
        this.commands.Add(command);
        var outcome = table.Engine.Execute(Actor.Player(memberId), command);
        this.Changed?.Invoke(this, EventArgs.Empty);
        this.Signalled?.Invoke(this, new SignalsEventArgs([]));
        return Task.FromResult(outcome);
    }

    public Task<PictureContent?> GetPictureAsync(string pictureId, CancellationToken cancellationToken = default) => Task.FromResult<PictureContent?>(null);

    public Task<string> AddPictureAsync(byte[] content, string name, IReadOnlyList<string> tags, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
