using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Battles;

namespace Waygate.App.Views;

public sealed partial class BattleCard : UserControl
{
    private readonly GameContext game;
    private readonly string id;

    public BattleCard(GameContext game, string id)
    {
        this.game = game;
        this.id = id;
        this.Content = new Live(game, () => LiveKey.Of(game.State.Get<Battle>(id)), this.Render);
    }

    private static string Describe(Combatant fighter) => Tr($"{fighter.MaxHitPoints} HP · AC {fighter.ArmorClass} · CR {CreaturePicker.Challenge(fighter.Challenge)}");

    private StackPanel Render()
    {
        if (this.game.State.Get<Battle>(this.id) is not { } battle)
        {
            return Ui.Column(0);
        }

        return Ui.Column(12, [
            Ui.Heading(battle.Name),
            battle.Notes.Length > 0 ? Ui.Rich(battle.Notes, this.game.Open) : null,
            Ui.Label(Tr("Who fights?")),
            .. battle.Combatants.Select(c => Ui.Column(0, Ui.Text(c.Name), Ui.Soft(Describe(c), 12))),
        ]);
    }
}
