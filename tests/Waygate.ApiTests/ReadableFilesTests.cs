using Waygate.ApiTests.Support;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Table;
using Waygate.Infrastructure.Sessions;
using Waygate.Infrastructure.Storage;

namespace Waygate.ApiTests;

public sealed class ReadableFilesTests : IAsyncLifetime
{
    // One white pixel.
    private static readonly byte[] Pixel = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private readonly TempDirectory folder = new();
    private CampaignSession session = null!;

    private string Root => this.folder.Combine("The Lantern Road");

    private string Play => Path.Combine(this.Root, "playthroughs", this.session.Store.Playthrough);

    private CatalogEntry Town => this.session.State.Get<CatalogEntry>("town")!;

    public async ValueTask InitializeAsync()
    {
        this.Open();
        await this.session.SendAsync(new PutDocument(new CampaignInfo { Name = "The Lantern Road", PackId = "test" }));
        await this.session.SendAsync(new PutDocument(new CatalogEntry { Id = "town", Kind = EntryKind.Location, Name = "Harrow", Snippets = [new Snippet { Id = "gate", Title = "The gate", Text = "Two towers.\n\nOne of them leans: \"since the flood\", they say.\n" }] }));
        await this.session.SendAsync(new PutDocument(new CatalogEntry { Id = "mara", Name = "Mara", ParentId = "town", Relations = [new Relation { Id = "r", TargetId = "town", Label = "guards" }] }));
        await this.session.SendAsync(new PutDocument(new Character { Id = "anna", Name = "Anna", Status = CharacterStatus.Approved }));
    }

    public async ValueTask DisposeAsync()
    {
        await this.session.DisposeAsync();
        this.folder.Dispose();
    }

