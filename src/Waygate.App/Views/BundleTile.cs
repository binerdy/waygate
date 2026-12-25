using Waygate.App.Controls.Boards;
using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Bundles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Infrastructure.Bundles;

namespace Waygate.App.Views;

public sealed partial class BundleTile : UserControl
{
    private const int TileWidth = 196;
    private const int LargeWidth = 840;

    private readonly BundleDesk desk;
    private readonly Bundle bundle;
    private readonly Document document;
    private readonly string? pictureId;

    public BundleTile(GameContext game, Bundle bundle, Document document)
    {
        this.desk = game.Bundles!;
        this.bundle = bundle;
        this.document = document;
        this.pictureId = document is Picture ? document.Id : BundleChoice.PicturesOf(document).FirstOrDefault();
        var name = NameOf(document);
        var excerpt = this.Excerpt();
        var body = Ui.Column(6,
            this.pictureId is null ? null : this.Image(TileWidth * 2, Stretch.UniformToFill).At(height: 116),
            Ui.Text(name, 14, isBold: true, wraps: false),
            excerpt.Length > 0 ? Ui.Soft(excerpt, 12) : null);
        var toggle = Ui.Ghost(body, () => this.desk.Choose([document.Id], !this.desk.Chosen.Contains(document.Id)), name);
        toggle.VerticalContentAlignment = VerticalAlignment.Top;
        var look = Ui.IconButton(Glyph.Eye, Tr($"Look at {name}"), this.LookAsync);
        look.Background = Ui.Brush("StageDeepBrush");
        var mark = new Live(game, () => LiveKey.Of(this.desk.Chosen.Contains(document.Id), this.desk.IsThere(document.Id)), this.Mark) { IsHitTestVisible = false };
        this.Content = Ui.Layers(toggle, mark, look.Align(HorizontalAlignment.Right, VerticalAlignment.Top).Margin(0, 4, 4)).At(width: TileWidth + 16, height: this.pictureId is null ? 118 : 210);
    }

    public static string NameOf(Document document) => document switch
    {
        CatalogEntry entry => entry.Name,
        GameMap map => map.Name,
        Picture picture => picture.Name,
        _ => string.Empty,
    };

    private string Excerpt()
    {
        const int Longest = 90;
        var text = this.document is CatalogEntry entry ? ReferenceText.ToPlainText(entry.Snippets.Select(s => s.Text).FirstOrDefault(t => t.Length > 0)) : string.Empty;
        return text.Length <= Longest ? text : $"{text[..Longest].TrimEnd()}…";
    }

    private Border Mark()
    {
        var isThere = this.desk.IsThere(this.document.Id);
        var isChosen = this.desk.Chosen.Contains(this.document.Id);
        var sign = isChosen ? Ui.Chip("✓", "AccentBrush", "OnAccentBrush") : null;
        return new Border
        {
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(isChosen ? 2 : 1),
            BorderBrush = Ui.Brush(isChosen ? "AccentBrush" : "LineBrush"),
            Child = (isThere ? Ui.Chip(Tr("In your campaign")) : sign)?.Align(HorizontalAlignment.Left, VerticalAlignment.Top).Margin(6, 6),
        };
    }

    private Border Image(int width, Stretch stretch)
    {
        var image = new Image { Stretch = stretch };
        image.Loaded += async (_, _) =>
        {
            if (image.Source is null && await Task.Run(() => this.bundle.PictureBytes(this.pictureId!) is { } bytes ? PictureShelf.Fit(bytes, width) : null) is { } small)
            {
                image.Source = await GameContext.DecodeAsync(small);
            }
        };
        return new Border { CornerRadius = new CornerRadius(8), Background = Ui.Brush("StageDeepBrush"), Child = image };
    }

    private Task LookAsync()
    {
        var picture = this.pictureId is null ? null : this.Image(LargeWidth, Stretch.Uniform).At(height: 360);
        var texts = this.document is CatalogEntry entry ? entry.Snippets.Where(s => s.Text.Length > 0).Select(s => Ui.Column(3, s.Title.Length > 0 ? Ui.Text(s.Title, isBold: true) : null, Prose.Of(ReferenceText.ToPlainText(s.Text)))) : [];
        var content = Ui.Scroll(Ui.Column(14, [picture, .. texts]));
        content.MaxHeight = 620;
        return Ask.ShowAsync(NameOf(this.document), content.At(width: 620), null, Tr("Close"));
    }
}
