using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core;
using Waygate.Core.Rules;

namespace Waygate.App.Views;

public sealed partial class ActionListEditor : UserControl
{
    private readonly GameContext game;
    private readonly Action<IReadOnlyList<ActionDefinition>> changed;
    private readonly bool isForHero;
    private IReadOnlyList<ActionDefinition> actions;

    public ActionListEditor(GameContext game, IReadOnlyList<ActionDefinition> actions, Action<IReadOnlyList<ActionDefinition>> changed, bool isForHero = false)
    {
        this.game = game;
        this.actions = actions;
        this.changed = changed;
        this.isForHero = isForHero;
        this.Render();
    }

    public static string Summarize(ActionDefinition action)
    {
        var parts = new List<string>();
        if (action.AttackBonus is { } bonus)
        {
            parts.Add(Tr($"{Ui.WithSign(bonus)} to hit"));
        }

        if (action.Save is { } save)
        {
            parts.Add(save.Dc is { } dc ? Tr($"{save.Ability} save {dc}") : Tr($"{save.Ability} save"));
        }

        parts.AddRange(action.Damage.Select(d => $"{d.Dice} {Tr(d.Type)}".Trim()));
        if (action.Healing is { } healing)
        {
            parts.Add(Tr($"heals {healing}"));
        }

        if (action.Area is { } area)
        {
            parts.Add(Tr($"{area.Feet} ft {Words.Inline(area.Shape.ToString())}"));
        }
        else if (!action.IsSelfOnly && (action.IsAttack || action.RangeFeet > 5))
        {
            parts.Add(Tr($"{action.RangeFeet} ft"));
        }

        return string.Join(" · ", parts);
    }

    private static string About(ActionDefinition action)
    {
        var when = action.Trigger is { } trigger ? MomentNames.Of(trigger.When) : string.Empty;
        return string.Join(" · ", new[] { when, Summarize(action) }.Where(t => t.Length > 0));
    }

    private async Task<ActionDefinition?> EditAsync(ActionDefinition action)
    {
        var form = new ActionForm(action, this.isForHero);
        return await Ask.ShowAsync(Tr("Action"), form.At(width: 480), Tr("Save")) ? form.Finish() : null;
    }

    private void Set(IReadOnlyList<ActionDefinition> next)
    {
        this.actions = next;
        this.changed(next);
        this.Render();
    }

    private void Render() => this.Content = Ui.Column(6, [
        .. this.actions.Select(a => (UIElement)Ui.Columns("*,Auto,Auto", 6,
            Ui.Column(0, Ui.Text(a.Name, 13, isBold: true), Ui.Soft(About(a), 12)).Tip(a.Text.Length > 0 ? a.Text : a.Name),
            Ui.IconButton(Glyph.Edit, Tr($"Edit {a.Name}"), async () =>
            {
                if (await this.EditAsync(a) is { } edited)
                {
                    this.Set([.. this.actions.Select(o => o.Id == a.Id ? edited : o)]);
                }
            }),
            Ui.IconButton(Glyph.Clear, Tr($"Remove {a.Name}"), () => this.Set([.. this.actions.Where(o => o.Id != a.Id)])))),
        Ui.Row(8,
            Ui.Button(Tr("New action"), async () =>
            {
                if (await this.EditAsync(new ActionDefinition { Id = Ids.New(), Name = string.Empty, IsAttack = true, AttackBonus = 4, Automation = Automation.Full, Damage = [new DamagePart("1d6+2", "slashing")] }) is { } made)
                {
                    this.Set([.. this.actions, made]);
                }
            }, Glyph.Add),
            Ui.Button(Tr("Add a spell"), async () =>
            {
                if (await SearchDialog.ChooseAsync(Tr("Add a spell"), this.game.Pack.Spells, s => s.Name, s => Tr($"Level {s.Level}"), s => s.Text) is { } spell)
                {
                    this.Set([.. this.actions, spell.Action with { Id = Ids.New() }]);
                }
            }))
    ]);
}
