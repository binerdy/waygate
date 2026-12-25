using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Catalog;
using Waygate.Core.Rules;

namespace Waygate.App.Views;

public sealed partial class InventoryEditor : UserControl
{
    private readonly GameContext game;
    private readonly Action<IReadOnlyList<InventoryItem>> changed;
    private readonly Func<InventoryItem, Task>? give;
    private IReadOnlyList<InventoryItem> items;
    private string? unfolded;

    public InventoryEditor(GameContext game, IReadOnlyList<InventoryItem> items, Action<IReadOnlyList<InventoryItem>> changed, Func<InventoryItem, Task>? give = null)
    {
        this.game = game;
        this.items = items;
        this.changed = changed;
        this.give = give;
        this.Render();
    }

    public static InventoryItem Carried(Item item, int quantity = 1) => new() { ItemId = item.Id, Name = item.Name, Quantity = quantity, IsEquipped = item.Weapon is not null || item.Armor is not null };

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
        .. this.items.SelectMany(i => new UIElement?[] { this.Line(i), this.Powers(i) }),
        Ui.Row(8, Ui.Button(Tr("From the rules"), this.PickAsync, Glyph.Add), Ui.Button(Tr("Something else"), async () =>
        {
            if (await Ask.TextAsync(Tr("What is it?"), Tr("A brass key"), yes: Tr("Add")) is { } name)
            {
                this.Set([.. this.items, new InventoryItem { Name = name }]);
            }
        })).Margin(0, 4),
    ]);

    private void Unfold(string id)
    {
        this.unfolded = this.unfolded == id ? null : id;
        this.Render();
    }

    private Border? Powers(InventoryItem item)
    {
        if (item.Id != this.unfolded)
        {
            return null;
        }

        var editor = new ActionListEditor(this.game, item.Powers, powers => this.Set([.. this.items.Select(i => i.Id == item.Id ? i with { Powers = powers } : i)], false), true);
        return Ui.Card(Ui.Column(8, Ui.Label(Tr($"What {this.game.Pack.NameOf(item)} can do")), editor), 12);
    }

    private Grid Line(InventoryItem item)
    {
        var known = this.game.Pack.FindItem(item.ItemId);
        var called = this.game.Pack.NameOf(item);
        void Change(Func<InventoryItem, InventoryItem> edit, bool rebuilds = false) => this.Set([.. this.items.Select(i => i.Id == item.Id ? edit(i) : i)], rebuilds);
        var details = known switch
        {
            { Weapon: { } weapon } => $"{weapon.Damage} {Tr(weapon.DamageType)}",
            { Armor: { } armor } => armor.IsShield ? Tr($"+{armor.BaseArmorClass} AC") : Tr($"AC {armor.BaseArmorClass}"),
            null => string.Empty,
            _ => known.Category,
        };
        var name = Ui.Text(called, isBold: item.IsEquipped);
        if (known is { Text.Length: > 0 })
        {
            name.Tip(known.Text);
        }

        return Ui.Columns("72,*,Auto,Auto,Auto,Auto,Auto", 8,
            Ui.Number(item.Quantity, n => Change(i => i with { Quantity = Math.Max(0, (int)(n ?? 1)) }), width: 72),
            Ui.Column(0, [name, Ui.Soft(details, 11), .. item.Powers.Select(p => Ui.Soft($"✦ {p.Name}", 11).Tip(p.Text.Length > 0 ? p.Text : p.Name))]),
            Ui.Input(item.Notes, t => Change(i => i with { Notes = t }), Tr("Note")).At(width: 130),
            known?.Weapon is not null || known?.Armor is not null ? Ui.Tick(Tr("Equipped"), item.IsEquipped, on => Change(i => i with { IsEquipped = on }, true)) : null,
            this.game.IsDungeonMaster ? Ui.IconButton(Glyph.Star, Tr($"What {called} can do"), () => this.Unfold(item.Id)) : null,
            this.give is { } hand ? Ui.IconButton(Glyph.Send, Tr($"Give {called} to somebody"), () => hand(item)) : null,
            Ui.IconButton(Glyph.Clear, Tr($"Remove {called}"), async () =>
            {
                if (await Ask.ConfirmAsync(Tr($"Remove {called}?"), Tr("It is gone for good."), Tr("Remove")))
                {
                    this.Set([.. this.items.Where(i => i.Id != item.Id)]);
                }
            }));
    }

    private async Task PickAsync()
    {
        var added = await SearchDialog.ChooseManyAsync<Item>(Tr("Add items"), this.game.Pack.Items, i => i.Name, i => $"{i.Category} {i.Cost}".Trim(), i => i.Text);
        if (added.Count > 0)
        {
            this.Set([.. this.items, .. added.Select(i => Carried(i))]);
        }
    }
}
