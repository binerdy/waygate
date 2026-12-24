using System.Text;
using Microsoft.Data.Sqlite;
using Waygate.ApiTests.Support;
using Waygate.Core;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Table;
using Waygate.Infrastructure.Ai;
using Waygate.Infrastructure.Sessions;
using Waygate.Infrastructure.Storage;

namespace Waygate.ApiTests;

public sealed class StorageTests : IDisposable
{
    private readonly TempDirectory folder = new();

    public void Dispose() => this.folder.Dispose();

    [Fact]
    public async Task ACampaignIsListedAndOpensAgain()
    {
        var library = new CampaignLibrary(this.folder.Path);
        await using (var session = await library.CreateAsync(new CampaignInfo { Name = "The Lantern Road", PackId = "test" }, TestPack.Create()))
        {
            await session.SendAsync(new PutDocument(new CatalogEntry { Id = "inn", Name = "The Inn" }));
        }

        var file = Assert.Single(library.List());
        await using var opened = library.Open(file.Path, [TestPack.Create()]);

        Assert.True(file.IsOwn);
        Assert.Equal("The Lantern Road", file.Name);
        Assert.Equal("The Inn", opened.State.Get<CatalogEntry>("inn")!.Name);
    }

    [Fact]
    public async Task AMissingRulePackIsExplained()
    {
        var library = new CampaignLibrary(this.folder.Path);
        await (await library.CreateAsync(new CampaignInfo { Name = "Lost", PackId = "test" }, TestPack.Create())).DisposeAsync();

        var problem = Assert.Throws<RuleException>(() => library.Open(library.List()[0].Path, []));

        Assert.Contains("\"test\"", problem.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARemovedCampaignIsKeptAsABackup()
    {
        var library = new CampaignLibrary(this.folder.Path);
        await (await library.CreateAsync(new CampaignInfo { Name = "Oops", PackId = "test" }, TestPack.Create())).DisposeAsync();

        library.Remove(library.List()[0].Path);

        Assert.Empty(library.List());
        var kept = Assert.Single(Directory.GetFiles(library.BackupFolder, "removed-*"));
        library.Import(kept);
        Assert.Equal("Oops", Assert.Single(library.List()).Name);
    }

    [Fact]
    public void AnythingElseCannotBeImported()
    {
        var path = this.folder.Combine("letter.waygate");
        File.WriteAllText(path, "Dear diary");

        Assert.Throws<RuleException>(() => new CampaignLibrary(this.folder.Path).Import(path));
        Assert.Empty(Directory.GetFiles(this.folder.Combine("campaigns")));
    }

    [Fact]
    public async Task AnApiKeyIsNotReadableInTheSettingsFile()
    {
        var path = this.folder.Combine("settings.bin");
        var store = new ProtectedSettings<AiSettings>(path);
        await store.SaveAsync(new AiSettings { ApiKey = "sk-very-secret" });

        Assert.Equal("sk-very-secret", (await store.LoadAsync()).ApiKey);
        if (OperatingSystem.IsWindows())
        {
            Assert.DoesNotContain("sk-very-secret", Encoding.UTF8.GetString(await File.ReadAllBytesAsync(path)), StringComparison.Ordinal);
        }
        else
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
        }
    }

    [Fact]
    public async Task UnreadableSettingsAreSetAside()
    {
        var path = this.folder.Combine("settings.bin");
        await File.WriteAllTextAsync(path, "not settings");

        Assert.Equal(new AiSettings(), await new ProtectedSettings<AiSettings>(path).LoadAsync());
        Assert.True(File.Exists(path + ".unreadable"));
    }

    [Fact]
    public async Task ADamagedCampaignDoesNotHideTheOthers()
    {
        var library = new CampaignLibrary(this.folder.Path);
        await (await library.CreateAsync(new CampaignInfo { Name = "Good" }, TestPack.Create())).DisposeAsync();
        var bad = await library.CreateAsync(new CampaignInfo { Name = "Bad" }, TestPack.Create());
        var path = bad.Store.Path;
        await bad.DisposeAsync();
        await RunAsync(path, c => new SqliteCommand("UPDATE documents SET json = '{}'", c));

        Assert.Equal(["Good"], library.List().Select(c => c.Name));
    }

    [Fact]
    public async Task AChangeThatCouldNotBeWrittenIsNotKept()
    {
        var path = this.folder.Combine("full.waygate");
        await using var session = new CampaignSession(CampaignStore.Open(path), TestPack.Create(), TimeProvider.System);
        await session.SendAsync(new PutDocument(new CampaignInfo { Name = "Kept" }));
        await RunAsync(path, c => new SqliteCommand("CREATE TRIGGER full BEFORE INSERT ON revisions BEGIN SELECT RAISE(ABORT, 'disk full'); END", c));

        var outcome = await session.SendAsync(new TellStory("Lost", []));
        await RunAsync(path, c => new SqliteCommand("DROP TRIGGER full", c));

        Assert.Contains("disk full", outcome.Error, StringComparison.Ordinal);
        Assert.Empty(session.State.All<LogEntry>());
        Assert.Null((await session.SendAsync(new TellStory("Works again", []))).Error);
    }

    private static async Task RunAsync(string path, Func<SqliteConnection, SqliteCommand> create)
    {
        await using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        await connection.OpenAsync();
        await using var command = create(connection);
        await command.ExecuteNonQueryAsync();
    }
}
