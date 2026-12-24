using Waygate.App.Toolkit;
using Waygate.Core.Battles;
using Waygate.Core.Rules;

namespace Waygate.App.Views;

public static class CombatantDialog
{
    private static readonly string[] Colors = ["#A23B2A", "#2F6FB0", "#3E8E5A", "#8A5BB5", "#C9A227", "#4A4F57", "#C2557E", "#2E8C99"];

    public static async Task<Combatant?> EditAsync(Combatant combatant)
    {
        var edited = combatant;
        var colors = Ui.Choice(Colors, edited.Color, c => c, c => edited = edited with { Color = c }, "Color");
        for (var i = 0; i < Colors.Length; i++)
        {
            ((ComboBoxItem)colors.Items[i]).Content = new Border { Width = 60, Height = 16, CornerRadius = new CornerRadius(4), Background = new SolidColorBrush(Theming.ThemeService.ToColor(Colors[i])) };
        }

        var form = Ui.Column(14,
            Ui.Flow(10,
                Ui.Choice(Enum.GetValues<Side>(), edited.Side, s => s switch { Side.Heroes => "With the party", Side.Foes => "Against the party", _ => "Neutral" }, s => edited = edited with { Side = s }, "Side"),
                colors),
            Ui.Flow(10,
                Ui.Number(edited.MaxHitPoints, n => edited = edited with { MaxHitPoints = Math.Max(1, (int)(n ?? 1)), HitPoints = Math.Max(1, (int)(n ?? 1)) }, "Hit points"),
                Ui.Number(edited.ArmorClass, n => edited = edited with { ArmorClass = (int)(n ?? 10) }, "Armor class"),
                Ui.Number(edited.Speed, n => edited = edited with { Speed = Math.Max(0, (int)(n ?? 30)) }, "Speed"),
                Ui.Number(edited.InitiativeBonus, n => edited = edited with { InitiativeBonus = (int)(n ?? 0) }, "Initiative"),
                Ui.Number(edited.AttacksPerAction, n => edited = edited with { AttacksPerAction = Math.Max(1, (int)(n ?? 1)) }, "Attacks"),
                Ui.Number(edited.Size, n => edited = edited with { Size = Math.Clamp((int)(n ?? 1), 1, 6) }, "Size (cells)")),
            Ui.Flow(10, Enum.GetValues<Ability>().Select(a => Ui.Number(edited.Abilities[a], n => edited = edited with { Abilities = edited.Abilities.With(a, (int)(n ?? 10)) }, $"{a}"[..3], 64))),
            Ui.Label("Actions"),
            ActionSummary(edited)).At(width: 480);
        return await Ask.ShowAsync(combatant.Name, Ui.Scroll(form).At(width: 500, height: 480), "Save") ? edited : null;
    }

    // A dialog cannot open a second one, so actions are read here and edited on the creature in the story.
    private static StackPanel ActionSummary(Combatant combatant) => Ui.Column(6, combatant.Actions.Select(a => Ui.Column(0, Ui.Text(a.Name, 13, isBold: true), Ui.Soft(ActionListEditor.Summarize(a), 12))));
}
