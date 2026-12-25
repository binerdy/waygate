using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Characters;

namespace Waygate.App.Views;

public sealed partial class HeroPage : UserControl
{
    private readonly GameContext game;
    private string openTab = "sheet";
    private bool hadChange;
    private int decided;

    public HeroPage(GameContext game)
    {
        this.game = game;
        this.hadChange = this.Change is not null;
        this.openTab = this.game.Hero switch
        {
            { Status: CharacterStatus.ChangesRequested } => "new",
            _ when this.Change is { Status: CharacterStatus.ChangesRequested } => "change",
            _ => "sheet",
        };
        this.Content = new Live(game, () => LiveKey.Of(game.Hero?.Id, game.Hero?.Status, game.Hero?.Level, this.openTab, this.Decisions(), this.Change?.Status == CharacterStatus.ChangesRequested), this.Render);
    }

    private HeroChange? Change => this.game.Hero is { } hero ? this.game.State.Get<HeroChange>(HeroChange.IdOf(hero.Id)) : null;

    // Once the changes are decided, the form still holds the old ones and has to be built anew.
    private int Decisions()
    {
        var hasChange = this.Change is not null;
        if (this.hadChange && !hasChange)
        {
            this.decided++;
            this.openTab = "sheet";
        }

        this.hadChange = hasChange;
        return this.decided;
    }

    private UIElement Render() => this.game.Hero switch
    {
        null => Ui.Empty(Glyph.Person, Tr("No character"), Tr("Ask your Dungeon Master for one.")),
        { } hero when HeroChange.IsFor(hero) => Ui.Rows("Auto,*", 0, this.Tabs(hero), this.Body(hero)),
        { Status: CharacterStatus.Draft or CharacterStatus.ChangesRequested } hero => new HeroBuilder(this.game, hero),
        { } hero => new HeroSheet(this.game, hero.Id),
    };

    private StackPanel Tabs(Character hero) => Ui.Row(8,
        hero.Status == CharacterStatus.ChangesRequested ? this.Tab(Tr("What is new"), "new") : null,
        this.Tab(Tr("Character sheet"), "sheet"),
        this.Tab(this.Change is null ? Tr("Suggest changes") : Tr("Your changes"), "change"),
        this.Change is { Status: CharacterStatus.ChangesRequested } ? Ui.Chip(Tr("Your Dungeon Master commented"), "AccentBrush", "OnAccentBrush") : null).Margin(24, 16);

    private UserControl Body(Character hero) => this.openTab switch
    {
        "new" when hero.Status == CharacterStatus.ChangesRequested => new HeroBuilder(this.game, hero),
        "change" => new HeroBuilder(this.game, hero, this.Change ?? HeroChange.Of(hero)),
        _ => new HeroSheet(this.game, hero.Id, () => this.Show("change")),
    };

    private void Show(string next)
    {
        this.openTab = next;
        this.game.Refresh();
    }

    private Button Tab(string text, string id) => Ui.Button(text, () => this.Show(id), ink: this.openTab == id ? "AccentBrush" : "TextSoftBrush");
}
