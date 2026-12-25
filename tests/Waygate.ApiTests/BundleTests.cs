using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Waygate.ApiTests.Support;
using Waygate.Core;
using Waygate.Core.Bundles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Table;
using Waygate.Infrastructure.Bundles;
using Waygate.Infrastructure.Storage;

namespace Waygate.ApiTests;

public sealed class BundleTests : IDisposable
{
    private static readonly string PictureId = Convert.ToHexStringLower(SHA256.HashData(HostedTable.Pixel()));

    private readonly TempDirectory folder = new();
    private readonly FileServer server = new();
    private readonly HttpClient http;

    public BundleTests() => this.http = new HttpClient(this.server);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task WhatWasChosenArrivesWithItsPictureAndWithoutLooseEnds()
    {
        var shelf = this.Shelf();
        var bundle = await shelf.OpenFileAsync(await this.PackAsync(), Token);
        await using var session = await this.NewCampaignAsync();

        var outcome = await session.AddFromBundleAsync(bundle, new HashSet<string> { "cook", "cellar" }, Token);

        Assert.True(outcome.IsAccepted, outcome.Error);
        var cook = session.State.Get<CatalogEntry>("cook")!;
        Assert.Equal("Never enter the pantry.", cook.Snippets[0].Text);
        Assert.Empty(cook.Relations);
        Assert.Null(cook.ParentId);
        Assert.Equal(PictureId, Assert.Single(cook.PictureIds));
        Assert.NotNull(await session.GetPictureAsync(PictureId, Token));
        Assert.Null(session.State.Get<CatalogEntry>("pantry"));
        Assert.NotNull(session.State.Get<GameMap>("cellar"));

        await session.SendAsync(new UndoLast(), Token);
        Assert.Null(session.State.Get<CatalogEntry>("cook"));
        Assert.Null(session.State.Get<GameMap>("cellar"));
    }

    [Fact]
    public async Task ThingsChosenTogetherStayLinked()
    {
        var bundle = await this.Shelf().OpenFileAsync(await this.PackAsync(), Token);

        var taken = BundleChoice.Take(CampaignState.From([]), bundle.Documents, new HashSet<string> { "cook", "pantry" });

        var cook = taken.OfType<CatalogEntry>().Single(e => e.Id == "cook");
        Assert.Equal("pantry", Assert.Single(cook.Relations).TargetId);
        Assert.Equal("Never enter @[the pantry](pantry).", cook.Snippets[0].Text);
    }

    [Fact]
    public async Task AddingAgainNeverOverwritesWhatTheDungeonMasterChanged()
    {
        var bundle = await this.Shelf().OpenFileAsync(await this.PackAsync(), Token);
        await using var session = await this.NewCampaignAsync();
        await session.AddFromBundleAsync(bundle, new HashSet<string> { "cook" }, Token);
        await session.SendAsync(new PutDocument(session.State.Get<CatalogEntry>("cook")! with { Name = "My own cook" }), Token);

        await session.AddFromBundleAsync(bundle, new HashSet<string> { "cook", "pantry" }, Token);

        Assert.Equal("My own cook", session.State.Get<CatalogEntry>("cook")!.Name);
        Assert.NotNull(session.State.Get<CatalogEntry>("pantry"));
    }

    [Fact]
    public async Task ABundleIsDownloadedOnceAndCheckedFirst()
    {
        var content = await File.ReadAllBytesAsync(await this.PackAsync(), Token);
        this.Publish(content, Convert.ToHexStringLower(SHA256.HashData(content)));
        var shelf = this.Shelf();
        var offer = Assert.Single(await shelf.OffersAsync(Token));
        Assert.Equal("Paket", offer.TextIn("de").Name);
        Assert.Equal("Box", offer.TextIn("fr").Name);
        Assert.False(shelf.IsHere(offer));

        var bundle = await shelf.OpenAsync(offer, _ => { }, Token);
        Assert.Contains(bundle.Documents, d => d.Id == "cook");
        Assert.True(shelf.IsHere(offer));

        this.server.Files.Clear();
        offer = Assert.Single(await shelf.OffersAsync(Token));
        Assert.NotEmpty((await shelf.OpenAsync(offer, _ => { }, Token)).Documents);
    }

    [Fact]
    public async Task ADifferentFileIsThrownAway()
    {
        this.Publish(await File.ReadAllBytesAsync(await this.PackAsync(), Token), new string('0', 64));
        var shelf = this.Shelf();
        var offer = Assert.Single(await shelf.OffersAsync(Token));

        await Assert.ThrowsAsync<RuleException>(() => shelf.OpenAsync(offer, _ => { }, Token));

        Assert.False(shelf.IsHere(offer));
        Assert.Empty(Directory.GetDirectories(this.folder.Combine("bundles")));
    }

    [Fact]
    public async Task WithoutAConnectionAndAListTheReasonIsTold() =>
        Assert.Contains("internet connection", (await Assert.ThrowsAsync<RuleException>(() => this.Shelf().OffersAsync(Token))).Message, StringComparison.Ordinal);

