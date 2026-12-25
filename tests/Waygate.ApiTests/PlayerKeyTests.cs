using Microsoft.AspNetCore.SignalR.Client;
using Waygate.ApiTests.Support;
using Waygate.Core.Campaigns;
using Waygate.Core.Table;
using Waygate.Infrastructure.Hosting;
using Waygate.Infrastructure.Sessions;

namespace Waygate.ApiTests;

public sealed class PlayerKeyTests
{
    [Fact]
    public async Task TheHostKeepsOnlyThePublicKey()
    {
        await using var table = await HostedTable.StartAsync();
        var anna = await table.JoinAsync("Anna", "anna");
        var ben = await table.JoinAsync("Ben", "ben");

        var member = table.Session.State.Get<Member>(anna.MemberId)!;
        Assert.Equal(PlayerKey.PublicPart(HostedTable.Identity("Anna").PrivateKey), member.PublicKey);
        Assert.Empty(member.SecretHash);
        Assert.Empty(ben.State.Get<Member>(anna.MemberId)!.PublicKey);
    }

    [Fact]
    public async Task SomebodyElsesKeyIsRefused()
    {
        await using var table = await HostedTable.StartAsync();
        var anna = await table.JoinAsync("Anna", "anna");
        var eve = table.Player("Eve", identity: HostedTable.Identity("Anna") with { PrivateKey = PlayerKey.New() });

        Assert.False(await eve.ConnectAsync(TestContext.Current.CancellationToken));

        Assert.Contains("belongs to someone else", eve.LastError, StringComparison.Ordinal);
        Assert.Equal(PlayerKey.PublicPart(HostedTable.Identity("Anna").PrivateKey), table.Session.State.Get<Member>(anna.MemberId)!.PublicKey);
    }

    [Theory]
    [InlineData("old-secret", true)]
    [InlineData("guessed", false)]
    public async Task APlayerFromBeforeTheKeysIsRecognizedByTheOldSecret(string secret, bool isRecognized)
    {
        await using var table = await HostedTable.StartAsync();
        var identity = HostedTable.Identity("Anna") with { OldSecret = secret };
        await table.Session.SendAsync(new EditOnDisk([new Member { Id = identity.MemberId, Name = "Anna", IsApproved = true, SecretHash = Secrets.Hash("old-secret") }], []));
        var anna = table.Player("Anna", identity: identity);

        Assert.Equal(isRecognized, await anna.ConnectAsync(TestContext.Current.CancellationToken));

        var member = table.Session.State.Get<Member>(identity.MemberId)!;
        Assert.Equal(isRecognized, member.PublicKey.Length > 0);
        Assert.Equal(isRecognized, member.SecretHash.Length == 0);
        Assert.True(member.IsApproved);
    }

    [Fact]
    public async Task ASignatureWorksOnlyOnce()
    {
        await using var table = await HostedTable.StartAsync();
        var token = TestContext.Current.CancellationToken;
        await using var line = new HubConnectionBuilder().WithUrl(new Uri($"http://127.0.0.1:{table.Hub.Port}/table", UriKind.Absolute)).Build();
        await line.StartAsync(token);
        var identity = HostedTable.Identity("Anna");
        var publicKey = PlayerKey.PublicPart(identity.PrivateKey);
        var challenge = await line.InvokeAsync<string>("Challenge", token);
        var signature = PlayerKey.Sign(identity.PrivateKey, JoinProof.Statement(challenge, table.Hub.InviteSecret, identity.MemberId, publicKey));
        var request = new JoinRequest(table.Hub.InviteSecret, identity.MemberId, publicKey, signature, "Anna", "arcane");

        Assert.True((await line.InvokeAsync<JoinResponse>("Join", request, token)).IsAccepted);
        Assert.False((await line.InvokeAsync<JoinResponse>("Join", request, token)).IsAccepted);
        await line.InvokeAsync<string>("Challenge", token);
        Assert.False((await line.InvokeAsync<JoinResponse>("Join", request, token)).IsAccepted);
    }

    [Fact]
    public async Task AnOlderWaygateIsToldToUpdate()
    {
        await using var table = await HostedTable.StartAsync();
        var token = TestContext.Current.CancellationToken;
        await using var line = new HubConnectionBuilder().WithUrl(new Uri($"http://127.0.0.1:{table.Hub.Port}/table", UriKind.Absolute)).Build();
        await line.StartAsync(token);

        var response = await line.InvokeAsync<JoinResponse>("Join", new { table.Hub.InviteSecret, MemberId = "memberold00000000", MemberSecret = "secret", Name = "Old", DiceSkinId = "arcane" }, token);

        Assert.False(response.IsAccepted);
        Assert.Contains("newer Waygate", response.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void OnlyKeysOfTheChosenCurveCount()
    {
        using var other = System.Security.Cryptography.ECDsa.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP384);
        var privateKey = Convert.ToBase64String(other.ExportPkcs8PrivateKey());
        byte[] statement = [1, 2, 3];

        Assert.False(JoinProof.IsSignedBy(PlayerKey.PublicPart(privateKey), statement, PlayerKey.Sign(privateKey, statement)));
    }
}
