using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public static class ShowDialog
{
    public static async Task OpenAsync(GameContext game, SceneKind kind, string targetId, string caption)
    {
        var chosen = new HashSet<string>();
        var people = new HeroPicker(game, chosen);
        var picture = kind == SceneKind.Map ? game.State.Get<GameMap>(targetId)?.PictureId : targetId;
        var form = Ui.Column(14,
            picture is null ? null : new PictureView(game, picture, Stretch.Uniform).At(height: 210),
            Ui.Input(caption, t => caption = t, Tr("A line of text below it (optional)"), header: Tr("Caption")),
            Ui.Label(Tr("For whom?")),
            people,
            Ui.Soft(Tr("Nobody chosen means the whole table."))).At(width: 420);
        if (await Ask.ShowAsync(Tr("Show it to your players"), form, Tr("Show")))
        {
            await game.SendAsync(new ShowScene(kind, targetId, caption.Trim(), [.. chosen]));
        }
    }
}
