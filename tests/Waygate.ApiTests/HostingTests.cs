using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;
using Waygate.ApiTests.Support;
using Waygate.Core;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Rules;
using Waygate.Core.Table;
using Waygate.Infrastructure.Hosting;
using Waygate.Infrastructure.Sessions;
using Waygate.Infrastructure.Storage;
using Waygate.Infrastructure.Storage.Disk;

namespace Waygate.ApiTests;

public sealed class HostingTests
{
    [Fact]
    public async Task TwoPlayersSeeTheSameThrow()
    {
        await using var table = await HostedTable.StartAsync();
        var anna = await table.JoinAsync("Anna", "anna");
        var ben = await table.JoinAsync("Ben", "ben");
        var seen = new List<(string Who, int Total, int Seed)>();
        anna.Signalled += (_, e) => Note("anna", e);
        ben.Signalled += (_, e) => Note("ben", e);
        table.Session.Signalled += (_, e) => Note("dm", e);

        await table.Session.SendAsync(new CallCheck(new Check { Id = "check", Ability = Ability.Strength, TargetNumber = 10, CharacterIds = ["anna"] }));
        await HostedTable.WaitAsync(() => anna.State.Get<Check>("check") is not null && ben.State.Get<Check>("check") is not null, "the check");
        Assert.NotNull((await ben.SendAsync(new RollCheck("check", "anna"))).Error);
        Assert.Null((await anna.SendAsync(new RollCheck("check", "anna"))).Error);
        await HostedTable.WaitAsync(() => seen.Count == 3, "three throws");

        Assert.Single(seen.Select(s => (s.Total, s.Seed)).Distinct());

        void Note(string who, SignalsEventArgs e)
        {
            lock (seen)
            {
                seen.AddRange(e.Signals.Where(s => s.Throw is not null).Select(s => (who, s.Throw!.Roll.Total, s.Throw.Seed)));
            }
        }
    }

