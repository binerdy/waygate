using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public sealed partial class StoryForm : UserControl
{
    public StoryForm(GameContext game)
    {
        var chosen = new HashSet<string>();
        var text = string.Empty;
        var box = new ReferenceBox(game, text, t => text = t, Tr("Something happens…"));
        this.Content = Ui.Column(8, box, new HeroPicker(game, chosen), Ui.Primary(Tr("Write to the log"), async () =>
        {
            if (text.Trim().Length > 0 && (await game.SendAsync(new TellStory(text.Trim(), [.. chosen]))).IsAccepted)
            {
                box.Clear();
            }
        }, Glyph.Send));
    }
}
