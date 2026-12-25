using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Catalog;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public sealed partial class UnlockButton : UserControl
{
    private readonly GameContext game;
    private readonly string entryId;
    private readonly string partId;
    private readonly string what;
    private readonly Func<Task> save;
    private readonly bool isLabelled;

    public UnlockButton(GameContext game, string entryId, string partId, string what, Func<Task> save, bool isLabelled = false)
    {
        this.game = game;
        this.entryId = entryId;
        this.partId = partId;
        this.what = what;
        this.save = save;
        this.isLabelled = isLabelled;
        this.VerticalAlignment = VerticalAlignment.Center;
        this.Content = new Live(game, () => LiveKey.Of(this.Knowing(), game.Heroes.Select(h => h.Name)), this.Render);
    }

    private List<string> Knowing() => [.. (this.game.State.Get<CatalogEntry>(this.entryId)?.Unlocks ?? []).Where(u => u.PartId == this.partId && this.game.Heroes.Any(h => h.Id == u.CharacterId)).Select(u => u.CharacterId).Order(StringComparer.Ordinal)];

    private Button Render()
    {
        var knowing = this.Knowing();
        var names = string.Join(", ", knowing.Select(this.game.NameOf));
        var tip = knowing.Count == 0 ? Tr($"{this.what}: nobody knows it yet") : Tr($"{this.what}: known to {names}");
        var brush = knowing.Count > 0 ? "AccentBrush" : "TextSoftBrush";
        var count = knowing.Count > 0 ? $"{knowing.Count}" : string.Empty;
        var label = this.isLabelled ? this.Label(knowing.Count, names) : count;
        var button = Ui.Ghost(Ui.Row(4, Ui.Icon(knowing.Count > 0 ? Glyph.Unlock : Glyph.Lock, 14, brush), label.Length > 0 ? Ui.Text(label, 12, brush, wraps: false).At(maxWidth: 260) : null), () => { }, tip);
        button.Tip(tip);
        var ticks = this.game.Heroes.Select(h => (UIElement)Ui.Tick(h.Name, knowing.Contains(h.Id), on => _ = this.SetAsync([h.Id], on)));
        var flyout = new Flyout();
        var everything = this.partId == Unlock.Name
            ? Ui.Button(Tr("Name and texts…"), async () =>
            {
                flyout.Hide();
                await this.save();
                await RevealDialog.OpenAsync(this.game, this.entryId);
            }, Glyph.Library)
            : null;
        flyout.Content = Ui.Column(4, [Ui.Label(Tr("Who knows this?")), .. ticks, Ui.Button(Tr("Everyone"), () => this.SetAsync([.. this.game.Heroes.Select(h => h.Id)], true), Glyph.Unlock), everything]);
        button.Flyout = flyout;
        return button;
    }

    private string Label(int count, string names)
    {
        if (count == 0)
        {
            return Tr("Nobody knows the name yet");
        }

        return count == this.game.Heroes.Count ? Tr("Everyone knows the name") : Tr($"Name known to {names}");
    }

    private async Task SetAsync(List<string> characterIds, bool isUnlocked)
    {
        await this.save();
        await this.game.SendAsync(new SetUnlocks(this.entryId, [this.partId], characterIds, isUnlocked));
    }
}