    [Fact]
    public async Task APlaceIsATextFileWithNamesNextToIds()
    {
        var town = await this.ReadAsync("story/Location/Harrow.yaml");
        var mara = await this.ReadAsync("story/Person/Mara.yaml");

        const string Expected = """
            kind: Location
            name: Harrow
            snippets:
              - id: gate
                title: The gate
                text: |
                  Two towers.

                  One of them leans: "since the flood", they say.
            id: town

            """;
        Assert.Equal(Expected.ReplaceLineEndings("\n"), town);
        Assert.Contains("parentId: town # Harrow", mara, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnEditWithNotepadReachesTheTableAndCanBeUndone()
    {
        await this.EditAsync("story/Location/Harrow.yaml", t => t.Replace("Two towers.", "Three towers.", StringComparison.Ordinal));

        await this.session.ReadDiskAsync();
        Assert.StartsWith("Three", this.Town.Snippets[0].Text, StringComparison.Ordinal);

        await this.session.SendAsync(new UndoLast());
        Assert.StartsWith("Two", this.Town.Snippets[0].Text, StringComparison.Ordinal);
        Assert.Contains("Two towers.", await this.ReadAsync("story/Location/Harrow.yaml"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ANewFileMayUseNamesInsteadOfIds()
    {
        await this.WriteAsync("story/Event/Flood.yaml", "name: The flood\nparentId: Harrow\nsnippets:\n  - text: |\n      The water comes for @[Mara].\n");

        await this.session.ReadDiskAsync();

        var flood = this.session.State.All<CatalogEntry>().Single(e => e.Name == "The flood");
        Assert.Equal((EntryKind.Event, "town"), (flood.Kind, flood.ParentId));
        Assert.Equal("The water comes for @[Mara](mara).\n", flood.Snippets[0].Text);
        Assert.Contains($"id: {flood.Id}", await this.ReadAsync("story/Event/The flood.yaml"), StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(this.Root, "story/Event/Flood.yaml")));
    }

    [Fact]
    public async Task ACopiedFileBecomesSomethingOfItsOwn()
    {
        await this.WriteAsync("story/Person/Mara - Copy.yaml", (await this.ReadAsync("story/Person/Mara.yaml")).Replace("name: Mara", "name: Mira", StringComparison.Ordinal));

        await this.session.ReadDiskAsync();

        Assert.Equal("Mara", this.session.State.Get<CatalogEntry>("mara")!.Name);
        Assert.NotEqual("mara", this.session.State.All<CatalogEntry>().Single(e => e.Name == "Mira").Id);
    }

    [Fact]
    public async Task AnOptionThatNoLongerExistsIsNoMistake()
    {
        await this.EditAsync("campaign.yaml", t => t + "allowsPhysicalDice: false\n");

        await this.session.ReadDiskAsync();

        Assert.Empty(this.session.Store.Issues);
    }

    [Fact]
    public async Task AMistakeIsReportedWithItsLineAndNothingIsLost()
    {
        await this.EditAsync("story/Location/Harrow.yaml", t => t.Replace("    title:", "\ttitle:", StringComparison.Ordinal));

        await this.session.ReadDiskAsync();

        var issue = Assert.Single(this.session.Store.Issues);
        Assert.Equal(("story/Location/Harrow.yaml", 5), (issue.File, issue.Line));
        Assert.Contains("tab", issue.Text, StringComparison.Ordinal);
        Assert.Equal("The gate", this.Town.Snippets[0].Title);

        await this.session.SendAsync(new PutDocument(this.Town with { Name = "Harrow Town" }));
        Assert.Empty(this.session.Store.Issues);
        Assert.Contains("Harrow Town", await this.ReadAsync("story/Location/Harrow Town.yaml"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ABrokenFileIsKeptWhenWaygateHasToWriteIt()
    {
        await this.WriteAsync("story/Location/Harrow.yaml", "name: \"Harrow");
        await this.session.ReadDiskAsync();

        await this.session.SendAsync(new PutDocument(this.Town with { Alias = "The Leaning Town" }));

        Assert.Equal("name: \"Harrow", await this.ReadAsync("story/Location/Harrow.yaml.broken"));
        Assert.Contains("alias: The Leaning Town", await this.ReadAsync("story/Location/Harrow.yaml"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AWrongFieldNameIsPointedOut()
    {
        await this.EditAsync("story/Person/Mara.yaml", t => t + "nickname: Red\n");

        await this.session.ReadDiskAsync();

        Assert.Contains("\"nickname\"", Assert.Single(this.session.Store.Issues).Text, StringComparison.Ordinal);
        Assert.Equal("Mara", this.session.State.Get<CatalogEntry>("mara")!.Name);
    }

    [Fact]
    public async Task ADeletedFileRemovesTheEntryButAMovedCampaignDoesNot()
    {
        File.Delete(Path.Combine(this.Root, "story/Person/Mara.yaml"));
        await this.session.ReadDiskAsync();
        Assert.Null(this.session.State.Get<CatalogEntry>("mara"));

        File.Delete(Path.Combine(this.Root, "campaign.yaml"));
        Directory.Delete(Path.Combine(this.Root, "story"), true);
        await this.session.ReadDiskAsync();
        Assert.NotNull(this.session.State.Get<CatalogEntry>("town"));
    }

    [Fact]
    public async Task APictureIsANormalFileAndAFileBecomesAPicture()
    {
        await File.WriteAllBytesAsync(Path.Combine(Directory.CreateDirectory(Path.Combine(this.Root, "pictures")).FullName, "The old bridge.png"), Pixel);
        await this.session.ReadDiskAsync();

        var picture = this.session.State.All<Picture>().Single();
        Assert.Equal("The old bridge", picture.Name);
        Assert.Equal(Pixel, (await this.session.GetPictureAsync(picture.Id))!.Bytes);

        await this.session.SendAsync(new PutDocument(picture with { Name = "The new bridge" }));
        Assert.True(File.Exists(Path.Combine(this.Root, "pictures/The new bridge.png")));
        await this.session.SendAsync(new RemoveDocument(picture.Id));
        Assert.Empty(Directory.GetFiles(Path.Combine(this.Root, "pictures")));
        await this.session.SendAsync(new UndoLast());
        Assert.Equal(Pixel, (await this.session.GetPictureAsync(picture.Id))!.Bytes);
    }

    [Fact]
    public async Task EveryPlaythroughHasItsOwnHeroesAndKnowledge()
    {
        await this.session.SendAsync(new SetUnlocks("town", [Unlock.Name, "gate"], ["anna"], true));
        await this.session.SendAsync(new PutDocument(new GameMap { Id = "map", Name = "Square", Markers = [new MapMarker { Id = "hero", TargetId = "anna", Cell = new Cell(2, 3) }, new MapMarker { Id = "well", Label = "Well" }] }));
        await this.session.SendAsync(new PutDocument(new Battle { Id = "ambush", Name = "Ambush" }));
        await this.session.SendAsync(new TellStory("It begins.", []));
        var first = this.session.Store.Playthrough;
        Assert.Contains("- gate # The gate", await File.ReadAllTextAsync(Path.Combine(this.Play, "known.yaml")), StringComparison.Ordinal);
        var second = CampaignLibrary.NewPlaythrough(this.Root, "Monday group");

        await this.ReopenAsync(second);
        Assert.Empty(this.session.State.All<Character>());
        Assert.Empty(this.session.State.All<LogEntry>());
        Assert.Empty(this.Town.Unlocks);
        Assert.Equal(["well"], this.session.State.Get<GameMap>("map")!.Markers.Select(m => m.Id));
        Assert.NotNull(this.session.State.Get<Battle>("ambush"));
        await this.session.SendAsync(new PutDocument(this.Town with { Alias = "Shared" }));

        await this.ReopenAsync(first);
        Assert.Equal("Shared", this.Town.Alias);
        Assert.True(this.Town.IsKnownTo("anna"));
        Assert.Equal(2, this.session.State.Get<GameMap>("map")!.Markers.Count);
        Assert.Contains(this.session.State.All<LogEntry>(), e => e.Text == "It begins.");
    }

    [Fact]
    public async Task ANewPlaythroughBeginsWithTheHeroesThatWereKept()
    {
        await this.session.SendAsync(new PutDocument(this.session.State.Get<Character>("anna")! with { MemberId = "someone" }));
        await this.session.SendAsync(new SetUnlocks("town", [Unlock.Name], ["anna"], true));
        this.session.Store.KeepAsStart();
        await this.session.SendAsync(new RemoveDocument("anna"));

        await this.ReopenAsync(CampaignLibrary.NewPlaythrough(this.Root, "Monday group"));

        Assert.Null(this.session.State.Get<Character>("anna")!.MemberId);
        Assert.True(this.Town.IsKnownTo("anna"));
    }

    [Fact]
    public async Task ANoteBelongsToTheCampaignOrToOnePlaythrough()
    {
        await this.session.SendAsync(new PutDocument(new Note { Id = "plan", Title = "Plan", Text = "For every group" }));
        await this.session.SendAsync(new PutDocument(new Note { Id = "mood", Title = "Mood", Text = "Only tonight", IsOnlyThisPlaythrough = true }));
        Assert.True(File.Exists(Path.Combine(this.Root, "notes/Plan.yaml")));
        Assert.True(File.Exists(Path.Combine(this.Play, "notes/Mood.yaml")));

        await this.ReopenAsync(CampaignLibrary.NewPlaythrough(this.Root, "Monday group"));

        Assert.NotNull(this.session.State.Get<Note>("plan"));
        Assert.Null(this.session.State.Get<Note>("mood"));
    }

    [Fact]
    public async Task KnowledgeAndLogCanBeEditedToo()
    {
        await this.session.SendAsync(new TellStory("One", []));
        await this.session.SendAsync(new TellStory("Two", []));
        await File.WriteAllTextAsync(Path.Combine(this.Play, "known.yaml"), "Anna:\n  Harrow: [name, gate]\n");
        var log = Path.Combine(this.Play, "log.yaml");
        await File.WriteAllTextAsync(log, (await File.ReadAllTextAsync(log)).Replace("text: Two", "text: Second", StringComparison.Ordinal));

        await this.session.ReadDiskAsync();

        Assert.True(this.Town.IsUnlocked("gate", ["anna"]));
        Assert.Equal(["One", "Second"], this.session.State.All<LogEntry>().OrderBy(e => e.At).Select(e => e.Text));
    }

    [Fact]
    public async Task ACutOffLogKeepsItsOtherLines()
    {
        await this.session.SendAsync(new TellStory("One", []));
        await this.session.DisposeAsync();
        await File.AppendAllTextAsync(Path.Combine(this.Root, "playthroughs/Playthrough 1/log.yaml"), "- id: x\n  text: \"cut o");

        this.Open();

        Assert.Equal("One", this.session.State.All<LogEntry>().Single().Text);
        Assert.Single(this.session.Store.Issues);
    }

    [Fact]
    public async Task ACampaignOpensOnlyOnce()
    {
        Assert.Throws<Core.RuleException>(() => CampaignStore.Open(this.Root));
        await this.session.DisposeAsync();
        this.Open();
    }

    [Fact]
    public async Task ACopyToPassOnContainsNoPlaythrough()
    {
        var file = this.folder.Combine("copy.waygate");
        this.session.Store.CopyTo(file, false);
        var library = new CampaignLibrary(this.folder.Combine("other"));

        library.Import(file);
        await using var opened = library.Open(library.List()[0].Path, [TestPack.Create()]);

        Assert.Equal("Harrow", opened.State.Get<CatalogEntry>("town")!.Name);
        Assert.Empty(opened.State.All<Character>());
    }

    [Fact]
    public async Task AnInterruptedChangeIsFinishedOnTheNextStart()
    {
        var number = this.session.State.Revision + 1;
        var revision = new Revision(number, TimeProvider.System.GetUtcNow(), null, "Rename", [new DocumentChange("town", this.Town, this.Town with { Name = "Harrowgate" })]);
        await this.session.DisposeAsync();
        await File.WriteAllTextAsync(Path.Combine(this.Root, "playthroughs/Playthrough 1/system/unfinished.json"), System.Text.Json.JsonSerializer.Serialize(revision, Core.WaygateJson.Options));

        this.Open();

        Assert.Equal("Harrowgate", this.Town.Name);
        Assert.Equal(number, this.session.State.Revision);
        await this.session.SendAsync(new UndoLast());
        Assert.Equal("Harrow", this.Town.Name);
    }

    private void Open(string? playthrough = null) => this.session = new CampaignSession(CampaignStore.Open(this.Root, playthrough), TestPack.Create(), TimeProvider.System, backupFolder: this.folder.Combine("backups"));

    private async Task ReopenAsync(string playthrough)
    {
        await this.session.DisposeAsync();
        this.Open(playthrough);
    }

    private async Task<string> ReadAsync(string file) => (await File.ReadAllTextAsync(Path.Combine(this.Root, file))).ReplaceLineEndings("\n");

    private async Task WriteAsync(string file, string text)
    {
        var path = Path.Combine(this.Root, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, text);
    }

    private async Task EditAsync(string file, Func<string, string> edit) => await this.WriteAsync(file, edit(await this.ReadAsync(file)));
}
