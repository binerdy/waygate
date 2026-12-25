using Waygate.Core;
using Waygate.Core.Table;
using Waygate.Infrastructure.Sessions;

namespace Waygate.Infrastructure.Ai;

public sealed class SuggestionBox
{
    private const int Most = 30;

    private readonly Lock gate = new();

    public event EventHandler? Changed;

    public IReadOnlyList<Suggestion> Open { get; private set; } = [];

    // Stops at the first refusal; the suggestion then stays, so that it can be tried again.
    public async Task<CommandOutcome> AcceptAsync(IGameSession session, string id, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (this.Open.FirstOrDefault(s => s.Id == id) is not { } suggestion)
        {
            return CommandOutcome.Rejected("This no longer exists.");
        }

        var outcome = new CommandOutcome(null, [], null, null);
        foreach (var command in suggestion.Commands(session))
        {
            outcome = await session.SendAsync(command with { CommandId = Ids.New() }, cancellationToken);
            if (!outcome.IsAccepted)
            {
                return outcome;
            }
        }

        this.Discard(id);
        return outcome;
    }

    public void Discard(string id) => this.Keep(s => s.Id != id);

    public void Tidy(CampaignState state) => this.Keep(s => s.StillFits(state));

    internal void Put(Suggestion suggestion, string? replacedId = null)
    {
        lock (this.gate)
        {
            this.Open = [.. this.Open.Where(s => s.Id != replacedId).TakeLast(Most - 1), suggestion];
        }

        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Keep(Func<Suggestion, bool> isKept)
    {
        lock (this.gate)
        {
            var kept = this.Open.Where(isKept).ToList();
            if (kept.Count == this.Open.Count)
            {
                return;
            }

            this.Open = kept;
        }

        this.Changed?.Invoke(this, EventArgs.Empty);
    }
}
