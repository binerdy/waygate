using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Bundles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Infrastructure.Bundles;
using Waygate.Infrastructure.Storage;

namespace Waygate.App.Views;

public sealed partial class BundlesPage : UserControl
{
    private readonly GameContext game;
    private readonly BundleDesk desk;

    public BundlesPage(GameContext game)
    {
        this.game = game;
        this.desk = game.Bundles!;
        var offers = new Live(game, () => LiveKey.Of(this.desk.Offers, this.desk.Problem, this.desk.LoadingId, this.desk.Percent, this.desk.OpenId), this.Offers);
        var bar = new Live(game, () => LiveKey.Of(this.desk.Open, this.desk.Chosen, game.State.Documents.Count), this.Bar);
        var things = new Live(game, () => LiveKey.Of(this.desk.Open), this.Things);
        var file = Ui.Button(Tr("Open a file"), async () =>
        {
            if (await Files.PickAsync([CampaignStore.Extension]) is { } path)
            {
                await this.desk.OpenFileAsync(path);
            }
        }, Glyph.Library).Tip(Tr("A bundle or any other campaign"));
        var head = Ui.Column(6, Ui.Columns("*,Auto", 12, Ui.Title(Tr("Bundles")), file), Ui.Soft(Tr("Boxes of building blocks: pictures, maps, people, creatures, items and ideas. Pick what you like and link it yourself.")));
        this.Content = Ui.Rows("*,Auto", 0, Ui.Scroll(Ui.Column(18, head, offers, things), 24), bar);
        if (this.desk.Offers is null)
        {
            _ = this.desk.LoadOffersAsync();
        }
    }

    private static string GroupOf(Document document) => document switch
    {
        CatalogEntry entry => entry.Kind,
        GameMap => "Maps",
        _ => "Pictures",
    };

    private static string TitleOf(string group) => group switch
    {
        "Maps" => Tr("Maps"),
        "Pictures" => Tr("Pictures"),
        _ => Tr(group),
    };

    private UIElement Offers()
    {
        if (this.desk.Problem is { } problem)
        {
            return Ui.Row(10, Ui.Text(Read(problem), 14, "DangerBrush"), Ui.Button(Tr("Try again"), this.desk.LoadOffersAsync, Glyph.Refresh));
        }

        return this.desk.Offers switch
        {
            null => Ui.Row(10, new ProgressRing { Width = 18, Height = 18, IsActive = true }, Ui.Soft(Tr("Looking for bundles…"))),
            { Count: 0 } => Ui.Soft(Tr("There are no bundles yet.")),
            var offers => Ui.Flow(14, offers.Select(this.Offer)),
        };
    }

    private Border Offer(BundleOffer offer)
    {
        var text = offer.TextIn(Words.Language);
        var isOpen = this.desk.OpenId == offer.Id;
        var isHere = this.game.Services.Bundles.IsHere(offer);
        var size = Tr($"{offer.Megabytes} MB from GitHub");
        var state = this switch
        {
            _ when this.desk.LoadingId == offer.Id => Ui.Row(8, new ProgressRing { Width = 18, Height = 18, IsActive = true }, Ui.Soft($"{this.desk.Percent} %")),
            _ when isHere => Ui.Row(10, Ui.Button(Tr("Open"), () => this.desk.OpenAsync(offer)).Enabled(!isOpen), Ui.Soft(Tr("On this computer"), 12)),
            _ => Ui.Row(10, Ui.Primary(Tr("Download"), () => this.desk.OpenAsync(offer)), Ui.Soft(size, 12)),
        };
        var card = Ui.Card(Ui.Column(8, Ui.Heading(text.Name), Ui.Soft(text.Summary), state), 16, isOpen ? "PanelRaisedBrush" : "PanelBrush").At(width: 330);
        card.BorderBrush = Ui.Brush(isOpen ? "AccentBrush" : "LineBrush");
        return card;
    }

    private StackPanel? Things()
    {
        if (this.desk.Open is not { } bundle)
        {
            return null;
        }

        var name = this.desk.Offers?.FirstOrDefault(o => o.Id == this.desk.OpenId)?.TextIn(Words.Language).Name ?? bundle.Name;
        var used = bundle.Documents.SelectMany(BundleChoice.PicturesOf).ToHashSet();
        List<string> order = [.. EntryKind.BuiltIn, "Maps", "Pictures"];
        var groups = bundle.Documents.Where(d => !used.Contains(d.Id)).GroupBy(GroupOf).OrderBy(g => order.IndexOf(g.Key) is >= 0 and var place ? place : order.Count);
        return Ui.Column(18, [Ui.Title(name), .. groups.Select(g => this.Group(bundle, g.Key, [.. g.OrderBy(BundleTile.NameOf, Words.Order)]))]);
    }

    private StackPanel Group(Bundle bundle, string group, IReadOnlyList<Document> documents)
    {
        var ids = documents.Select(d => d.Id).ToList();
        var all = new Live(this.game, () => LiveKey.Of(ids.Select(i => (this.desk.Chosen.Contains(i), this.desk.IsThere(i)))), () =>
        {
            var free = ids.Where(i => !this.desk.IsThere(i)).ToList();
            var isAll = free.All(this.desk.Chosen.Contains);
            var title = isAll ? Tr("None of them") : Tr("All of them");
            return free.Count == 0 ? null : Ui.Link(title, () => this.desk.Choose(free, !isAll));
        });
        return Ui.Column(8, Ui.Row(12, Ui.Heading(TitleOf(group)), Ui.Soft($"{documents.Count}"), all), Ui.Flow(12, documents.Select(d => new BundleTile(this.game, bundle, d))));
    }

    private Border? Bar()
    {
        if (this.desk.Open is not { } bundle)
        {
            return null;
        }

        var count = this.desk.Chosen.Count;
        var ids = bundle.Documents.Select(d => d.Id).ToList();
        if (ids.TrueForAll(this.desk.IsThere))
        {
            return null;
        }

        return new Border
        {
            Padding = new Thickness(24, 10, 24, 10),
            Background = Ui.Brush("StageDeepBrush"),
            BorderBrush = Ui.Brush("LineBrush"),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = Ui.Columns("*,Auto,Auto", 10,
                Ui.Soft(count == 0 ? Tr("Click what you want to have in your campaign.") : Tr($"{count} chosen")),
                count == 0 ? Ui.Button(Tr("Choose everything"), () => this.desk.Choose(ids, true)) : Ui.Button(Tr("Choose nothing"), () => this.desk.Choose(ids, false)),
                Ui.Primary(Tr("Add to the campaign"), this.desk.AddAsync, Glyph.Add).Enabled(count > 0)),
        };
    }
}
