using Waygate.App.Services;
using Waygate.App.Toolkit;

namespace Waygate.App.Views;

public sealed partial class HeroPicker : UserControl
{
    private readonly GameContext game;
    private readonly HashSet<string> chosen;
    private readonly Action? changed;
    private readonly int limit;

    public HeroPicker(GameContext game, HashSet<string> chosen, Action? changed = null, int limit = int.MaxValue)
    {
        this.game = game;
        this.chosen = chosen;
        this.changed = changed;
        this.limit = limit;
        this.Render();
    }

    private void Render()
    {
        var chips = this.game.Heroes.Select(h =>
        {
            var isOn = this.chosen.Contains(h.Id);
            var button = Ui.Button(h.Name, () =>
            {
                if (!this.chosen.Remove(h.Id))
                {
                    if (this.chosen.Count >= this.limit)
                    {
                        this.chosen.Remove(this.chosen.First());
                    }

                    this.chosen.Add(h.Id);
                }

                this.changed?.Invoke();
                this.Render();
            }, isOn ? Glyph.Check : null, isOn ? "AccentBrush" : "TextBrush");
            button.BorderBrush = Ui.Brush(isOn ? "AccentBrush" : "LineBrush");
            return (UIElement)button;
        }).ToList();
        this.Content = chips.Count == 0 ? Ui.Soft(Tr("There are no characters yet.")) : Ui.Flow(6, chips);
    }
}
