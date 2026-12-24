using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core;
using Waygate.Core.Dice;
using Waygate.Core.Rules;

namespace Waygate.App.Views;

public sealed partial class ActionListEditor : UserControl
{
    private readonly GameContext game;
    private readonly Action<IReadOnlyList<ActionDefinition>> changed;
    private IReadOnlyList<ActionDefinition> actions;

    public ActionListEditor(GameContext game, IReadOnlyList<ActionDefinition> actions, Action<IReadOnlyList<ActionDefinition>> changed)
    {
        this.game = game;
        this.actions = actions;
        this.changed = changed;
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

    private static async Task<ActionDefinition?> EditAsync(ActionDefinition action)
    {
        var edited = action;
        var damage = action.Damage.Count > 0 ? action.Damage[0] : new DamagePart(string.Empty, string.Empty);
        Ability?[] abilities = [null, .. Enum.GetValues<Ability>().Select(a => (Ability?)a)];
        var form = Ui.Column(12,
            Ui.Input(action.Name, t => edited = edited with { Name = t }, Tr("Rusty cutlass"), header: Tr("Name")),
            Ui.Flow(10,
                Ui.Choice(Enum.GetValues<ActionCost>(), action.Cost, c => c == ActionCost.BonusAction ? Tr("Bonus action") : Tr(c), c => edited = edited with { Cost = c }, Tr("Costs")),
                Ui.Number(action.AttackBonus, n => edited = edited with { AttackBonus = (int?)n, IsAttack = n is not null }, Tr("Attack bonus"), 110),
                Ui.Number(action.RangeFeet, n => edited = edited with { RangeFeet = Math.Max(5, (int)(n ?? 5)), IsRanged = n > 10 }, Tr("Range (ft)"), 100),
                Ui.Number(action.MaxTargets, n => edited = edited with { MaxTargets = Math.Max(1, (int)(n ?? 1)) }, Tr("Targets"))),
            Ui.Flow(10,
                Ui.Input(damage.Dice, t => damage = damage with { Dice = t.Trim() }, "2d6+3", header: Tr("Damage")).At(width: 130),
                Ui.Input(damage.Type, t => damage = damage with { Type = t.Trim() }, "fire", header: Tr("Type")).At(width: 130),
                Ui.Input(action.Healing ?? string.Empty, t => edited = edited with { Healing = t.Trim().Length > 0 ? t.Trim() : null }, "1d8+3", header: Tr("Heals")).At(width: 110)),
            Ui.Flow(10,
                Ui.Choice(abilities, action.Save?.Ability, a => a is { } known ? Tr(known) : Tr("No save"), a => edited = edited with { Save = a is { } ability ? (edited.Save ?? new SaveRequirement(ability, 12, true)) with { Ability = ability } : null }, Tr("Saving throw")),
                Ui.Number(action.Save?.Dc ?? 12, n => edited = edited with { Save = edited.Save is { } save ? save with { Dc = (int?)n } : null }, Tr("Difficulty"))),
            Ui.Input(action.Text, t => edited = edited with { Text = t }, isMultiline: true, header: Tr("Description"))).At(width: 460);
        if (!await Ask.ShowAsync(Tr("Action"), form, Tr("Save")))
        {
            return null;
        }

        if (damage.Dice.Length > 0 && !DiceExpression.TryParse(damage.Dice, out _))
        {
            throw new RuleException(Tr($"\"{damage.Dice}\" is not a dice roll. Write it like 2d6+3."));
        }

        if (edited.Healing is { } healing && !DiceExpression.TryParse(healing, out _))
        {
            throw new RuleException(Tr($"\"{healing}\" is not a dice roll. Write it like 1d8+3."));
        }

        var isPlain = damage.Dice.Length == 0 && edited.Healing is null && edited.Conditions.Count == 0;
        return edited with
        {
            Name = edited.Name.Trim().Length > 0 ? edited.Name.Trim() : Tr("Action"),
            Damage = damage.Dice.Length > 0 ? [damage, .. edited.Damage.Skip(1)] : [],
            Automation = isPlain ? Automation.Text : Automation.Full,
        };
    }

    private void Set(IReadOnlyList<ActionDefinition> next)
    {
        this.actions = next;
        this.changed(next);
        this.Render();
    }

    private void Render() => this.Content = Ui.Column(6, [
        .. this.actions.Select(a => (UIElement)Ui.Columns("*,Auto,Auto", 6,
            Ui.Column(0, Ui.Text(a.Name, 13, isBold: true), Ui.Soft(Summarize(a), 12)).Tip(a.Text.Length > 0 ? a.Text : a.Name),
            Ui.IconButton(Glyph.Edit, Tr($"Edit {a.Name}"), async () =>
            {
                if (await EditAsync(a) is { } edited)
                {
                    this.Set([.. this.actions.Select(o => o.Id == a.Id ? edited : o)]);
                }
            }),
            Ui.IconButton(Glyph.Clear, Tr($"Remove {a.Name}"), () => this.Set([.. this.actions.Where(o => o.Id != a.Id)])))),
        Ui.Row(8,
            Ui.Button(Tr("New action"), async () =>
            {
                if (await EditAsync(new ActionDefinition { Id = Ids.New(), Name = string.Empty, IsAttack = true, AttackBonus = 4, Automation = Automation.Full, Damage = [new DamagePart("1d6+2", "slashing")] }) is { } made)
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
