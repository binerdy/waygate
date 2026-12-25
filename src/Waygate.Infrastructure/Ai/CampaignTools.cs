using Microsoft.Extensions.AI;
using Waygate.Infrastructure.Sessions;

namespace Waygate.Infrastructure.Ai;

public sealed class CampaignTools
{
    private const string ProposalPrefix = "propose_";

    // Players propose only when there is a place where their suggestions wait.
    public CampaignTools(IGameSession session, SuggestionBox? suggestions = null, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        IEnumerable<AIFunction> reading = [.. new CatalogTools(session).Functions, .. new TableTools(session).Functions, .. new RuleTools(session).Functions, .. new NoteTools(session).Functions];
        var clock = timeProvider ?? TimeProvider.System;
        this.Functions = session.IsDungeonMaster
            ? [.. reading, .. new ProposalTools(session, clock, Announce).Functions, .. new BattleProposalTools(session, clock, Announce).Functions]
            : [.. reading, .. ForPlayers(session, suggestions, Announce)];

        void Announce(string id) => this.Proposed?.Invoke(this, new ProposedEventArgs(id));
    }

    public event EventHandler<ProposedEventArgs>? Proposed;

    public IReadOnlyList<AIFunction> Functions { get; }

    internal static bool IsReadOnly(AIFunction function) => !function.Name.StartsWith(ProposalPrefix, StringComparison.Ordinal);

    private static IEnumerable<AIFunction> ForPlayers(IGameSession session, SuggestionBox? suggestions, Action<string> proposed)
    {
        if (suggestions is null)
        {
            return [];
        }

        var desk = new PlayerDesk(session, suggestions, proposed);
        return [.. new HeroTools(desk).Functions, .. new NoteProposalTools(desk).Functions, .. new TurnTools(desk).Functions, .. new TrackingTools(desk).Functions];
    }
}
