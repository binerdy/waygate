using System.Collections.Concurrent;
using Waygate.Core.Campaigns;
using Waygate.Core.Table;
using Waygate.Infrastructure.Hosting;
using Waygate.Infrastructure.Sessions;
using Waygate.Infrastructure.Storage;

namespace Waygate.ApiTests.Support;

// A real hub on a real port with real clients and files.
public sealed class HostedTable : IAsyncDisposable
{
    private static readonly ConcurrentDictionary<string, string> Keys = new();

    private readonly TempDirectory files = new();
    private readonly List<RemoteSession> players = [];

    public CampaignSession Session { get; private set; } = null!;

    public HubHost Hub { get; private set; } = null!;

    internal PaleFog Fog { get; } = new();

    public static byte[] Pixel() => Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    public static PlayerIdentity Identity(string name) => new($"member{name}00000000", Keys.GetOrAdd(name, _ => PlayerKey.New()), name, "arcane");

    public static async Task<HostedTable> StartAsync()
    {
        var table = new HostedTable();
        table.OpenSession();
        await table.Session.SendAsync(new PutDocument(new CampaignInfo { Name = "Hosted" }));
        await table.Session.SendAsync(new PutDocument(TestTable.Hero("anna", null, "fighter")));
        await table.Session.SendAsync(new PutDocument(TestTable.Hero("ben", null, "mage")));
        await table.HostAsync();
        return table;
    }

    public static async Task WaitAsync(Func<bool> condition, string what)
    {
        // A slow machine misses several attempts to reconnect, and the pause between them grows to 15 seconds.
        for (var i = 0; i < 2400; i++)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(25);
        }

        Assert.Fail($"Timed out waiting for: {what}");
    }

    public void OpenSession() => this.Session = new CampaignSession(CampaignStore.Open(this.files.Combine("campaign.waygate")), TestPack.Create(), TimeProvider.System);

    public async Task HostAsync(int port = 0) => this.Hub = await HubHost.StartAsync(this.Session, port, isLocalOnly: true, fogPainter: this.Fog);

    public string PathOf(string name) => this.files.Combine(name);

    public Invitation Invite(string? secret = null) => new("Hosted", [$"http://127.0.0.1:{this.Hub.Port}"], secret ?? this.Hub.InviteSecret);

    public RemoteSession Player(string name, string? secret = null, PlayerIdentity? identity = null)
    {
        var player = new RemoteSession(CampaignStore.Open(this.files.Combine($"{name}-{this.players.Count}.waygate")), identity ?? Identity(name), this.Invite(secret));
        this.players.Add(player);
        return player;
    }

    public async Task<RemoteSession> JoinAsync(string name, string characterId)
    {
        var player = this.Player(name);
        Assert.True(await player.ConnectAsync());
        await this.Session.SendAsync(new ApproveMember(player.MemberId!, true));
        await WaitAsync(() => player.Status == ConnectionStatus.Online && player.State.Documents.Count > 0, $"{name} online");
        Assert.Null((await player.SendAsync(new ClaimCharacter(characterId))).Error);
        await WaitAsync(() => player.State.Get<Core.Characters.Character>(characterId)?.MemberId == player.MemberId, $"{name} has {characterId}");
        return player;
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var player in this.players)
        {
            await player.DisposeAsync();
        }

        await this.Hub.DisposeAsync();
        await this.Session.DisposeAsync();
        this.files.Dispose();
    }
}
