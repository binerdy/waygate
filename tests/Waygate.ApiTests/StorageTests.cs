using System.Collections.Concurrent;
using System.Text;
using Waygate.ApiTests.Support;
using Waygate.Core;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Table;
using Waygate.Infrastructure.Ai;
using Waygate.Infrastructure.Sessions;
using Waygate.Infrastructure.Storage;
using Waygate.Infrastructure.Storage.Disk;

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

    [Theory]
    [InlineData(300)]
    [InlineData(4000)]
    public async Task AVirusScannerLookingAtNewFilesDoesNotSpoilAnImport(int milliseconds)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Elsewhere a scanner does not keep others from a file; only .NET programs lock each other out.");
        var library = new CampaignLibrary(this.folder.Path);
        await (await library.CreateAsync(new CampaignInfo { Name = "Watched", PackId = "test" }, TestPack.Create())).DisposeAsync();
        library.Remove(library.List()[0].Path);
        var kept = Assert.Single(Directory.GetFiles(library.BackupFolder, "removed-*"));
        var scans = new ConcurrentBag<Task>();
        using var watcher = new FileSystemWatcher(this.folder.Combine("campaigns")) { IncludeSubdirectories = true };
        watcher.Created += (_, e) => scans.Add(Task.Run(() => HoldAsync(e.FullPath, milliseconds)));
        watcher.EnableRaisingEvents = true;

        library.Import(kept);

        await Task.WhenAll(scans);
        Assert.Equal("Watched", Assert.Single(library.List()).Name);

        static async Task HoldAsync(string path, int milliseconds)
        {
            while (File.Exists(path))
            {
                try
                {
                    await using var held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    await Task.Delay(milliseconds, TestContext.Current.CancellationToken);
                    return;
                }
                catch (IOException)
                {
                    // Still being written.
                }
            }
        }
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
        await File.WriteAllTextAsync(Path.Combine(path, "campaign.yaml"), "name: Bad\nsummary: \"no end");

        Assert.Equal(["Bad", "Good"], library.List().Select(c => c.Name).Order(StringComparer.Ordinal));
        Assert.Contains("line 2", library.List().Single(c => c.Name == "Bad").Problem, StringComparison.Ordinal);
        Assert.Contains("line 2", Assert.Throws<RuleException>(() => library.Open(path, [TestPack.Create()])).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFileThatAnotherProgramHoldsForAMomentIsWrittenAnyway()
    {
        var disk = new DiskFolder(this.folder.Path);
        var held = new FileStream(this.folder.Combine("known.yaml.new~"), FileMode.Create, FileAccess.Write, FileShare.None);
        var writing = Task.Run(() => disk.WriteText("known.yaml", "crow"), TestContext.Current.CancellationToken);
        await Task.Delay(40, TestContext.Current.CancellationToken);
        await held.DisposeAsync();
        await writing;

        Assert.Equal("crow", disk.ReadText("known.yaml"));
    }

    [Fact]
    public async Task AChangeThatCouldNotBeWrittenIsNotKept()
    {
        var path = this.folder.Combine("full");
        await using var session = new CampaignSession(CampaignStore.Open(path), TestPack.Create(), TimeProvider.System);
        await session.SendAsync(new PutDocument(new CampaignInfo { Name = "Kept" }));
        var obstacle = Path.Combine(path, "playthroughs", session.Store.Playthrough, "log.yaml");
        Directory.CreateDirectory(obstacle);

        var outcome = await session.SendAsync(new TellStory("Lost", []));
        Directory.Delete(obstacle);

        Assert.Contains("could not be saved", outcome.Error, StringComparison.Ordinal);
        Assert.Empty(session.State.All<LogEntry>());
        Assert.Null((await session.SendAsync(new TellStory("Works again", []))).Error);
    }
}
