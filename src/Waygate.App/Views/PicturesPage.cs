using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public sealed partial class PicturesPage : UserControl
{
    private readonly GameContext game;
    private readonly PictureFilter filter;

    public PicturesPage(GameContext game)
    {
        this.game = game;
        this.filter = new PictureFilter(game, game.Refresh);
        var tools = Ui.Row(8, Ui.Primary(Tr("Add a picture"), () => PicturePicker.UploadAsync(game), Glyph.Upload), Ui.Button(Tr("Paint with AI"), () => PicturePicker.PaintAsync(game, string.Empty), Glyph.Bot));
        var gallery = new Live(game, () => LiveKey.Of(this.filter.Key, game.State.All<Picture>(), game.State.Scene), this.Gallery);
        this.Content = Ui.Scroll(Ui.Column(18, Ui.Columns("*,Auto", 12, Ui.Title(Tr("Pictures")), tools), this.filter.Bar, gallery), 24);
    }

    public static MapGrid GridFor(Picture picture)
    {
        var cell = Math.Max(24, Math.Round(Math.Max(picture.Width, picture.Height) / 28.0));
        return new MapGrid { CellSize = cell, Columns = Math.Max(1, (int)(picture.Width / cell)), Rows = Math.Max(1, (int)(picture.Height / cell)) };
    }

    private UIElement Gallery()
    {
        if (!this.game.State.All<Picture>().Any())
        {
            return Ui.Empty(Glyph.Picture, Tr("No pictures yet"), Tr("Portraits, places, handouts, maps: everything you add here can be shown to your players with one click."));
        }

        var found = this.filter.Found();
        return found.Count == 0 ? Ui.Soft(Tr("Nothing found.")) : Ui.Flow(14, found.Select(this.Tile));
    }

    private Border Tile(Picture picture)
    {
        var isShown = this.game.State.Scene is { Kind: SceneKind.Picture } scene && scene.TargetId == picture.Id;
        var show = isShown
            ? Ui.Button(Tr("Hide"), () => this.game.SendAsync(new ShowScene(SceneKind.Nothing, null, string.Empty, [])), Glyph.EyeOff)
            : Ui.Primary(Tr("Show"), () => ShowDialog.OpenAsync(this.game, SceneKind.Picture, picture.Id, string.Empty), Glyph.Eye);
        var map = Ui.IconButton(Glyph.Map, Tr("Make a map from it"), async () =>
        {
            var made = new GameMap { Name = picture.Name, PictureId = picture.Id, Grid = GridFor(picture) };
            await this.game.SendAsync(new PutDocument(made, "Add a map"));
            this.game.Open(made.Id);
        });
        var name = Ui.Ghost(Ui.Text(picture.Name, wraps: false).At(maxWidth: 190), async () =>
        {
            if (await Ask.TextAsync(Tr("Name of the picture"), text: picture.Name) is { } text)
            {
                await this.game.SendAsync(new PutDocument(picture with { Name = text }, "Rename a picture"));
            }
        }, Tr("Rename"));
        return Ui.Card(Ui.Column(8, Ui.Ghost(new PictureView(this.game, picture.Id).At(width: 220, height: 150), () => PictureDialog.OpenAsync(this.game, picture.Id, string.Empty), Tr($"Look at {picture.Name}")), name, Ui.Row(4, show, map, Ui.IconButton(Glyph.Delete, Tr("Remove"), async () =>
        {
            if (await Ask.ConfirmAsync(Tr("Remove this picture?"), Tr("Entries and maps that use it lose it. You can undo this."), Tr("Remove")))
            {
                await this.game.SendAsync(new RemoveDocument(picture.Id));
            }
        }))), 12);
    }
}
