using Waygate.ApiTests.Support;
using Waygate.Core.Campaigns;
using Waygate.Core.Characters;
using Waygate.Core.Table;
using Waygate.Infrastructure.Hosting;
using Waygate.Infrastructure.Sessions;
using Waygate.Infrastructure.Storage;

namespace Waygate.ApiTests;

public sealed class OfflineEditTests
{
    [Fact]
    public async Task ASecondDisconnectDuringDeliveryLosesNothing()
    {
        await using var table = await HostedTable.StartAsync();
        var identity = HostedTable.Identity("Anna");
        await table.Session.SendAsync(new RegisterMember(identity.MemberId, "Anna", PlayerKey.PublicPart(identity.PrivateKey), "arcane"));
        await table.Session.SendAsync(new ApproveMember(identity.MemberId, true));
        await table.Session.SendAsync(new ClaimCharacter("anna", identity.MemberId));
        using var line = new CuttableLine(table.Hub.Port);
        await using var anna = new RemoteSession(CampaignStore.Open(table.PathOf("proxied.waygate")), identity, new Invitation("Hosted", [$"http://127.0.0.1:{line.Port}"], table.Hub.InviteSecret));
        await anna.SendAsync(new SaveNote(new Note { Id = "note1", CharacterId = "anna", Text = "one" }));
        await anna.SendAsync(new SaveNote(new Note { Id = "note2", CharacterId = "anna", Text = "two" }));
        var isCut = 0;
        table.Session.Committed += (_, e) =>
        {
            if (e.Outcome.CreatedId == "note1" && Interlocked.Exchange(ref isCut, 1) == 0)
            {
                line.Cut();
            }
        };

        await anna.ConnectAsync(TestContext.Current.CancellationToken);

        await HostedTable.WaitAsync(() => table.Session.State.Get<Note>("note2") is not null, "the second note");
        await HostedTable.WaitAsync(() => anna.Status == ConnectionStatus.Online, "the second connection");
        Assert.Equal(1, isCut);
        Assert.Equal(["one", "two"], table.Session.State.All<Note>().Select(n => n.Text).Order());
    }

    [Fact]
    public async Task ARefusalIsShownAndTheHubsVersionReturns()
    {
        await using var table = await HostedTable.StartAsync();
        var anna = await table.JoinAsync("Anna", "anna");
        var port = table.Hub.Port;
        await table.Hub.DisposeAsync();
        await HostedTable.WaitAsync(() => anna.Status is ConnectionStatus.Offline or ConnectionStatus.Connecting, "the lost connection");
        var refusals = new List<RefusedEventArgs>();
        anna.Refused += (_, e) => refusals.Add(e);
        Assert.Null((await anna.SendAsync(new SaveNote(new Note { Id = "note", CharacterId = "anna", Text = "Written on the train" }))).Error);
        Assert.NotNull(anna.State.Get<Note>("note"));

        await table.Session.SendAsync(new ClaimCharacter("anna", null));
        await table.HostAsync(port);
        await HostedTable.WaitAsync(() => anna.Status == ConnectionStatus.Online, "the new connection");

        Assert.IsType<SaveNote>(Assert.Single(refusals).Command);
        Assert.Contains("not accepted", refusals[0].Message, StringComparison.Ordinal);
        Assert.Null(table.Session.State.Get<Note>("note"));
        Assert.Null(anna.State.Get<Note>("note"));
    }

    [Fact]
    public async Task ACharacterInPlayIsChangedWithoutTheHostAndReviewedLater()
    {
        await using var table = await HostedTable.StartAsync();
        var identity = HostedTable.Identity("Anna");
        var token = TestContext.Current.CancellationToken;
        await table.Session.SendAsync(new RegisterMember(identity.MemberId, "Anna", PlayerKey.PublicPart(identity.PrivateKey), "arcane"), token);
        await table.Session.SendAsync(new ApproveMember(identity.MemberId, true), token);
        await table.Session.SendAsync(new ClaimCharacter("anna", identity.MemberId), token);
        var folder = table.PathOf("offline.waygate");
        var invitation = table.Invite();
        await using (var first = new RemoteSession(CampaignStore.Open(folder), identity, invitation))
        {
            Assert.True(await first.ConnectAsync(token));
        }

        var port = table.Hub.Port;
        await table.Hub.DisposeAsync();
        await using (var alone = new RemoteSession(CampaignStore.Open(folder), identity, invitation))
        {
            var change = HeroChange.Of(alone.State.Get<Character>("anna")!);
            Assert.Null((await alone.SendAsync(new SaveHeroChange(change with { Edited = change.Edited with { Backstory = "On the train" } }), token)).Error);
            Assert.Null((await alone.SendAsync(new SaveHeroChange(change with { Edited = change.Edited with { Backstory = "On the night train" } }), token)).Error);
            Assert.Empty(alone.State.Get<Character>("anna")!.Backstory);
        }

        await table.Session.SendAsync(new TrackCharacter("anna") { HitPoints = 4 }, token);
        await table.HostAsync(port);
        await using var back = new RemoteSession(CampaignStore.Open(folder), identity, table.Invite() with { Secret = table.Hub.InviteSecret });
        Assert.Equal("On the night train", back.State.Get<HeroChange>("anna-change")!.Edited.Backstory);
        Assert.True(await back.ConnectAsync(token));

        var arrived = table.Session.State.Get<HeroChange>("anna-change")!;
        Assert.Equal((CharacterStatus.Submitted, 1), (arrived.Status, arrived.Version));
        Assert.Null((await table.Session.SendAsync(new ReviewHeroChange("anna", 1, true, []), token)).Error);
        await HostedTable.WaitAsync(() => back.State.Get<HeroChange>("anna-change") is null, "the decision");
        Assert.Equal(("On the night train", 4), (back.State.Get<Character>("anna")!.Backstory, back.State.Get<Character>("anna")!.HitPoints));
    }

    [Fact]
    public async Task WhatWasNeverSentCanBeDroppedWithoutTheHost()
    {
        await using var table = await HostedTable.StartAsync();
        var anna = await table.JoinAsync("Anna", "anna");
        await table.Hub.DisposeAsync();
        await HostedTable.WaitAsync(() => anna.Status is ConnectionStatus.Offline or ConnectionStatus.Connecting, "the lost connection");
        var change = HeroChange.Of(anna.State.Get<Character>("anna")!);
        await anna.SendAsync(new SaveHeroChange(change with { Edited = change.Edited with { Gold = 5 } }));

        Assert.Null((await anna.SendAsync(new DropHeroChange("anna"))).Error);

        Assert.Null(anna.State.Get<HeroChange>(change.Id));
        await table.HostAsync();
    }
}
