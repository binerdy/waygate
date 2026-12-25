using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Catalog;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public static class TellDialog
{
    public static async Task OpenAsync(GameContext game, CatalogEntry entry)
    {
        var text = string.Join("\n\n", entry.Snippets.Where(s => !RevealDialog.IsForDungeonMaster(s)).Select(s => s.Text.Trim()).Where(t => t.Length > 0));
        var chosen = new HashSet<string>();
        var form = Ui.Column(12,
            Ui.Soft(Tr("Remove what your players must not read.")),
            new ReferenceBox(game, text, t => text = t, Tr("Something happens…"), 180),
            Ui.Label(Tr("For whom?")),
            new HeroPicker(game, chosen),
            Ui.Soft(Tr("Nobody chosen means the whole table."))).At(width: 520);
        if (await Ask.ShowAsync(entry.Name, Ui.Scroll(form).At(maxWidth: 540), Tr("Tell it")) && text.Trim().Length > 0)
        {
            await game.SendAsync(new TellStory(text.Trim(), [.. chosen]));
        }
    }
}
