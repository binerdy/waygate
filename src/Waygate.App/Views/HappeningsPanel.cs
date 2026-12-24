using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;

namespace Waygate.App.Views;

// During play: everything the players can set off at the chosen place, ready to start.
public sealed partial class HappeningsPanel : UserControl
{
    private readonly GameContext game;
    private readonly string id;
    private readonly Action<string> select;
    private readonly Func<string, Task> start;

    public HappeningsPanel(GameContext game, string id, Action<string> select, Func<string, Task> start)
    {
        this.game = game;
        this.id = id;
        this.select = select;
        this.start = start;
        this.Content = new Live(game, () => LiveKey.Of(game.State.All<CatalogEntry>(), game.State.All<Battle>().Where(b => b.Status == BattleStatus.Prepared), game.State.All<GameMap>().Select(m => (m.Id, m.Name, m.Markers))), this.Render);
    }

    private static Border Row(UIElement title, params IEnumerable<UIElement?> actions) => Ui.Card(Ui.Columns("*,Auto", 6, title, Ui.Row(0, actions)), 6, "PanelRaisedBrush");

    private StackPanel Render()
    {
        var around = Surroundings.Of(this.game.State, this.id);
        var isEmpty = around.Battles.Count + around.Happenings.Count + around.Maps.Count == 0;
        return Ui.Column(6, [
            Ui.Label(Tr("What can happen here")),
            isEmpty ? Ui.Soft(Tr("Nothing is prepared here. Add what your players set off.")) : null,
            .. around.Battles.Select(this.BattleRow),
            .. around.Happenings.Select(this.EntryRow),
            .. around.Maps.Select(this.MapRow),
            around.Others.Count > 0 ? Ui.Label(Tr("Who and what is around")) : null,
            .. around.Others.Select(this.EntryRow),
        ]);
    }

    private Button Title(string glyph, string name, string about, string targetId) => Ui.Ghost(
        Ui.Columns("20,*", 8, Ui.Icon(glyph, 14, "AccentBrush"), Ui.Column(0, Ui.Text(name, 14), Ui.Soft(about, 11))),
        () => this.select(targetId),
        name);

    private Border BattleRow(Battle battle)
    {
        var foes = battle.Combatants.Count(c => c.Side == Side.Foes);
        return Row(
            this.Title(Glyph.Swords, battle.Name, foes == 1 ? Tr("Battle, one enemy") : Tr($"Battle, {foes} enemies"), battle.Id),
            Ui.IconButton(Glyph.Play, Tr($"Start {battle.Name}"), () => this.start(battle.Id), "AccentBrush"));
    }

    private Border EntryRow(CatalogEntry entry) => Row(
        this.Title(StoryPage.GlyphFor(entry.Kind), entry.Name, Tr(entry.Kind), entry.Id),
        entry.PictureIds.Count > 0 ? Ui.IconButton(Glyph.Picture, Tr($"Show the picture of {entry.Name}"), () => ShowDialog.OpenAsync(this.game, SceneKind.Picture, entry.PictureIds[0], string.Empty)) : null,
        entry.Snippets.Any(s => s.Text.Trim().Length > 0) ? Ui.IconButton(Glyph.Send, Tr($"Tell the players about {entry.Name}"), () => TellDialog.OpenAsync(this.game, entry)) : null,
        new UnlockButton(this.game, entry.Id, Unlock.Name, entry.Name, () => Task.CompletedTask));

    private Border MapRow(GameMap map) => Row(
        Ui.Ghost(Ui.Columns("20,*", 8, Ui.Icon(Glyph.Map, 14, "AccentBrush"), Ui.Column(0, Ui.Text(map.Name, 14), Ui.Soft(Tr("Map"), 11))), () => this.game.Open(map.Id), map.Name),
        Ui.IconButton(Glyph.Eye, Tr($"Show {map.Name} to the players"), () => ShowDialog.OpenAsync(this.game, SceneKind.Map, map.Id, map.Name)));
}
