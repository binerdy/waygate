using Waygate.Core;
using Waygate.Core.Characters;
using Waygate.Core.Table;
using Waygate.Infrastructure.Sessions;

namespace Waygate.Infrastructure.Ai;

// Something the assistant prepared for a player. It stays on their computer until they accept it.
public sealed record Suggestion
{
    public string Id { get; init; } = Ids.New();

    public SuggestionTopic Topic { get; init; }

    public required string Title { get; init; }

    public string Reason { get; init; } = string.Empty;

    public IReadOnlyList<HeroDifference> Changes { get; init; } = [];

    public IReadOnlyList<SuggestionDetail> Details { get; init; } = [];

    public string Text { get; init; } = string.Empty;

    // Goes to the Dungeon Master for review as soon as it is accepted.
    public bool IsSent { get; init; }

    // A hero in play stays as it is; the changes wait until the player sends them.
    public bool IsDraft { get; init; }

    // Only for notes.
    public bool IsShared { get; init; }

    public bool IsRemoval { get; init; }

    public required Func<IGameSession, IReadOnlyList<Command>> Commands { get; init; }

    internal HeroPlan? Hero { get; init; }

    internal Func<CampaignState, bool> StillFits { get; init; } = _ => true;
}
