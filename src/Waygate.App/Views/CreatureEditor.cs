using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Rules;

namespace Waygate.App.Views;

public sealed partial class CreatureEditor : UserControl
{
    private readonly GameContext game;
    private readonly Action<Creature> changed;
    private Creature creature;

    public CreatureEditor(GameContext game, Creature creature, Action<Creature> changed)
    {
        this.game = game;
        this.creature = creature;
        this.changed = changed;
        this.Render();
    }

    private void Edit(Func<Creature, Creature> edit)
    {
        this.creature = edit(this.creature);
        this.changed(this.creature);
    }

    private void Render()
    {
        var c = this.creature;
        var numbers = Ui.Flow(10,
            Ui.Input(c.Name, t => this.Edit(x => x with { Name = t }), header: Tr("Based on")).At(width: 160),
            Ui.Number(c.ArmorClass, n => this.Edit(x => x with { ArmorClass = (int)(n ?? 10) }), Tr("Armor class")),
            Ui.Number(c.HitPoints, n => this.Edit(x => x with { HitPoints = Math.Max(1, (int)(n ?? 1)) }), Tr("Hit points")),
            Ui.Number(c.Speed, n => this.Edit(x => x with { Speed = Math.Max(0, (int)(n ?? 30)) }), Tr("Speed")),
            Ui.Number(c.Challenge, n => this.Edit(x => x with { Challenge = Math.Max(0, n ?? 0) }), Tr("Challenge")),
            Ui.Number(c.AttacksPerAction, n => this.Edit(x => x with { AttacksPerAction = Math.Max(1, (int)(n ?? 1)) }), Tr("Attacks")));
        var abilities = Ui.Flow(10, Enum.GetValues<Ability>().Select(a => Ui.Number(c.Abilities[a], n => this.Edit(x => x with { Abilities = x.Abilities.With(a, (int)(n ?? 10)) }), Tr(a)[..3], 64)));
        var traits = c.Traits.Select(t => Ui.Column(0, Ui.Text(t.Name, 13, isBold: true), Ui.Soft(t.Text, 12)));
        var actions = new ActionListEditor(this.game, c.Actions, list => this.Edit(x => x with { Actions = list }));
        this.Content = Ui.Column(12, [numbers, abilities, .. traits, Ui.Label(Tr("Actions")), actions]);
    }
}
