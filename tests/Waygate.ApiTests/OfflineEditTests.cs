using Waygate.ApiTests.Support;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Table;
using Waygate.Infrastructure.Hosting;
using Waygate.Infrastructure.Sessions;
using Waygate.Infrastructure.Storage;

namespace Waygate.ApiTests;

public sealed class OfflineEditTests
{
    private readonly List<string> unexpected = [];
    private int hubPort;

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

    [Fact]
    public async Task APortraitMadeWithoutTheHostArrivesWithTheCharacter()
    {
        await using var table = await HostedTable.StartAsync();
        var token = TestContext.Current.CancellationToken;
        var folder = table.PathOf("portrait.waygate");
        var identity = await JoinedAsync(table, folder);
        var port = table.Hub.Port;
        await table.Hub.DisposeAsync();
        string id;
        await using (var alone = new RemoteSession(CampaignStore.Open(folder), identity, table.Invite()))
        {
            id = await alone.AddPictureAsync(HostedTable.Pixel(), "Portrait", [], token);
            var change = HeroChange.Of(alone.State.Get<Character>("anna")!);
            Assert.Null((await alone.SendAsync(new SaveHeroChange(change with { Edited = change.Edited with { PortraitId = id } }), token)).Error);
            Assert.Equal(HostedTable.Pixel(), (await alone.GetPictureAsync(id, token))!.Bytes);
        }

        await table.HostAsync(port);
        var refusals = new List<RefusedEventArgs>();
        await using var back = new RemoteSession(CampaignStore.Open(folder), identity, table.Invite());
        back.Refused += (_, e) => refusals.Add(e);
        Assert.Equal(HostedTable.Pixel(), (await back.GetPictureAsync(id, token))!.Bytes);
        Assert.True(await back.ConnectAsync(token));

        Assert.Empty(refusals);
        Assert.Equal(id, table.Session.State.Get<HeroChange>("anna-change")!.Edited.PortraitId);
        Assert.True(table.Session.State.Get<Picture>(id)!.IsFrom(identity.MemberId));
        Assert.Equal(HostedTable.Pixel(), (await table.Session.GetPictureAsync(id, token))!.Bytes);
    }

    [Fact]
    public async Task APictureTheHubRefusesDoesNotKeepThePlayerOut()
    {
        await using var table = await HostedTable.StartAsync();
        var token = TestContext.Current.CancellationToken;
        var folder = table.PathOf("broken.waygate");
        var identity = await JoinedAsync(table, folder);
        await using (var alone = new RemoteSession(CampaignStore.Open(folder), identity, table.Invite()))
        {
            var id = await alone.AddPictureAsync(HostedTable.Pixel(), "Portrait", [], token);
            await File.WriteAllTextAsync(Assert.Single(Directory.GetFiles(folder, id + ".png", SearchOption.AllDirectories)), "Dear diary", token);
        }

        var refusals = new List<RefusedEventArgs>();
        await using var back = new RemoteSession(CampaignStore.Open(folder), identity, table.Invite());
        back.Refused += (_, e) => refusals.Add(e);

        Assert.True(await back.ConnectAsync(token));

        Assert.Equal(ConnectionStatus.Online, back.Status);
        Assert.Contains("Only PNG", Assert.Single(refusals).Message, StringComparison.Ordinal);
        Assert.Empty(table.Session.State.All<Picture>());
    }

    [Fact]
    public async Task APictureWaitsUntilThePlayerIsLetIn()
    {
        await using var table = await HostedTable.StartAsync();
        var anna = table.Player("Anna");
        await anna.ConnectAsync(TestContext.Current.CancellationToken);
        Assert.Equal(ConnectionStatus.WaitingForApproval, anna.Status);
        var id = await anna.AddPictureAsync(HostedTable.Pixel(), "Me", [], TestContext.Current.CancellationToken);
        Assert.Null(table.Session.State.Get<Picture>(id));

        await table.Session.SendAsync(new ApproveMember(anna.MemberId!, true));

        await HostedTable.WaitAsync(() => table.Session.State.Get<Picture>(id) is not null, "the picture");
    }

