using Waygate.ApiTests.Support;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Table;
using Waygate.Infrastructure.Sessions;
using Waygate.Infrastructure.Storage;

namespace Waygate.ApiTests;

public sealed class RecordTests
{
    private readonly TestTable table = new();

    public RecordTests()
    {
        this.table.Dm(new PutDocument(new CatalogEntry { Id = "spy", Name = "Mordecai", Alias = "The hooded stranger" }));
        this.table.Dm(new PutDocument(new CatalogEntry { Id = "ann", Name = "Ann" }));
    }

    [Fact]
    public void PlayersReadARecordOnlyOnceItIsPublished()
    {
        this.Write("They reached the harbor.");
        Assert.False(this.table.ViewOf(TestTable.AnnaMember).ContainsKey("record"));
        this.table.Refused(TestTable.AnnaMember, new PublishRecord("record", true));
        this.table.Refused(TestTable.AnnaMember, new PutDocument(this.Record() with { Text = "I won." }));

        this.table.Dm(new PublishRecord("record", true));
        Assert.Equal("They reached the harbor.", this.Seen(TestTable.AnnaMember).Text);

        this.table.Dm(new PublishRecord("record", false));
        Assert.False(this.table.ViewOf(TestTable.BenMember).ContainsKey("record"));
    }

    [Fact]
    public void ARecordIsAnnouncedOnce()
    {
        this.Write("They reached the harbor.");
        this.table.Dm(new PublishRecord("record", true));
        this.table.Dm(new PublishRecord("record", false));
        this.table.Dm(new PublishRecord("record", true));

        Assert.Single(this.table.State.All<LogEntry>(), l => l is { IsForEveryone: true, Text: "Read what happened so far: Arrival" });
    }

    [Fact]
    public void ALinkedNameStaysHiddenFromWhoeverDoesNotKnowIt()
    {
        this.Write("At the pier stood @[Mordecai](spy).");
        this.table.Dm(new PublishRecord("record", true));
        this.table.Dm(new SetUnlocks("spy", [Unlock.Name], ["anna"]));

        Assert.Contains("Mordecai", this.Seen(TestTable.AnnaMember).Text, StringComparison.Ordinal);
        Assert.DoesNotContain("Mordecai", this.table.SentTo(TestTable.BenMember), StringComparison.Ordinal);
    }

    [Fact]
    public void TypedSecretNamesAreFoundAndLinked()
    {
        const string Text = "Anna saw mordecai, then @[Mordecai](spy) again. Mordecais came.";

        Assert.Equal(["spy"], SecretNames.In(this.table.State, Text).Select(e => e.Id));
        Assert.Equal("Anna saw @[mordecai](spy), then @[Mordecai](spy) again. Mordecais came.", SecretNames.Link(this.table.State, Text));
    }

    [Fact]
    public void ANameEveryHeroKnowsIsNoSecret()
    {
        this.table.Dm(new SetUnlocks("spy", [Unlock.Name], ["anna", "ben"]));

        Assert.Empty(SecretNames.In(this.table.State, "Mordecai left."));
    }

    [Fact]
    public async Task ARecordIsAReadableFile()
    {
        using var folder = new TempDirectory();
        var root = folder.Combine("Coast");
        await using (var session = Open(root))
        {
            await session.SendAsync(new PutDocument(new SessionRecord { Id = "record", Day = new DateOnly(2026, 12, 25), Title = "Arrival", Text = "They came.\n\nThey stayed." }));
            await session.SendAsync(new PublishRecord("record", true));
        }

        var file = Assert.Single(Directory.GetFiles(root, "2026-12-25 Arrival.yaml", SearchOption.AllDirectories));
        Assert.Equal("records", Path.GetFileName(Path.GetDirectoryName(file)));
        await using var again = Open(root);
        var record = again.State.Get<SessionRecord>("record")!;
        Assert.Equal((new DateOnly(2026, 12, 25), "They came.\n\nThey stayed.", true), (record.Day, record.Text.TrimEnd(), record.IsPublished));
        Assert.Empty(again.Store.Issues);
    }

    [Fact]
    public async Task TheAssistantWritesFromTheFactsAndKeepsLinks()
    {
        await using var campaign = await AiCampaign.CreateAsync();
        campaign.Service.Answers("""{"id":"x","object":"chat.completion","created":1,"model":"chat","choices":[{"index":0,"finish_reason":"stop","message":{"role":"assistant","content":"They met @[Mordecai](spy)."}}]}""");

        var text = await campaign.Assistant().WriteRecordAsync("The ship lands.", "Anna: Stealth 12", "They were tired.", "Nothing yet.");

        Assert.Equal("They met @[Mordecai](spy).", text);
        Assert.All(["The ship lands.", "Anna: Stealth 12", "They were tired.", "Nothing yet."], f => Assert.Contains(f, campaign.Service.Requests[0].Body, StringComparison.Ordinal));
    }

    private static CampaignSession Open(string root) => new(CampaignStore.Open(root), TestPack.Create(), TimeProvider.System);

    private void Write(string text) => this.table.Dm(new PutDocument(new SessionRecord { Id = "record", Day = new DateOnly(2026, 12, 25), Title = "Arrival", Text = text }));

    private SessionRecord Record() => this.table.State.Get<SessionRecord>("record")!;

    private SessionRecord Seen(string memberId) => (SessionRecord)this.table.ViewOf(memberId)["record"];
}
