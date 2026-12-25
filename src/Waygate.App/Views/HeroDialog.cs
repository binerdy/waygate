using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Characters;

namespace Waygate.App.Views;

public static class HeroDialog
{
    public static async Task OpenAsync(GameContext game, Character hero)
    {
        var body = Ui.Scroll(EntryCard.Hero(game, hero, false));
        body.MaxHeight = 560;
        await Ask.ShowAsync(hero.Name, body.At(width: 460), null, Tr("Close"));
    }
}
