using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Characters;

namespace Waygate.App.Views;

public sealed partial class HeroPage : UserControl
{
    private readonly GameContext game;
    private bool showsSheet;

    public HeroPage(GameContext game)
    {
        this.game = game;
        this.Content = new Live(game, () => LiveKey.Of(game.Hero?.Id, game.Hero?.Status, game.Hero?.Level, this.showsSheet), this.Render);
    }

    private UIElement Render() => this.game.Hero switch
    {
        null => Ui.Empty(Glyph.Person, Tr("No character"), Tr("Ask your Dungeon Master for one.")),
        { Status: CharacterStatus.ChangesRequested, IsSettled: true } hero => Ui.Rows("Auto,*", 0,
            Ui.Row(8, this.Tab(Tr("What is new"), false), this.Tab(Tr("Character sheet"), true)).Margin(24, 16),
            this.showsSheet ? new HeroSheet(this.game, hero.Id) : new HeroBuilder(this.game, hero)),
        { Status: CharacterStatus.Draft or CharacterStatus.ChangesRequested } hero => new HeroBuilder(this.game, hero),
        { } hero => new HeroSheet(this.game, hero.Id),
    };

    private Button Tab(string text, bool isSheet) => Ui.Button(text, () =>
    {
        this.showsSheet = isSheet;
        this.game.Refresh();
    }, ink: this.showsSheet == isSheet ? "AccentBrush" : "TextSoftBrush");
}