    [Fact]
    public async Task AnAddressThatNeverAnswersDoesNotHoldAnyoneUp()
    {
        await using var table = await HostedTable.StartAsync();
        using var silent = new TcpListener(IPAddress.Loopback, 0);
        silent.Start();
        var invitation = table.Invite();
        invitation = invitation with { Addresses = [$"http://{silent.LocalEndpoint}", .. invitation.Addresses] };
        await using var anna = new RemoteSession(CampaignStore.Open(table.PathOf("slow.waygate")), HostedTable.Identity("Anna"), invitation);

        var watch = Stopwatch.StartNew();
        Assert.True(await anna.ConnectAsync());

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(11), $"It took {watch.Elapsed}.");
        Assert.Equal(ConnectionStatus.WaitingForApproval, anna.Status);
    }

    [Fact]
    public async Task PlayersReadWhoLeadsTheCampaign()
    {
        await using var table = await HostedTable.StartAsync();
        var anna = await table.JoinAsync("Anna", "anna");

        Assert.Null((await table.Session.SendAsync(new IntroduceDungeonMaster(" Robin "))).Error);
        await HostedTable.WaitAsync(() => anna.State.Info.DungeonMaster == "Robin", "the name");

        Assert.NotNull((await anna.SendAsync(new IntroduceDungeonMaster("Anna"))).Error);
        Assert.Equal("Robin", table.Session.State.Info.DungeonMaster);
    }

    [Fact]
    public async Task StrangersStayOutside()
    {
        await using var table = await HostedTable.StartAsync();

        var wrongInvite = table.Player("Eve", secret: "guess");
        await wrongInvite.ConnectAsync();
        Assert.Equal(ConnectionStatus.Offline, wrongInvite.Status);

        var waiting = table.Player("Carl");
        await waiting.ConnectAsync();
        Assert.Equal(ConnectionStatus.WaitingForApproval, waiting.Status);
        Assert.NotNull((await waiting.SendAsync(new ClaimCharacter("anna"))).Error);
        Assert.Empty(waiting.State.Documents);

        var anna = await table.JoinAsync("Anna", "anna");
        var impostor = table.Player("Fake", identity: HostedTable.Identity("Anna") with { PrivateKey = PlayerKey.New() });
        await impostor.ConnectAsync();
        Assert.Equal(ConnectionStatus.Offline, impostor.Status);
        Assert.Equal(ConnectionStatus.Online, anna.Status);

        using var http = new HttpClient();
        using var pack = await http.GetAsync(new Uri($"http://127.0.0.1:{table.Hub.Port}/pack", UriKind.Absolute));
        Assert.Equal(HttpStatusCode.Unauthorized, pack.StatusCode);
    }

    [Fact]
    public async Task ASecretForOneIsAbsentFromTheOthersFile()
    {
        await using var table = await HostedTable.StartAsync();
        var anna = await table.JoinAsync("Anna", "anna");
        var ben = await table.JoinAsync("Ben", "ben");
        await table.Session.SendAsync(new PutDocument(new CatalogEntry { Id = "secret", Name = "The Order", Snippets = [new Snippet { Id = "s", Text = "At the dawn of midnight, the crow rises." }] }));
        await table.Session.SendAsync(new SetUnlocks("secret", ["s"], ["anna"]));
        await HostedTable.WaitAsync(() => anna.State.Get<CatalogEntry>("secret") is not null, "the secret");
        await table.Session.SendAsync(new TellStory("Night falls.", []));
        await HostedTable.WaitAsync(() => ben.State.All<LogEntry>().Any(l => l.Text == "Night falls."), "a later message");

        await HostedTable.WaitAsync(() => ReadAll(table.PathOf("Anna-0.waygate")).Contains("crow", StringComparison.Ordinal), "the secret in the file");
        Assert.DoesNotContain("crow", ReadAll(table.PathOf("Ben-1.waygate")), StringComparison.Ordinal);
        Assert.DoesNotContain("The Order", ReadAll(table.PathOf("Anna-0.waygate")), StringComparison.Ordinal);

        await table.Session.SendAsync(new SetUnlocks("secret", ["s"], ["ben"]));
        await HostedTable.WaitAsync(() => ben.State.Get<CatalogEntry>("secret") is not null, "the shared secret");

        static string ReadAll(string path) => string.Concat(new DiskFolder(path).Files(string.Empty).Where(f => !f.Path.EndsWith("open.lock", StringComparison.Ordinal)).Select(f => new DiskFolder(path).ReadText(f.Path)));
    }

    [Fact]
    public async Task PicturesArriveOnlyWhenShown()
    {
        await using var table = await HostedTable.StartAsync();
        var anna = await table.JoinAsync("Anna", "anna");
        var id = await table.Session.AddPictureAsync(HostedTable.Pixel(), "Villain", []);

        Assert.Null(await anna.GetPictureAsync(id));
        await table.Session.SendAsync(new ShowScene(SceneKind.Picture, id, "A shadow", []));
        await HostedTable.WaitAsync(() => anna.State.Scene.TargetId == id, "the scene");
        Assert.Equal(HostedTable.Pixel(), (await anna.GetPictureAsync(id))!.Bytes);
        await Assert.ThrowsAsync<RuleException>(() => anna.AddPictureAsync("<svg/>"u8.ToArray(), "x", []));
        Assert.Equal(id, await anna.AddPictureAsync(HostedTable.Pixel(), "Me", []));
    }

    [Fact]
    public async Task APictureUnderFogIsPaintedForThePlayers()
    {
        await using var table = await HostedTable.StartAsync();
        var (anna, ben) = (await table.JoinAsync("Anna", "anna"), await table.JoinAsync("Ben", "ben"));
        var original = await table.Session.AddPictureAsync(HostedTable.Pixel(), "Cellar", []);
        var map = new GameMap { Id = "cellar", PictureId = original, HasFog = true, Uncovered = [new Cell(0, 0), new Cell(1, 0)] };
        await table.Session.SendAsync(new PutDocument(map));
        await table.Session.SendAsync(new ShowScene(SceneKind.Map, map.Id, string.Empty, []));
        await HostedTable.WaitAsync(() => anna.State.Get<GameMap>(map.Id) is not null && ben.State.Get<GameMap>(map.Id) is not null, "the map");
        var shown = anna.State.Get<GameMap>(map.Id)!.PictureId!;

        Assert.Null(await anna.GetPictureAsync(original));
        Assert.Equal([2], (await anna.GetPictureAsync(shown))!.Bytes);
        Assert.Equal([2], (await ben.GetPictureAsync(shown))!.Bytes);
        Assert.Equal(1, table.Fog.Painted);

        await table.Session.SendAsync(new PutDocument(map with { Uncovered = [] }));
        Assert.Null(await anna.GetPictureAsync(shown));
    }

    [Fact]
    public async Task PlayersReconnectAndDeliverOfflineNotes()
    {
        await using var table = await HostedTable.StartAsync();
        var anna = await table.JoinAsync("Anna", "anna");
        var port = table.Hub.Port;
        await table.Hub.DisposeAsync();
        await HostedTable.WaitAsync(() => anna.Status is ConnectionStatus.Offline or ConnectionStatus.Connecting, "the lost connection");

        Assert.Null((await anna.SendAsync(new SaveNote(new Note { Id = "note", CharacterId = "anna", Text = "Written on the train" }))).Error);
        Assert.NotNull((await anna.SendAsync(new RollDice("1d20", CharacterId: "anna"))).Error);
        await table.Session.SendAsync(new TellStory("Meanwhile …", []));
        await table.HostAsync(port);

        await HostedTable.WaitAsync(() => table.Session.State.Get<Note>("note") is not null, "the offline note");
        await HostedTable.WaitAsync(() => anna.State.All<LogEntry>().Any(l => l.Text == "Meanwhile …"), "the missed story");
        Assert.Equal("Written on the train", anna.State.Get<Note>("note")!.Text);
    }

    [Fact]
    public async Task ALockedOutPlayerStopsReceiving()
    {
        await using var table = await HostedTable.StartAsync();
        var anna = await table.JoinAsync("Anna", "anna");

        await table.Session.SendAsync(new ApproveMember(anna.MemberId!, false));
        await HostedTable.WaitAsync(() => anna.Status == ConnectionStatus.WaitingForApproval, "the lock");
        await table.Session.SendAsync(new TellStory("Not for you", []));
        await Task.Delay(200, TestContext.Current.CancellationToken);

        Assert.DoesNotContain(anna.State.All<LogEntry>(), l => l.Text == "Not for you");
        Assert.NotNull((await anna.SendAsync(new RollDice("1d20", CharacterId: "anna"))).Error);
    }

    [Fact]
    public async Task EverythingSurvivesARestartAndCanBeUndone()
    {
        using var files = new TempDirectory();
        var path = files.Combine("x.waygate");
        await using (var first = new CampaignSession(CampaignStore.Open(path), TestPack.Create(), TimeProvider.System))
        {
            await first.SendAsync(new PutDocument(new CampaignInfo { Name = "Kept" }));
            await first.SendAsync(new PutDocument(TestTable.Hero("anna", null, "fighter")));
            await first.SendAsync(new RemoveDocument("anna"));
        }

        await using var second = new CampaignSession(CampaignStore.Open(path), TestPack.Create(), TimeProvider.System);
        Assert.Equal("Kept", second.State.Info.Name);
        Assert.Null(second.State.Get<Character>("anna"));
        Assert.Null((await second.SendAsync(new UndoLast())).Error);
        Assert.Equal(15, second.State.Get<Character>("anna")!.BaseAbilities.Strength);
        Assert.Null((await second.SendAsync(new UndoLast())).Error);
        Assert.Null(second.State.Get<Character>("anna"));
        Assert.Single(Directory.GetFiles(files.Combine("backups")));
    }

    [Fact]
    public void InvitationsSurviveCopyAndPaste()
    {
        var invitation = new Invitation("Café \"Zur Krähe\"", ["http://192.168.1.5:5230", "https://a-b.trycloudflare.com"], "s3cret");

        Assert.True(Invitation.TryParse($"Come and play:\r\n{invitation}\r\nSee you!", out var parsed));
        Assert.Equal(invitation.CampaignName, parsed.CampaignName);
        Assert.Equal(invitation.Addresses, parsed.Addresses);
        Assert.False(Invitation.TryParse("waygate:abc", out _));
        Assert.False(Invitation.TryParse("hello", out _));
        Assert.False(Invitation.TryParse(new Invitation("x", ["file:///c:/"], "s").ToString(), out _));
    }

    [Fact]
    public async Task StrangersDoNotLearnWhoIsOnline()
    {
        await using var table = await HostedTable.StartAsync();
        await using var stranger = new HubConnectionBuilder().WithUrl(new Uri($"http://127.0.0.1:{table.Hub.Port}/table", UriKind.Absolute)).Build();
        var heard = 0;
        stranger.On<IReadOnlyList<string>>("Presence", _ => Interlocked.Increment(ref heard));
        await stranger.StartAsync(TestContext.Current.CancellationToken);

        await table.JoinAsync("Anna", "anna");
        await Task.Delay(300, TestContext.Current.CancellationToken);

        Assert.Equal(0, heard);
    }

    [Fact]
    public async Task APlayerWhoStopsReadingDoesNotStopTheOthers()
    {
        await using var table = await HostedTable.StartAsync();
        var anna = await table.JoinAsync("Anna", "anna");
        using var stuck = new ClientWebSocket();
        await stuck.ConnectAsync(new Uri($"ws://127.0.0.1:{table.Hub.Port}/table", UriKind.Absolute), CancellationToken.None);
        await SendAsync("""{"protocol":"json","version":1}""");
        await SendAsync("""{"type":1,"invocationId":"1","target":"Challenge","arguments":[]}""");
        var challenge = await ReadChallengeAsync();
        var identity = new PlayerIdentity("membermallory", PlayerKey.New(), "Mallory", "ember");
        var publicKey = PlayerKey.PublicPart(identity.PrivateKey);
        var signature = PlayerKey.Sign(identity.PrivateKey, JoinProof.Statement(challenge, table.Hub.InviteSecret, identity.MemberId, publicKey));
        await SendAsync(JsonSerializer.Serialize(new { type = 1, invocationId = "2", target = "Join", arguments = new object[] { new JoinRequest(table.Hub.InviteSecret, identity.MemberId, publicKey, signature, identity.Name, "ember") } }, WaygateJson.Options));
        await HostedTable.WaitAsync(() => table.Session.State.Get<Member>("membermallory") is not null, "Mallory");
        await table.Session.SendAsync(new ApproveMember("membermallory", true));

        for (var i = 0; i < 6; i++)
        {
            await table.Session.SendAsync(new PutDocument(new CampaignInfo { Name = "Hosted", Summary = new string((char)('a' + i), 3_000_000) }));
        }

        await table.Session.SendAsync(new TellStory("Roll initiative!", []));

        await HostedTable.WaitAsync(() => anna.State.All<LogEntry>().Any(l => l.Text == "Roll initiative!"), "the story");

        Task SendAsync(string json) => stuck.SendAsync(Encoding.UTF8.GetBytes(json + "\u001e"), WebSocketMessageType.Text, true, CancellationToken.None);

        async Task<string> ReadChallengeAsync()
        {
            var buffer = new byte[4096];
            while (true)
            {
                var length = (await stuck.ReceiveAsync(buffer, TestContext.Current.CancellationToken)).Count;
                var answer = Encoding.UTF8.GetString(buffer, 0, length).Split('\u001e').FirstOrDefault(m => m.Contains("\"result\"", StringComparison.Ordinal));
                if (answer is not null)
                {
                    return JsonElement.Parse(answer).GetProperty("result").GetString()!;
                }
            }
        }
    }

    [Fact]
    public async Task UndoDoesNotThrowOutSomebodyWhoJustJoined()
    {
        await using var table = await HostedTable.StartAsync();
        await table.Session.SendAsync(new TellStory("A typo", []));
        var carl = table.Player("Carl");
        await carl.ConnectAsync();

        await table.Session.SendAsync(new UndoLast());

        Assert.NotNull(table.Session.State.Get<Member>(carl.MemberId));
        Assert.Empty(table.Session.State.All<LogEntry>());
    }

    [Fact]
    public async Task ReferencesInAnimationsAreReadableText()
    {
        await using var table = await HostedTable.StartAsync();
        var anna = await table.JoinAsync("Anna", "anna");
        await table.Session.SendAsync(new PutDocument(new CatalogEntry { Id = "spy", Name = "Mordecai" }));
        var seen = new ConcurrentDictionary<string, string>();
        anna.Signalled += (_, e) => seen["anna"] = e.Signals[0].Throw!.Label;
        table.Session.Signalled += (_, e) => seen["dm"] = e.Signals[0].Throw!.Label;

        await table.Session.SendAsync(new RollDice("1d20", "Finds @[Mordecai](spy)", "anna"));
        await HostedTable.WaitAsync(() => seen.Count == 2, "two throws");

        Assert.Equal("Finds Mordecai", seen["dm"]);
        Assert.DoesNotContain("Mordecai", seen["anna"], StringComparison.Ordinal);
        Assert.DoesNotContain("@[", seen["anna"], StringComparison.Ordinal);
    }
}