    [Fact]
    public async Task OnlyCampaignFilesAreOpened()
    {
        var path = this.folder.Combine("letter.waygate");
        await File.WriteAllTextAsync(path, "Dear friend", Token);

        await Assert.ThrowsAsync<RuleException>(() => this.Shelf().OpenFileAsync(path, Token));
    }

    [Fact]
    public async Task ThePublishedBundlesAreWhatTheirListPromises()
    {
        var bundles = Path.Combine(Repository.Root, "bundles");
        var offers = JsonSerializer.Deserialize<List<BundleOffer>>(await File.ReadAllBytesAsync(Path.Combine(bundles, "bundles.json"), Token), WaygateJson.Options)!;
        Assert.Equal(["pirate", "tavern", "wizard"], offers.Select(o => o.Id).Order(StringComparer.Ordinal));
        foreach (var offer in offers)
        {
            var file = Path.Combine(bundles, offer.File);
            var content = await File.ReadAllBytesAsync(file, Token);
            Assert.Equal((offer.Size, offer.Sha256), (content.Length, Convert.ToHexStringLower(SHA256.HashData(content))));
            Assert.All(["en", "de", "fr", "it"], l => Assert.True(offer.Texts.ContainsKey(l)));

            var bundle = await this.Shelf().OpenFileAsync(file, Token);
            var entries = bundle.Documents.OfType<CatalogEntry>().ToList();
            Assert.All(entries, e => Assert.True(e.ParentId is null && e.Relations.Count == 0 && e.Unlocks.Count == 0 && e.Snippets.All(s => ReferenceText.TargetsIn(s.Text).Count == 0), e.Name));
            Assert.All(bundle.Documents.SelectMany(BundleChoice.PicturesOf), id => Assert.NotNull(bundle.PictureBytes(id)));

            await using var session = await this.NewCampaignAsync();
            var outcome = await session.AddFromBundleAsync(bundle, bundle.Documents.Select(d => d.Id).ToHashSet(), Token);
            Assert.True(outcome.IsAccepted, outcome.Error);
            Assert.Equal(bundle.Documents.Count, session.State.Documents.Values.Count(d => d is CatalogEntry or GameMap or Picture));
        }
    }

    [Fact]
    public void PlayersCannotAddAnything()
    {
        var table = new TestTable();

        table.Refused(TestTable.AnnaMember, new AddFromBundle([new CatalogEntry { Id = "gold" }], "Box"));
        Assert.NotNull(table.Engine.Execute(Actor.DungeonMaster, new AddFromBundle([new Note()], "Box")).Error);
    }

    public void Dispose()
    {
        this.http.Dispose();
        this.server.Dispose();
        this.folder.Dispose();
    }

    private BundleShelf Shelf() => new(this.folder.Combine("bundles"), this.http);

    private Task<Infrastructure.Sessions.CampaignSession> NewCampaignAsync() => new CampaignLibrary(this.folder.Combine("data")).CreateAsync(new CampaignInfo { Name = "Mine" }, TestPack.Create());

    private void Publish(byte[] content, string sha256)
    {
        var offer = new BundleOffer { Id = "box", File = "box.waygate", Size = content.Length, Sha256 = sha256, Texts = new Dictionary<string, BundleText> { ["en"] = new("Box", "Things"), ["de"] = new("Paket", "Dinge") } };
        this.server.Files["bundles.json"] = JsonSerializer.SerializeToUtf8Bytes(new[] { offer }, WaygateJson.Options);
        this.server.Files["box.waygate"] = content;
    }

    private async Task<string> PackAsync()
    {
        var source = new CampaignLibrary(this.folder.Combine($"source-{Guid.NewGuid():N}"));
        await using var session = await source.CreateAsync(new CampaignInfo { Name = "Box" }, TestPack.Create());
        await session.AddPictureAsync(HostedTable.Pixel(), "The cook", [], Token);
        await session.SendAsync(new PutDocument(new CatalogEntry { Id = "pantry", Kind = EntryKind.Location, Name = "The pantry" }), Token);
        await session.SendAsync(
            new PutDocument(new CatalogEntry
            {
                Id = "cook",
                Name = "The cook",
                ParentId = "pantry",
                PictureIds = [PictureId],
                Snippets = [new Snippet { Text = "Never enter @[the pantry](pantry)." }],
                Relations = [new Relation { TargetId = "pantry", Label = "guards" }],
            }),
            Token);
        await session.SendAsync(new PutDocument(new GameMap { Id = "cellar", Name = "Cellar", PictureId = PictureId, Markers = [new MapMarker { TargetId = "cook" }] }), Token);
        var file = this.folder.Combine($"{Guid.NewGuid():N}.waygate");
        session.Store.CopyTo(file, false);
        return file;
    }

    private sealed class FileServer : HttpMessageHandler
    {
        public Dictionary<string, byte[]> Files { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(this.Files.TryGetValue(request.RequestUri!.Segments[^1], out var bytes)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}
