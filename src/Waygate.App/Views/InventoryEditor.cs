using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Catalog;
using Waygate.Core.Rules;

namespace Waygate.App.Views;

public sealed partial class InventoryEditor : UserControl
{
    private readonly GameContext game;
    private readonly Action<IReadOnlyList<InventoryItem>> changed;
    private IReadOnlyList<InventoryItem> items;

    public InventoryEditor(GameContext game, IReadOnlyList<InventoryItem> items, Action<IReadOnlyList<InventoryItem>> changed)
    {
        this.game = game;
        this.items = items;
        this.changed = changed;
        this.Render();
    }

    private void Set(IReadOnlyList<InventoryItem> next, bool rebuilds = true)
    {
        this.items = next;
        this.changed(next);
        if (rebuilds)
        {
            this.Render();
        }
    }

    private void Render() => this.Content = Ui.Column(6, [
        this.items.Count == 0 ? Ui.Soft(Tr("Nothing.")) : null,
        .. this.items.Select(this.Line),
        Ui.Row(8, Ui.Button(Tr("From the rules"), this.PickAsync, Glyph.Add), Ui.Button(Tr("Something else"), async () =>
        {
            if (await Ask.TextAsync(Tr("What is it?"), Tr("A brass key"), yes: Tr("Add")) is { } name)
            {
                this.Set([.. this.items, new InventoryItem { Name = name }]);
            }
        })).Margin(0, 4),
    ]);

    private Grid Line(InventoryItem item)
    {
        var known = this.game.Pack.FindItem(item.ItemId);
        void Change(Func<InventoryItem, InventoryItem> edit, bool rebuilds = false) => this.Set([.. this.items.Select(i => i.Id == item.Id ? edit(i) : i)], rebuilds);
        var details = known switch
        {
            { Weapon: { } weapon } => $"{weapon.Damage} {Tr(weapon.DamageType)}",
            { Armor: { } armor } => armor.IsShield ? Tr($"+{armor.BaseArmorClass} AC") : Tr($"AC {armor.BaseArmorClass}"),
            null => string.Empty,
            _ => known.Category,
        };
        var name = Ui.Text(item.Name, isBold: item.IsEquipped);
        if (known is { Text.Length: > 0 })
        {
            name.Tip(known.Text);
        }

        return Ui.Columns("56,*,Auto,Auto,Auto", 8,
            Ui.Number(item.Quantity, n => Change(i => i with { Quantity = Math.Max(0, (int)(n ?? 1)) }), width: 56),
            Ui.Column(0, name, Ui.Soft(details, 11)),
            Ui.Input(item.Notes, t => Change(i => i with { Notes = t }), Tr("Note")).At(width: 130),
            known?.Weapon is not null || known?.Armor is not null ? Ui.Tick(Tr("Equipped"), item.IsEquipped, on => Change(i => i with { IsEquipped = on }, true)) : null,
            Ui.IconButton(Glyph.Clear, Tr($"Remove {item.Name}"), () => this.Set([.. this.items.Where(i => i.Id != item.Id)])));
    }

    private async Task PickAsync()
    {
        var item = await SearchDialog.ChooseAsync<Item>(Tr("Add an item"), this.game.Pack.Items, i => i.Name, i => $"{i.Category} {i.Cost}".Trim(), i => i.Text);
        if (item is not null)
        {
            this.Set([.. this.items, new InventoryItem { ItemId = item.Id, Name = item.Name, IsEquipped = item.Weapon is not null || item.Armor is not null }]);
        }
    }
}
