using Microsoft.AspNetCore.SignalR;
using Waygate.Core.Table;

namespace Waygate.Infrastructure.Hosting;

public sealed class TableHub(TableService table) : Hub<ITableClient>
{
    public const string Path = "/table";

    private const string ChallengeItem = "challenge";

    public string Challenge()
    {
        var challenge = Secrets.New();
        this.Context.Items[ChallengeItem] = challenge;
        return challenge;
    }

    public Task<JoinResponse> Join(JoinRequest request)
    {
        this.Context.Items.Remove(ChallengeItem, out var challenge);
        return table.JoinAsync(this.Context.ConnectionId, request, challenge as string, this.Context.ConnectionAborted);
    }

    public Task<SubmitResponse> Submit(Command command) => table.SubmitAsync(this.Context.ConnectionId, command, this.Context.ConnectionAborted);

    // A separate short-lived token, because pictures travel over plain HTTP requests.
    public string? PictureToken() => table.PictureToken(this.Context.ConnectionId);

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        table.Leave(this.Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }
}
