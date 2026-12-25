using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public static class GiveDialog
{
    public static async Task<HandOver?> AskAsync(GameContext game, InventoryItem item, Character? from = null)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(item);
        var heroes = game.Heroes.Where(h => h.Id != from?.Id && (h.MemberId is not null || h.Status == CharacterStatus.Approved)).ToList();
        if (heroes.Count == 0)
        {
            Toaster.Fail(Tr("There is nobody else."));
            return null;
        }

        var to = heroes[0];
        var quantity = 1;
        var form = Ui.Column(12,
            Ui.Choice(heroes, to, h => h.Name, h => to = h, Tr("To")),
            item.Quantity > 1 ? Ui.Number(quantity, n => quantity = Math.Clamp((int)(n ?? 1), 1, item.Quantity), Tr($"How many of {item.Quantity}")) : null);
        return await Ask.ShowAsync(Tr($"Give {game.Pack.NameOf(item)}"), form, Tr("Give")) ? new HandOver(to.Id, item with { Quantity = quantity }, from?.Id) : null;
    }
}
