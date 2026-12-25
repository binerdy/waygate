using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Characters;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public static class UnlockHero
{
    public static async Task AskAsync(GameContext game, Character hero)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(hero);
        var player = game.State.Get<Member>(hero.MemberId)?.Name ?? Tr("The player");
        var lost = game.State.Get<HeroChange>(HeroChange.IdOf(hero.Id)) is null ? string.Empty : "\n\n" + Tr("The changes that wait for your decision are lost.");
        if (await Ask.ConfirmAsync(Tr($"Unlock {hero.Name}?"), Tr($"{player} can no longer play or change {hero.Name}. Every player without a character can choose it then, for example the same person on a new computer.") + lost, Tr("Unlock"))
            && (await game.SendAsync(new ClaimCharacter(hero.Id))).IsAccepted)
        {
            Toaster.Say(Tr($"{hero.Name} is free to be chosen."));
        }
    }
}
