using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public static class ShowDialog
{
    public static async Task OpenAsync(GameContext game, SceneKind kind, string targetId, string caption)
    {
        var chosen = new HashSet<string>();
        var people = new HeroPicker(game, chosen);
        var form = Ui.Column(14, Ui.Input(caption, t => caption = t, "A line of text below it (optional)", header: "Caption"), Ui.Label("For whom?"), people, Ui.Soft("Nobody chosen means the whole table.")).At(width: 420);
        if (await Ask.ShowAsync("Show it to your players", form, "Show"))
        {
            await game.SendAsync(new ShowScene(kind, targetId, caption.Trim(), [.. chosen]));
        }
    }
}