    [Fact]
    public async Task WhatIsTrackedWithoutTheHostIsDecidedByTheDungeonMaster()
    {
        await using var table = await HostedTable.StartAsync();
        var anna = await this.LeftAloneAsync(table);
        Assert.Null((await anna.SendAsync(new TrackCharacter("anna") { HitPoints = 5 })).Error);
        Assert.Null((await anna.SendAsync(new TrackCharacter("anna") { TemporaryHitPoints = 3, Conditions = ["poisoned"], SlotsUsed = [1] })).Error);
        Assert.Equal((12, 5), (anna.State.Get<Character>("anna")!.HitPoints, anna.State.Get<HeroChange>("anna-change")!.Edited.HitPoints));
        await table.Session.SendAsync(new TrackCharacter("anna") { HitPoints = 9, HitDiceUsed = 1 });

        await this.ReunitedAsync(table, anna);

        var change = table.Session.State.Get<HeroChange>("anna-change")!;
        Assert.Equal((CharacterStatus.Submitted, 9), (change.Status, table.Session.State.Get<Character>("anna")!.HitPoints));
        Assert.Equal(["Hit points", "Temporary hit points", "Spell slots used", "Conditions"], HeroComparison.Between(change.Base, change.ApplyTo(change.Base), table.Session.Pack, true).Select(d => d.Field));
        Assert.Null((await table.Session.SendAsync(new ReviewHeroChange("anna", change.Version, true, []))).Error);
        var hero = table.Session.State.Get<Character>("anna")!;
        Assert.Equal((5, 3, 1, "poisoned"), (hero.HitPoints, hero.TemporaryHitPoints, hero.HitDiceUsed, Assert.Single(hero.Conditions)));
    }

    [Fact]
    public async Task WhatWasTakenBackWithoutTheHostIsNotSent()
    {
        await using var table = await HostedTable.StartAsync();
        var anna = await this.LeftAloneAsync(table);
        await anna.SendAsync(new TrackCharacter("anna") { HitPoints = 5 });
        await anna.SendAsync(new TrackCharacter("anna") { HitPoints = 12 });

        await this.ReunitedAsync(table, anna);

        Assert.Null(table.Session.State.Get<HeroChange>("anna-change"));
        Assert.Null(anna.State.Get<HeroChange>("anna-change"));
    }

    [Fact]
    public async Task ACharacterIsFinishedAndHandedInWithoutTheHost()
    {
        await using var table = await HostedTable.StartAsync();
        await table.Session.SendAsync(new PutDocument(TestTable.Hero("anna", null, "fighter") with { Status = CharacterStatus.Draft, Level = 2 }));
        var anna = await this.LeftAloneAsync(table);
        Character Hero() => anna.State.Get<Character>("anna")!;
        await anna.SendAsync(new SaveCharacter(Hero() with { Name = string.Empty }));
        Assert.Contains("at least a name", (await anna.SendAsync(new SubmitCharacter("anna"))).Error, StringComparison.Ordinal);
        await anna.SendAsync(new SaveCharacter(Hero() with { Name = "Annabel" }));
        Assert.Null((await anna.SendAsync(new RollHitPoints("anna", true))).Error);
        Assert.NotNull((await anna.SendAsync(new RollAbilityScores("anna"))).Error);
        Assert.Null((await anna.SendAsync(new SubmitCharacter("anna"))).Error);
        Assert.True(anna.IsHandedInLater("anna"));
        Assert.Null((await anna.SendAsync(new SaveCharacter(Hero() with { SpeciesId = "human", ClassId = "mage" }))).Error);

        await this.ReunitedAsync(table, anna);

        var arrived = table.Session.State.Get<Character>("anna")!;
        Assert.Equal((CharacterStatus.Submitted, "Annabel", "mage", 1), (arrived.Status, arrived.Name, arrived.ClassId, arrived.HitPointRolls.Count));
        Assert.False(anna.IsHandedInLater("anna"));
    }

