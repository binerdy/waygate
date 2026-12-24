using System.Runtime.CompilerServices;
using Waygate.ApiTests.Support;
using Waygate.Core.Battles;
using Waygate.Core.Catalog;
using Waygate.Infrastructure.Storage;

namespace Waygate.ApiTests;

public sealed class DemoTests : IDisposable
{
    private readonly TempDirectory folder = new();

    public void Dispose() => this.folder.Dispose();

    [Fact]
    public async Task TheDemoCampaignCanBeImportedAndSurvivesBeingWrittenAgain()
    {
        var library = new CampaignLibrary(this.folder.Path);
        library.Import(Path.Combine(Repository(), "demos", "the-thirteenth-stroke.waygate"));
        var file = library.List().Single();

        await using var session = library.Open(file.Path, [TestPack.Create() with { Id = file.PackId }]);
        var state = session.State;
        Assert.Empty(session.Store.Issues);
        Assert.NotEmpty(state.All<Battle>());
        Assert.All(state.All<Picture>(), p => Assert.NotNull(session.Store.GetPicture(p.Id)));

        using var copy = CampaignStore.Open(this.folder.Combine("copy"));
        copy.Replace(state.Documents.Values);
        copy.Dispose();
        using var again = CampaignStore.Open(this.folder.Combine("copy"));
        Assert.Empty(again.Issues);
        foreach (var (id, document) in again.Load().Documents)
        {
            Assert.Equal(Json(state.Documents[id]), Json(document));
        }

        Assert.Equal(state.Documents.Count, again.Load().Documents.Count);
    }

    private static string Json(Core.Campaigns.Document document) => System.Text.Json.JsonSerializer.Serialize(document, Core.WaygateJson.Options);

    private static string Repository([CallerFilePath] string file = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, "..", ".."));
}
