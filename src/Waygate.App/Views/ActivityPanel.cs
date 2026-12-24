using System.Globalization;
using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Dice;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public sealed partial class ActivityPanel : UserControl
{
    private const int Shown = 150;

    private static readonly int[] DieSides = [4, 6, 8, 10, 12, 20, 100];

    private readonly GameContext game;
    private string expression = string.Empty;
    private bool isSecret;

    public ActivityPanel(GameContext game)
    {
        this.game = game;
        var checks = new Live(game, () => LiveKey.Of(this.OpenChecks()), this.Checks);
        var log = new Live(game, () => LiveKey.Of(this.Entries()), () => Ui.Scroll(Ui.Column(2, this.Entries().Select(this.Line)), 12));
        this.Content = new Border
        {
            Background = Ui.Brush("StageDeepBrush"),
            BorderBrush = Ui.Brush("LineBrush"),
            BorderThickness = new Thickness(1, 0, 0, 0),
            Child = Ui.Rows("Auto,*,Auto", 0, checks, log, this.Tray()),
        };
    }

    private static string GlyphFor(LogKind kind) => kind switch
    {
        LogKind.Story => Glyph.Library,
        LogKind.Check => Glyph.Check,
        LogKind.Battle => Glyph.Swords,
        LogKind.Discovery => Glyph.Unlock,
        LogKind.Character => Glyph.Person,
        LogKind.Roll => Glyph.Star,
        _ => Glyph.Table,
    };

    private static string Describe(DiceRoll roll)
    {
        var dice = string.Join(" + ", roll.Dice.Where(d => !d.IsDropped).Select(d => d.Value.ToString(CultureInfo.InvariantCulture)));
        var dropped = roll.Dice.Where(d => d.IsDropped).Select(d => d.Value.ToString(CultureInfo.InvariantCulture)).ToList();
        var ignored = dropped.Count > 0 ? Tr($" ({string.Join(", ", dropped)} dropped)") : string.Empty;
        var bonus = roll.Modifier == 0 ? string.Empty : $" {Ui.WithSign(roll.Modifier)}";
        return $"{roll.Expression}: {dice}{bonus}{ignored}";
    }

    private static string Outcome(CheckResult result)
    {
        var verdict = result.IsSuccess == true ? Tr("success") : Tr("failure");
        return result.IsSuccess is null ? $"{result.Roll.Total}" : $"{result.Roll.Total} · {verdict}";
    }

    // A second click on the same die raises its count instead of adding another term.
    private static string Append(string text, int sides)
    {
        var terms = text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
        var index = terms.FindIndex(t => t.EndsWith($"d{sides}", StringComparison.OrdinalIgnoreCase));
        if (index < 0)
        {
            return string.Join('+', [.. terms, $"1d{sides}"]);
        }

        var count = int.TryParse(terms[index][..terms[index].IndexOf('d', StringComparison.OrdinalIgnoreCase)], NumberStyles.None, CultureInfo.InvariantCulture, out var known) ? known : 1;
        terms[index] = $"{count + 1}d{sides}";
        return string.Join('+', terms);
    }

    private List<LogEntry> Entries() => [.. this.game.State.All<LogEntry>().OrderByDescending(e => e.At).ThenByDescending(e => e.Id, StringComparer.Ordinal).Take(Shown)];

    private List<Check> OpenChecks() => [.. this.game.State.All<Check>().Where(c => c.IsOpen).OrderBy(c => c.At)];

    private Border Checks()
    {
        var open = this.OpenChecks();
        return open.Count == 0 ? new Border() : new Border { Padding = new Thickness(12), Child = Ui.Column(8, open.Select(this.CheckCard)) };
    }

    private Border CheckCard(Check check)
    {
        var target = check.TargetNumber is { } number && (this.game.IsDungeonMaster || check.ShowsTargetNumber) ? Tr($" · target {number}") : string.Empty;
        var people = check.CharacterIds.Select(id =>
        {
            var result = check.ResultOf(id);
            var state = result is null ? Tr("rolls…") : Outcome(result);
            var row = Ui.Columns("*,Auto,Auto", 6, Ui.Text(this.game.NameOf(id)), Ui.Soft(state), this.game.IsDungeonMaster && result is null
                ? Ui.IconButton(Glyph.Play, Tr($"Roll for {this.game.NameOf(id)}"), () => this.game.SendAsync(new RollCheck(check.Id, id)))
                : null);
            return row;
        });
        return Ui.Card(Ui.Column(4,
            [Ui.Columns("*,Auto", 6, Ui.Text(Read(check.Title) + target, 14, "AccentBrush", true), this.game.IsDungeonMaster ? Ui.IconButton(Glyph.Clear, Tr("Close this check"), () => this.game.SendAsync(new CloseCheck(check.Id))) : null), .. people]), 10);
    }

    private Grid Line(LogEntry entry)
    {
        var text = Ui.Column(1,
            Ui.Rich(entry.Kind == LogKind.Story && entry.PictureId is null ? entry.Text : Read(entry.Text), this.game.Open, 13),
            entry.Roll is { } roll ? Ui.Soft(Describe(roll), 11) : null,
            Ui.Soft(this.Audience(entry), 10));
        var row = Ui.Columns("20,*", 8, Ui.Icon(GlyphFor(entry.Kind), 13, entry.Kind == LogKind.Discovery ? "AccentBrush" : "TextSoftBrush").Align(HorizontalAlignment.Left, VerticalAlignment.Top).Margin(0, 3), text);
        row.Padding = new Thickness(0, 5, 0, 5);
        return row;
    }

    private string Audience(LogEntry entry)
    {
        var time = entry.At.ToLocalTime().ToString("t", Words.Culture);
        if (!this.game.IsDungeonMaster || entry.IsForEveryone)
        {
            return time;
        }

        return entry.CharacterIds.Count == 0 ? Tr($"{time} · only you") : $"{time} · {string.Join(", ", entry.CharacterIds.Select(this.game.NameOf))}";
    }

    private Border Tray()
    {
        var box = Ui.Input(this.expression, t => this.expression = t, "2d6+3");
        var dice = Ui.Flow(4, DieSides.Select(sides =>
        {
            var button = Ui.Button($"d{sides}", () =>
            {
                box.Text = Append(this.expression, sides);
            });
            button.Padding = new Thickness(8, 4, 8, 5);
            return button;
        }));
        async Task Roll()
        {
            var hero = this.game.IsDungeonMaster ? null : this.game.Hero?.Id;
            var text = this.expression.Trim().Length > 0 ? this.expression.Trim() : "1d20";
            if ((await this.game.SendAsync(new RollDice(text, CharacterId: hero, IsSecret: this.isSecret))).IsAccepted)
            {
                box.Text = string.Empty;
            }
        }

        box.KeyDown += async (_, e) =>
        {
            if (e.Key == Windows.System.VirtualKey.Enter)
            {
                e.Handled = true;
                await Ui.RunAsync(null, Roll);
            }
        };
        return new Border
        {
            Padding = new Thickness(12),
            BorderBrush = Ui.Brush("LineBrush"),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = Ui.Column(8, dice, Ui.Columns("*,Auto", 6, box, Ui.Primary(Tr("Roll"), Roll)), this.game.IsDungeonMaster ? Ui.Tick(Tr("Secret, only you see it"), this.isSecret, on => this.isSecret = on) : null),
        };
    }
}