    [Fact]
    public async Task NotesAreRemovedWithoutTheHost()
    {
        await using var table = await HostedTable.StartAsync();
        var anna = await table.JoinAsync("Anna", "anna");
        await anna.SendAsync(new SaveNote(new Note { Id = "old", CharacterId = "anna", Text = "Old" }));
        await HostedTable.WaitAsync(() => anna.State.Get<Note>("old") is { UpdatedAt.Ticks: > 0 }, "the note");
        await this.LeaveAloneAsync(table, anna);
        await anna.SendAsync(new SaveNote(anna.State.Get<Note>("old")! with { Text = "Changed first" }));
        await anna.SendAsync(new SaveNote(new Note { Id = "new", CharacterId = "anna", Text = "New" }));

        Assert.Null((await anna.SendAsync(new RemoveNote("old"))).Error);
        Assert.Null((await anna.SendAsync(new RemoveNote("new"))).Error);

        Assert.Empty(anna.State.All<Note>());
        await this.ReunitedAsync(table, anna);
        Assert.Empty(table.Session.State.All<Note>());
        Assert.Empty(anna.State.All<Note>());
    }

    [Fact]
    public async Task TheSeatChangesWithoutTheHost()
    {
        await using var table = await HostedTable.StartAsync();
        var anna = await this.LeftAloneAsync(table);
        var picture = await anna.AddPictureAsync(HostedTable.Pixel(), "Me", []);
        Assert.Null((await anna.SendAsync(new ChooseAvatar(picture))).Error);
        Assert.Null((await anna.SendAsync(new ChooseDiceSkin("ember"))).Error);
        Assert.Equal((picture, "ember"), (anna.State.Get<Member>(anna.MemberId)!.PictureId, anna.State.Get<Member>(anna.MemberId)!.DiceSkinId));

        await this.ReunitedAsync(table, anna);

        var member = table.Session.State.Get<Member>(anna.MemberId)!;
        Assert.Equal((picture, "ember"), (member.PictureId, member.DiceSkinId));
    }

    private static async Task<PlayerIdentity> JoinedAsync(HostedTable table, string folder)
    {
        var identity = HostedTable.Identity("Anna");
        await table.Session.SendAsync(new RegisterMember(identity.MemberId, "Anna", PlayerKey.PublicPart(identity.PrivateKey), "arcane"));
        await table.Session.SendAsync(new ApproveMember(identity.MemberId, true));
        await table.Session.SendAsync(new ClaimCharacter("anna", identity.MemberId));
        await using var first = new RemoteSession(CampaignStore.Open(folder), identity, table.Invite());
        Assert.True(await first.ConnectAsync());
        return identity;
    }

    private async Task<RemoteSession> LeftAloneAsync(HostedTable table)
    {
        var anna = await table.JoinAsync("Anna", "anna");
        await this.LeaveAloneAsync(table, anna);
        return anna;
    }

    private async Task LeaveAloneAsync(HostedTable table, RemoteSession anna)
    {
        anna.Refused += (_, e) => this.unexpected.Add(e.Message);
        this.hubPort = table.Hub.Port;
        await table.Hub.DisposeAsync();
        await HostedTable.WaitAsync(() => anna.Status is ConnectionStatus.Offline or ConnectionStatus.Connecting, "the lost connection");
    }

    private async Task ReunitedAsync(HostedTable table, RemoteSession anna)
    {
        await table.HostAsync(this.hubPort);
        await HostedTable.WaitAsync(() => anna.Status == ConnectionStatus.Online, "the new connection");
        Assert.Empty(this.unexpected);
    }
}
