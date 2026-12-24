using Microsoft.Extensions.AI;
using Waygate.Infrastructure.Sessions;

namespace Waygate.Infrastructure.Ai;

public sealed class CampaignTools
{
    private const string ProposalPrefix = "propose_";

    public CampaignTools(IGameSession session, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        IEnumerable<AIFunction> reading = [.. new CatalogTools(session).Functions, .. new TableTools(session).Functions, .. new RuleTools(session).Functions];
        var clock = timeProvider ?? TimeProvider.System;
        this.Functions = session.IsDungeonMaster
            ? [.. reading, .. new ProposalTools(session, clock, Announce).Functions, .. new BattleProposalTools(session, clock, Announce).Functions]
            : [.. reading];

        void Announce(string id) => this.Proposed?.Invoke(this, new ProposedEventArgs(id));
    }

    public event EventHandler<ProposedEventArgs>? Proposed;

    public IReadOnlyList<AIFunction> Functions { get; }

    internal static bool IsReadOnly(AIFunction function) => !function.Name.StartsWith(ProposalPrefix, StringComparison.Ordinal);
}
