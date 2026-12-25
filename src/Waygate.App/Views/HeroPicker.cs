using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Characters;

namespace Waygate.App.Views;

public sealed partial class HeroPicker : UserControl
{
    private readonly GameContext game;
    private readonly HashSet<string> chosen;
    private readonly Action? changed;
    private readonly bool isNobodyEverybody;
    private readonly int limit;

    public HeroPicker(GameContext game, HashSet<string> chosen, Action? changed = null, bool isNobodyEverybody = false, int limit = int.MaxValue)
    {
        this.game = game;
        this.chosen = chosen;
        this.changed = changed;
        this.limit = limit;
        this.isNobodyEverybody = isNobodyEverybody;
        this.Render();
    }

    public void Clear()
    {
        this.chosen.Clear();
        this.Render();
    }

    private static Button Chip(string name, bool isOn, Action action)
    {
        var button = Ui.Button(name, action, isOn ? Glyph.Check : null, isOn ? "AccentBrush" : "TextBrush");
        button.BorderBrush = Ui.Brush(isOn ? "AccentBrush" : "LineBrush");
        return button;
    }

    private void Choose(Action change)
    {
        change();
        this.changed?.Invoke();
        this.Render();
    }

    private Button Everybody()
    {
        var ready = this.game.Heroes.Where(h => h.Status == CharacterStatus.Approved).Select(h => h.Id).ToHashSet();
        var isOn = this.isNobodyEverybody ? this.chosen.Count == 0 : ready.Count > 0 && ready.SetEquals(this.chosen);
        var next = isOn || this.isNobodyEverybody ? [] : ready;
        return Chip(Tr("Everybody"), isOn, () => this.Choose(() =>
        {
            this.chosen.Clear();
            this.chosen.UnionWith(next);
        }));
    }

    private void Render()
    {
        var chips = this.game.Heroes.Select(h => Chip(h.Name, this.chosen.Contains(h.Id), () => this.Choose(() =>
        {
            if (!this.chosen.Remove(h.Id))
            {
                if (this.chosen.Count >= this.limit)
                {
                    this.chosen.Remove(this.chosen.First());
                }

                this.chosen.Add(h.Id);
            }
        }))).ToList();
        var everybody = this.isNobodyEverybody || (chips.Count > 1 && chips.Count <= this.limit) ? this.Everybody() : null;
        this.Content = chips.Count == 0 ? Ui.Soft(Tr("There are no characters yet.")) : Ui.Flow(6, [everybody, .. chips]);
    }
}
