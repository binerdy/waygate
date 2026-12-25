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
        var people = new HeroPicker(game, chosen, isNobodyEverybody: true);
        this.Content = Ui.Column(8, box, people, Ui.Primary(Tr("Write to the log"), async () =>
        {
            if (text.Trim().Length > 0 && (await game.SendAsync(new TellStory(text.Trim(), [.. chosen]))).IsAccepted)
            {
                box.Clear();
                people.Clear();
                this.Sent?.Invoke(this, EventArgs.Empty);
            }
        }, Glyph.Send));
    }

    public event EventHandler? Sent;
}
