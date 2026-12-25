using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;

namespace Waygate.App.Views;

public static class PictureDialog
{
    public static Button Opener(GameContext game, string pictureId, string caption, double height)
    {
        var picture = Ui.Ghost(new PictureView(game, pictureId, Stretch.Uniform).At(height: height), () => OpenAsync(game, pictureId, caption), Tr("Look at the picture"));
        picture.Padding = default;
        return picture;
    }

    public static async Task OpenAsync(GameContext game, string pictureId, string caption)
    {
        var size = Ask.Root?.Size ?? new Windows.Foundation.Size(1100, 800);
        var picture = new PictureView(game, pictureId, Stretch.Uniform).At(width: Math.Clamp(size.Width - 200, 400, 840), height: Math.Clamp(size.Height - 300, 260, 560));
        var words = caption.Length > 0 ? Ui.Rich(caption, _ => { }, 16) : null;
        words?.TextAlignment = TextAlignment.Center;
        var title = caption.Length is > 0 and <= 60 ? Core.Catalog.ReferenceText.ToPlainText(caption) : Tr("Picture");
        if (await Ask.ShowAsync(title, Ui.Column(12, picture, caption.Length > 60 ? words : null), game.IsDungeonMaster ? Tr("Show it to your players") : null, Tr("Close")))
        {
            await ShowDialog.OpenAsync(game, SceneKind.Picture, pictureId, caption);
        }
    }
}
