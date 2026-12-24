using Waygate.Core.Rules;
using Waygate.Core.Table;
using Waygate.Infrastructure.Storage;

namespace Waygate.Infrastructure.Sessions;

// What the screens work with. The Dungeon Master talks to the engine directly, players through the hub.
public interface IGameSession : IAsyncDisposable
{
    event EventHandler? Changed;

    event EventHandler<SignalsEventArgs>? Signalled;

    CampaignState State { get; }

    RulePack Pack { get; }

    string? MemberId { get; }

    bool IsDungeonMaster { get; }

    IReadOnlyCollection<string> OnlineMemberIds { get; }

    ConnectionStatus Status { get; }

    Task<CommandOutcome> SendAsync(Command command, CancellationToken cancellationToken = default);

    Task<PictureContent?> GetPictureAsync(string pictureId, CancellationToken cancellationToken = default);

    Task<string> AddPictureAsync(byte[] content, string name, IReadOnlyList<string> tags, CancellationToken cancellationToken = default);
}
