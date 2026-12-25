using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;
using Waygate.Core.Campaigns;
using Waygate.Core.Dice;
using Waygate.Core.Table;
using Waygate.Infrastructure.Sessions;

namespace Waygate.Infrastructure.Hosting;

// Knows who sits at the table and sends each of them only what PlayerView allows.
public sealed class TableService : IDisposable
{
    internal static readonly HashSet<Type> PlayerCommands =
    [
        typeof(ChooseDiceSkin), typeof(ChooseAvatar), typeof(ClaimCharacter), typeof(RollAbilityScores), typeof(SaveCharacter), typeof(SubmitCharacter), typeof(SaveHeroChange), typeof(DropHeroChange), typeof(RollHitPoints), typeof(TrackCharacter), typeof(UseAbility), typeof(HandOver), typeof(LeaveCharacter),
        typeof(RollCheck), typeof(TurnCheck), typeof(SuggestWay), typeof(RollDice), typeof(SaveNote), typeof(RemoveNote), typeof(RollInitiative), typeof(MoveCombatant), typeof(UseAction), typeof(AnswerReaction), typeof(RollDeathSave), typeof(EndTurn),
    ];

    private readonly IHubContext<TableHub, ITableClient> hub;
    private readonly ConcurrentDictionary<string, Seat> seats = new();

    public TableService(CampaignSession session, IHubContext<TableHub, ITableClient> hub, HubOptionsSnapshot options)
    {
        ArgumentNullException.ThrowIfNull(session);
        this.Session = session;
        this.hub = hub;
        this.Options = options;
        this.Session.Committed += this.OnCommitted;
    }

    public HubOptionsSnapshot Options { get; }

    public CampaignSession Session { get; }

    public async Task<JoinResponse> JoinAsync(string connectionId, JoinRequest request, string? challenge, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!Secrets.Matches(request.InviteSecret ?? string.Empty, Secrets.Hash(this.Options.InviteSecret)))
        {
            return Refused("This invitation is not valid any more.");
        }

        if (string.IsNullOrWhiteSpace(request.Name) || !IsId(request.MemberId))
        {
            return Refused("A name is needed to join.");
        }

        if (request.PublicKey is not { } publicKey || challenge is null)
        {
            return Refused("Your Dungeon Master has a newer Waygate than you. Restart yours, so that it updates.");
        }

        var known = this.Session.State.Documents.GetValueOrDefault(request.MemberId);
        var statement = JoinProof.Statement(challenge, this.Options.InviteSecret, request.MemberId, publicKey);
        if (!JoinProof.IsSignedBy(publicKey, statement, request.Signature) || (known is not null && !(known is Member existing && IsOwner(existing, publicKey, statement, request.OldProof))))
        {
            return Refused("This player identity belongs to someone else.");
        }

        var skin = DiceSkin.Find(request.DiceSkinId).Id;
        if (known is not Member same || same.Name != request.Name || same.DiceSkinId != skin || same.PublicKey != publicKey)
        {
            var outcome = await this.Session.ExecuteAsync(Actor.DungeonMaster, new RegisterMember(request.MemberId, request.Name.Trim(), publicKey, skin), cancellationToken);
            if (outcome.Error is { } error)
            {
                return Refused(error);
            }
        }

        var member = this.Session.State.Get<Member>(request.MemberId)!;
        var seat = this.seats.GetOrAdd(connectionId, id => new Seat(this.hub.Clients.Client(id), member.Id, AppVersion.Clean(request.AppVersion)));
        if (seat.MemberId != member.Id)
        {
            return Refused("This connection already belongs to another player.");
        }

        if (cancellationToken.IsCancellationRequested)
        {
            // The connection may have ended before it had a seat to leave.
            this.Leave(connectionId);
            return Refused("The connection was lost.");
        }

        this.AnnouncePresence();
        if (member.IsApproved)
        {
            seat.Welcome(this.Session.State);
        }

        var info = this.Session.State.Info;
        return new JoinResponse(true, member.IsApproved, null, info.Name, this.Options.CampaignId, this.Options.PackVersion, AppVersion.Current);

        static JoinResponse Refused(string error) => new(false, false, error, string.Empty, string.Empty, string.Empty);
    }

    public void Leave(string connectionId)
    {
        if (this.seats.TryRemove(connectionId, out _))
        {
            this.AnnouncePresence();
        }
    }

    public async Task<SubmitResponse> SubmitAsync(string connectionId, Command command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (this.ApprovedMember(connectionId) is not { } member)
        {
            return new SubmitResponse("The Dungeon Master has not let you in yet.", null);
        }

        if (!PlayerCommands.Contains(command.GetType()))
        {
            return new SubmitResponse("Only the Dungeon Master can do this.", null);
        }

        var outcome = await this.Session.ExecuteAsync(Actor.Player(member.Id), command, cancellationToken);
        return new SubmitResponse(outcome.Error, outcome.CreatedId);
    }

    public string? PictureToken(string connectionId) => this.ApprovedMember(connectionId) is null ? null : this.seats[connectionId].PictureToken;

    public Member? MemberFor(string? pictureToken)
    {
        var seat = this.seats.Values.FirstOrDefault(s => s.PictureToken == pictureToken);
        return seat is not null && this.Session.State.Get<Member>(seat.MemberId) is { IsApproved: true } member ? member : null;
    }

    public void Dispose() => this.Session.Committed -= this.OnCommitted;

    private static bool IsId(string? text) => text is { Length: >= 8 and <= 64 } && text.All(char.IsAsciiLetterOrDigit);

    private static bool IsOwner(Member member, string publicKey, byte[] statement, string? oldProof) =>
        member.PublicKey.Length > 0 ? member.PublicKey == publicKey : JoinProof.IsFromOldSecret(statement, member.SecretHash, oldProof);

    private Member? ApprovedMember(string connectionId) =>
        this.seats.TryGetValue(connectionId, out var seat) && this.Session.State.Get<Member>(seat.MemberId) is { IsApproved: true } member ? member : null;

    private void OnCommitted(object? sender, RevisionEventArgs e)
    {
        foreach (var seat in this.seats.Values)
        {
            seat.Update(this.Session.State, e.Outcome.Signals);
        }

        var decided = (e.Outcome.Revision?.Changes ?? [])
            .Where(c => c.Before is Member before && before.IsApproved != (c.After is Member { IsApproved: true }))
            .ToDictionary(c => c.DocumentId, c => c.After is Member { IsApproved: true });
        foreach (var seat in this.seats.Values.Where(s => decided.ContainsKey(s.MemberId)))
        {
            seat.Approval(decided[seat.MemberId]);
        }
    }

    private void AnnouncePresence()
    {
        var versions = this.seats.Values.GroupBy(s => s.MemberId).ToDictionary(g => g.Key, g => g.Last().Version);
        IReadOnlyList<string> online = [.. versions.Keys];
        this.Session.SetOnline(versions);
        foreach (var seat in this.seats.Values.Where(s => this.Session.State.Get<Member>(s.MemberId) is { IsApproved: true }))
        {
            seat.Presence(online);
        }
    }
}
