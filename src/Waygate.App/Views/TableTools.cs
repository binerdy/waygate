using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public sealed partial class TableTools : UserControl
{
    private readonly GameContext game;
    private readonly Action<string> show;

    public TableTools(GameContext game, Action<string> show)
    {
        this.game = game;
        this.show = show;
        var checks = new Live(game, () => LiveKey.Of(game.Heroes.Select(h => (h.Id, h.Name))), () => Ui.Section(Tr("Call a check"), new CheckForm(game)));
        var numbers = new Live(game, () => LiveKey.Of(game.Heroes), this.Numbers);
        var stage = new Live(game, () => LiveKey.Of(game.State.All<GameMap>().Select(m => (m.Id, m.Name)), game.State.All<Battle>().Where(b => b.Status == BattleStatus.Prepared).Select(b => (b.Id, b.Name)), this.Running()?.Id, game.State.All<Picture>().Count()), this.Stage);
        this.Content = Ui.Column(14, checks, Ui.Section(Tr("Tell something"), new StoryForm(game)), stage, numbers);
    }

    private Battle? Running() => this.game.State.All<Battle>().FirstOrDefault(b => b.Status is BattleStatus.Initiative or BattleStatus.Running);

    private Border Stage()
    {
        var maps = this.game.State.All<GameMap>().OrderBy(m => m.Name, StringComparer.CurrentCulture).ToList();
        var battles = this.game.State.All<Battle>().Where(b => b.Status == BattleStatus.Prepared).OrderBy(b => b.Name, StringComparer.CurrentCulture).ToList();
        var running = this.Running();
        return Ui.Section(Tr("Show and play"), Ui.Column(10,
            running is null ? null : Ui.Primary(Tr($"Back to {running.Name}"), () => this.game.SendAsync(new ShowScene(SceneKind.Battle, running.Id, running.Name, [])), Glyph.Swords),
            Ui.Button(Tr("Show a picture"), async () =>
            {
                if (await PicturePicker.ChooseAsync(this.game) is { } id)
                {
                    await ShowDialog.OpenAsync(this.game, SceneKind.Picture, id, string.Empty);
                }
            }, Glyph.Picture),
            maps.Count > 0 ? Ui.Choice(maps, null, m => m.Name, m => _ = ShowDialog.OpenAsync(this.game, SceneKind.Map, m.Id, m.Name), placeholder: Tr("Show a map…")).At(width: 260) : null,
            battles.Count > 0 ? Ui.Choice(battles, null, b => b.Name, b => _ = this.game.SendAsync(new StartBattle(b.Id)), placeholder: Tr("Start a battle…")).At(width: 260) : null,
            Ui.Link(Tr("Prepare battles"), () => this.show("battles"))));
    }

    private Border Numbers()
    {
        var heroes = this.game.Heroes.Where(h => h.Status == CharacterStatus.Approved).ToList();
        return Ui.Section(Tr("Passive perception"), heroes.Count == 0 ? Ui.Soft(Tr("No approved characters yet.")) : Ui.Column(4, heroes.Select(this.Perception)));
    }

    private Grid Perception(Character hero)
    {
        var sheet = this.game.SheetOf(hero);
        return Ui.Columns("*,Auto,Auto", 12, Ui.Text(hero.Name), Ui.Soft(Tr($"AC {sheet.ArmorClass}")), Ui.Text($"{sheet.PassivePerception}", isBold: true));
    }
}
