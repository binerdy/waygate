using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Characters;

namespace Waygate.App.Views;

public sealed partial class HeroPage : UserControl
{
    public HeroPage(GameContext game)
    {
        this.Content = new Live(game, () => LiveKey.Of(game.Hero?.Id, game.Hero?.Status), () => game.Hero switch
        {
            null => Ui.Empty(Glyph.Person, Tr("No character"), Tr("Ask your Dungeon Master for one.")),
            { Status: CharacterStatus.Draft or CharacterStatus.ChangesRequested } hero => new HeroBuilder(game, hero),
            { } hero => new HeroSheet(game, hero.Id),
        });
    }
}
