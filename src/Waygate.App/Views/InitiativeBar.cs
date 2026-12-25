using System.Globalization;
using Waygate.App.Services;
using Waygate.App.Theming;
using Waygate.App.Toolkit;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public sealed partial class InitiativeBar : UserControl
{
    private const string TablePageId = "table";
    private const double Tall = 80;

    private readonly GameContext game;
    private readonly Func<string> page;
    private readonly Action<string> show;

    public InitiativeBar(GameContext game, Func<string> page, Action<string> show)
    {
        this.game = game;
        this.page = page;
        this.show = show;
        this.IsTabStop = false;
        this.Content = new Live(game, () => LiveKey.Of(this.Battle(), game.State.Scene.TargetId, page()), this.Render);
    }

    private static string Initials(string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var first = words.Length > 0 ? char.ToUpper(words[0][0], Words.Culture).ToString() : "?";
        if (words is not [_, .., var last])
        {
            return first;
        }

        return first + (last.All(char.IsDigit) ? last : char.ToUpper(last[0], Words.Culture));
    }

    private static Border Bar(UIElement content, bool isCalling, double height = double.NaN) => new()
    {
        Height = height,
        Padding = new Thickness(18, 0, 18, 0),
        Background = Ui.Brush(isCalling ? "AccentSoftBrush" : "PanelBrush"),
        BorderBrush = Ui.Brush(isCalling ? "AccentBrush" : "LineBrush"),
        BorderThickness = new Thickness(0, 0, 0, isCalling ? 2 : 1),
        Child = content,
    };

    private static StackPanel Saves(Combatant dying)
    {
        static Border Pip(bool isOn, string brush) => new() { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = Ui.Brush(isOn ? brush : "StageDeepBrush"), BorderBrush = Ui.Brush(brush), BorderThickness = new Thickness(1) };
        return Ui.Row(3, [
            .. Enumerable.Range(0, 3).Select(i => Pip(i < dying.DeathSaveSuccesses, "SuccessBrush")),
            new Border { Width = 3 },
            .. Enumerable.Range(0, 3).Select(i => Pip(i < dying.DeathSaveFailures, "DangerBrush")),
        ]).Align(HorizontalAlignment.Center).At(height: 15);
    }

    private static StackPanel Title(Battle battle, Combatant? current, bool isMine)
    {
        var waiting = battle.Combatants.Where(c => c.Initiative is null).Select(c => c.Name).ToList();
        var round = battle.Status == BattleStatus.Running ? Tr($"Round {battle.Round}") : Tr("Initiative");
        var below = waiting.Count > 0 ? Tr($"Waiting for {string.Join(", ", waiting)}") : current?.Name ?? battle.Name;
        return Ui.Column(0, Ui.Display(isMine ? Tr("Your turn!") : round, 20, "AccentBrush"), Ui.Soft(isMine ? $"{current!.Name} · {round}" : below, 12, false).At(maxWidth: 190)).Align(HorizontalAlignment.Left);
    }

    // While something else is shown, only the Dungeon Master still sees that the battle goes on.
    private Battle? Battle() => this.game.State.Scene is { Kind: SceneKind.Battle } scene
        ? this.game.State.Get<Battle>(scene.TargetId)
        : this.game.State.All<Battle>().FirstOrDefault(b => this.game.IsDungeonMaster && b.Status is BattleStatus.Initiative or BattleStatus.Running);

    private bool IsShown(Battle battle) => this.game.State.Scene is { Kind: SceneKind.Battle } scene && scene.TargetId == battle.Id;

    private Border Render()
    {
        if (this.Battle() is not { Status: BattleStatus.Initiative or BattleStatus.Running } battle)
        {
            return new Border();
        }

        if (!this.IsShown(battle))
        {
            return Bar(Ui.Columns("*,Auto", 12, Ui.Text(Tr($"{battle.Name} is waiting: round {Math.Max(1, battle.Round)}"), wraps: false), Ui.Primary(Tr("Back to the battle"), async () =>
            {
                await this.game.SendAsync(new ShowScene(SceneKind.Battle, battle.Id, battle.Name, []));
                this.show(TablePageId);
            }, Glyph.Swords)).Margin(0, 6, 0, 6), false);
        }

        var current = battle.Status == BattleStatus.Running ? battle.Find(battle.CurrentId) : null;
        var isMine = current is not null && this.game.OwnHeroes.Any(h => h.Id == current.CharacterId);
        var isAway = this.page() != TablePageId;
        var people = Ui.Row(4, battle.InOrder.Concat(battle.Combatants.Where(c => c.Initiative is null)).Select(c => this.Face(battle, c)));
        var order = new ScrollViewer { Content = people, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollMode = ScrollMode.Enabled, VerticalScrollMode = ScrollMode.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
        return Bar(Ui.Columns("Auto,*,Auto", 18, Title(battle, current, isMine), order, isAway ? this.Return(isMine) : null), isMine, Tall);
    }

    private Button Return(bool isMine)
    {
        Task Go()
        {
            this.show(TablePageId);
            return Task.CompletedTask;
        }

        return (isMine ? Ui.Primary(Tr("To the battle"), Go, Glyph.Swords) : Ui.Button(Tr("To the battle"), Go, Glyph.Swords)).Align(HorizontalAlignment.Right);
    }

    private StackPanel Face(Battle battle, Combatant combatant)
    {
        const int Size = 42;
        var isCurrent = combatant.Id == battle.CurrentId;
        var isDying = combatant is { CharacterId: not null, IsDown: true, IsDead: false };
        var circle = new Border
        {
            Width = Size,
            Height = Size,
            CornerRadius = new CornerRadius(Size / 2.0),
            Background = new SolidColorBrush(ThemeService.ToColor(combatant.Color)),
            BorderBrush = Ui.Brush(BorderOf(isCurrent, isDying)),
            BorderThickness = new Thickness(isCurrent || isDying ? 3 : 1),
            Opacity = OpacityOf(battle, combatant),
            Child = Ui.Text(Initials(combatant.Name), 14, isBold: true, wraps: false).Align(HorizontalAlignment.Center),
        };
        if (combatant.PictureId is { } picture)
        {
            _ = this.PaintAsync(circle, picture);
        }

        var name = Ui.Text(combatant.Name, 11, isCurrent ? "AccentBrush" : "TextSoftBrush", isCurrent, false).At(maxWidth: 72).Align(HorizontalAlignment.Center);
        var column = Ui.Column(3, circle.Align(HorizontalAlignment.Center), isDying ? Saves(combatant) : name);
        column.Width = 74;
        column.VerticalAlignment = VerticalAlignment.Center;
        if (isCurrent)
        {
            column.Loaded += (_, _) => column.StartBringIntoView();
        }

        string[] state =
        [
            combatant.Name,
            .. combatant.Initiative is { } rolled ? [Tr($"Initiative {rolled.ToString(CultureInfo.InvariantCulture)}")] : Array.Empty<string>(),
            .. combatant.Health.Length > 0 ? [Read(combatant.Health)] : Array.Empty<string>(),
            .. combatant.Conditions.Select(ConditionNames.Of),
        ];
        return column.Tip(string.Join(" · ", state));

        static string BorderOf(bool isCurrent, bool isDying)
        {
            if (isDying)
            {
                return "DangerBrush";
            }

            return isCurrent ? "AccentBrush" : "StageDeepBrush";
        }

        static double OpacityOf(Battle battle, Combatant combatant)
        {
            if (combatant.IsDead || combatant is { IsDown: true, CharacterId: null })
            {
                return 0.35;
            }

            return combatant.Initiative is null && battle.Status == BattleStatus.Initiative ? 0.55 : 1;
        }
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
