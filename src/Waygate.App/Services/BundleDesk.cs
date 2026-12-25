using Waygate.Core;
using Waygate.Infrastructure.Bundles;
using Waygate.Infrastructure.Sessions;

namespace Waygate.App.Services;

// Keeps downloads, the open bundle and what was ticked while the Dungeon Master looks at other pages.
public sealed class BundleDesk(GameContext game, CampaignSession session)
{
    private readonly HashSet<string> ticked = [];

    public IReadOnlyList<BundleOffer>? Offers { get; private set; }

    public string? Problem { get; private set; }

    public string? LoadingId { get; private set; }

    public int Percent { get; private set; }

    public Bundle? Open { get; private set; }

    public string? OpenId { get; private set; }

    public IReadOnlySet<string> Chosen => this.ticked;

    public async Task LoadOffersAsync()
    {
        this.Problem = null;
        game.Refresh();
        try
        {
            this.Offers = await game.Services.Bundles.OffersAsync();
        }
        catch (RuleException exception)
        {
            this.Problem = exception.Message;
        }

        game.Refresh();
    }

    public Task OpenAsync(BundleOffer offer) => this.TakeAsync(offer.Id, () => game.Services.Bundles.OpenAsync(offer, percent =>
    {
        this.Percent = percent;
        game.Refresh();
    }));

    public Task OpenFileAsync(string path) => this.TakeAsync(string.Empty, () => game.Services.Bundles.OpenFileAsync(path));

    public bool IsThere(string id) => game.State.Documents.ContainsKey(id);

    public void Choose(IEnumerable<string> ids, bool isChosen)
    {
        foreach (var id in ids.Where(i => !this.IsThere(i)))
        {
            _ = isChosen ? this.ticked.Add(id) : this.ticked.Remove(id);
        }

        game.Refresh();
    }

    public async Task AddAsync()
    {
        var count = this.ticked.Count;
        var outcome = await session.AddFromBundleAsync(this.Open!, this.ticked);
        if (outcome.Error is { } error)
        {
            Toaster.Fail(error);
            return;
        }

        this.ticked.Clear();
        game.Refresh();
        Toaster.Say(Tr($"{count} added. Nothing is linked and your players see nothing of it yet."));
    }

    private async Task TakeAsync(string id, Func<Task<Bundle>> open)
    {
        if (this.LoadingId is not null)
        {
            return;
        }

        this.LoadingId = id;
        this.Percent = 0;
        game.Refresh();
        try
        {
            this.Open = await open();
            this.OpenId = id;
            this.ticked.Clear();
        }
        catch (RuleException exception)
        {
            Toaster.Fail(exception.Message);
        }
        finally
        {
            this.LoadingId = null;
            game.Refresh();
        }
    }
}
