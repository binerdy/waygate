using System.Text.Json;
using Waygate.Core;
using Waygate.Core.Campaigns;
using Waygate.Core.Table;

namespace Waygate.Infrastructure.Hosting;

// Sends to one player. While a send is running only the newest state is kept, so a slow line costs neither the others nor memory.
internal sealed class Seat(ITableClient client, string memberId, string version)
{
    private const int MaxWaitingSignals = 200;

    private readonly Lock gate = new();
    private Dictionary<string, Document> source = [];
    private Dictionary<string, string> sent = [];
    private bool hasSnapshot;

    private CampaignState newest = CampaignState.Empty;
    private CampaignState? waitingState;
    private List<TableSignal> waitingSignals = [];
    private IReadOnlyList<string>? waitingPresence;
    private bool? waitingApproval;
    private bool isSnapshotWanted;
    private bool isSending;

    public string MemberId { get; } = memberId;

    public string Version { get; } = version;

    public string PictureToken { get; } = Guid.NewGuid().ToString("N");

    public void Update(CampaignState state, IReadOnlyList<TableSignal> signals)
    {
        // Judged by the state they belong to: what was secret then must not slip out because it is known now.
        var visible = signals.Count > 0 && IsApproved(state, this.MemberId) ? new PlayerView(state, this.MemberId).Signals(signals) : [];
        this.Post(() =>
        {
            this.newest = state.Revision >= this.newest.Revision ? state : this.newest;
            this.waitingState = this.newest;
            this.waitingSignals.AddRange(visible);
            this.waitingSignals.RemoveRange(0, Math.Max(0, this.waitingSignals.Count - MaxWaitingSignals));
        });
    }

    public void Welcome(CampaignState state)
    {
        this.Post(() => this.isSnapshotWanted = true);
        this.Update(state, []);
    }

    public void Presence(IReadOnlyList<string> memberIds) => this.Post(() => this.waitingPresence = memberIds);

    public void Approval(bool isApproved) => this.Post(() => this.waitingApproval = isApproved);

    private static bool IsApproved(CampaignState state, string memberId) => state.Get<Member>(memberId) is { IsApproved: true };

    private void Post(Action change)
    {
        lock (this.gate)
        {
            change();
            if (this.isSending)
            {
                return;
            }

            this.isSending = true;
        }

        _ = Task.Run(this.SendAllAsync);
    }

    private async Task SendAllAsync()
    {
        while (true)
        {
            CampaignState? state;
            List<TableSignal> signals;
            IReadOnlyList<string>? presence;
            bool? approval;
            lock (this.gate)
            {
                (state, signals, presence, approval) = (this.waitingState, this.waitingSignals, this.waitingPresence, this.waitingApproval);
                if (state is null && presence is null && approval is null)
                {
                    this.isSending = false;
                    return;
                }

                (this.waitingState, this.waitingSignals, this.waitingPresence, this.waitingApproval) = (null, [], null, null);
                this.hasSnapshot &= !this.isSnapshotWanted;
                this.isSnapshotWanted = false;
            }

            await this.SendAsync(state, signals, presence, approval).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    private async Task SendAsync(CampaignState? state, IReadOnlyList<TableSignal> signals, IReadOnlyList<string>? presence, bool? approval)
    {
        if (state is not null && !IsApproved(state, this.MemberId))
        {
            this.hasSnapshot = false;
        }
        else if (state is not null)
        {
            var update = this.Difference(state, signals);
            if (update.IsComplete || update.Changed.Count > 0 || update.Removed.Count > 0 || update.Signals.Count > 0)
            {
                await client.Update(update);
            }
        }

        if (presence is not null)
        {
            await client.Presence(presence);
        }

        if (approval is { } isApproved)
        {
            await client.Approval(isApproved);
        }
    }

    private TableUpdate Difference(CampaignState state, IReadOnlyList<TableSignal> signals)
    {
        var isComplete = !this.hasSnapshot;
        if (isComplete)
        {
            this.source = [];
            this.sent = [];
        }

        var visible = new PlayerView(state, this.MemberId).Documents();
        var nowSent = new Dictionary<string, string>();
        var nowSource = new Dictionary<string, Document>();
        var changed = new List<Document>();
        foreach (var (id, document) in visible)
        {
            nowSource[id] = document;
            if (this.source.TryGetValue(id, out var before) && ReferenceEquals(before, document))
            {
                nowSent[id] = this.sent[id];
                continue;
            }

            var json = JsonSerializer.Serialize(document, WaygateJson.Options);
            nowSent[id] = json;
            if (!this.sent.TryGetValue(id, out var known) || known != json)
            {
                changed.Add(document);
            }
        }

        var update = new TableUpdate
        {
            Revision = state.Revision,
            IsComplete = isComplete,
            Changed = changed,
            Removed = [.. this.sent.Keys.Where(k => !visible.ContainsKey(k))],
            Signals = signals,
        };
        this.source = nowSource;
        this.sent = nowSent;
        this.hasSnapshot = true;
        return update;
    }
}
