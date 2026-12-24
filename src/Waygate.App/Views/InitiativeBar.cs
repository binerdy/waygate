using System.Globalization;
using Waygate.App.Services;
using Waygate.App.Theming;
using Waygate.App.Toolkit;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;

namespace Waygate.App.Views;

// Everyone's turn order as round portraits on a line.
public sealed partial class InitiativeBar : UserControl
{
    private readonly GameContext game;

    public InitiativeBar(GameContext game)
    {
        this.game = game;
        this.IsTabStop = false;
        this.Content = new Live(game, () => LiveKey.Of(this.Battle()), this.Render);
    }

    private static string Initials(string name) => string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(w => char.ToUpper(w[0], Words.Culture)));

    private Battle? Battle() => this.game.State.Scene is { Kind: SceneKind.Battle } scene ? this.game.State.Get<Battle>(scene.TargetId) : null;

    private Border Render()
    {
        if (this.Battle() is not { Status: BattleStatus.Initiative or BattleStatus.Running } battle)
        {
            return new Border();
        }

        var order = battle.InOrder.ToList();
        var waiting = battle.Combatants.Where(c => c.Initiative is null).ToList();
        var line = new Border { Height = 3, Background = Ui.Brush("LineBrush"), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(20, 28, 20, 0), CornerRadius = new CornerRadius(2) };
        var people = Ui.Row(10, order.Select(c => this.Face(battle, c)));
        var center = Ui.Layers(line, new ScrollViewer { Content = people, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollMode = ScrollMode.Enabled, VerticalScrollMode = ScrollMode.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled });
        var title = battle.Status == BattleStatus.Running ? Tr($"Round {battle.Round}") : Tr("Initiative");
        var missing = waiting.Count > 0 ? Tr($"Waiting for {string.Join(", ", waiting.Select(c => c.Name))}") : battle.Name;
        return new Border
        {
            Padding = new Thickness(18, 8, 18, 8),
            Background = Ui.Brush("PanelBrush"),
            BorderBrush = Ui.Brush("LineBrush"),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = Ui.Columns("150,*", 16, Ui.Column(0, Ui.Display(title, 20, "AccentBrush"), Ui.Soft(missing, 12)), center),
        };
    }

    private StackPanel Face(Battle battle, Combatant combatant)
    {
        var isCurrent = combatant.Id == battle.CurrentId;
        var size = isCurrent ? 56 : 44;
        var circle = new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(size / 2.0),
            Background = new SolidColorBrush(ThemeService.ToColor(combatant.Color)),
            BorderBrush = Ui.Brush(isCurrent ? "AccentBrush" : "StageDeepBrush"),
            BorderThickness = new Thickness(isCurrent ? 4 : 2),
            Opacity = combatant.IsDead || combatant.IsDown ? 0.4 : 1,
            Child = Ui.Text(Initials(combatant.Name), isCurrent ? 18 : 14, isBold: true, wraps: false).Align(HorizontalAlignment.Center),
        };
        if (combatant.PictureId is { } picture)
        {
            _ = this.PaintAsync(circle, picture);
        }

        var name = Ui.Text(combatant.Name, 11, isCurrent ? "AccentBrush" : "TextSoftBrush", isCurrent, false).At(maxWidth: 84).Align(HorizontalAlignment.Center);
        var column = Ui.Column(2, circle.Align(HorizontalAlignment.Center), name, Ui.Soft(combatant.Initiative?.ToString(CultureInfo.InvariantCulture) ?? string.Empty, 10).Align(HorizontalAlignment.Center));
        column.MinWidth = 62;
        column.Margin = new Thickness(0, isCurrent ? 0 : 6, 0, 0);
        string[] state = [.. combatant.Health.Length > 0 ? [Read(combatant.Health)] : Array.Empty<string>(), .. combatant.Conditions.Select(ConditionNames.Of)];
        return column.Tip(state.Length > 0 ? $"{combatant.Name}: {string.Join(", ", state)}" : combatant.Name);
    }

    private async Task PaintAsync(Border circle, string pictureId)
    {
        if (await this.game.ImageAsync(pictureId) is { } image)
        {
            circle.Background = new ImageBrush { ImageSource = image, Stretch = Stretch.UniformToFill };
            circle.Child = null;
        }
    }
}
