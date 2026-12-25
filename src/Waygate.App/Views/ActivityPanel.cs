using System.Globalization;
using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Dice;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public sealed partial class ActivityPanel : UserControl
{
    private const int Shown = 150;

    private static readonly int[] DieSides = [4, 6, 8, 10, 12, 20, 100];

    private readonly GameContext game;
    private readonly Dictionary<string, IdeaDraft> ideas = [];
    private readonly StackPanel lines = Ui.Column(2);
    private readonly ScrollViewer scroll;
    private Dictionary<(LogEntry Entry, string Audience, string Readers), Grid> rows = [];
    private string expression = string.Empty;
    private bool showsNext;
    private CheckBox? openly;
    private string query = string.Empty;

    public ActivityPanel(GameContext game)
    {
        this.game = game;
        this.scroll = Ui.Scroll(this.lines, 12);
        var checks = new Live(game, () => LiveKey.Of(this.OpenChecks()), this.Checks);
        var log = new Live(game, () => LiveKey.Of(this.query, this.Entries()), this.Log);
        var search = Ui.Input(string.Empty, t =>
        {
            this.query = t;
            game.Refresh();
        }, Tr("Search the log")).Margin(12, 10, 12);
        KeepUnasked(search);
        this.Content = new Border
        {
            Background = Ui.Brush("StageDeepBrush"),
            BorderBrush = Ui.Brush("LineBrush"),
            BorderThickness = new Thickness(1, 0, 0, 0),
            Child = Ui.Rows("Auto,Auto,*,Auto", 0, checks, search, log, this.Tray()),
        };
    }

    private bool IsSecret => this.game.IsDungeonMaster && !this.showsNext;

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

    // A clicked button that is rebuilt hands its focus to the next control, which would be this one.
    private static void KeepUnasked(TextBox box)
    {
        var isHovered = false;
        box.PointerEntered += (_, _) => isHovered = true;
        box.PointerExited += (_, _) => isHovered = false;
        box.GettingFocus += (_, e) =>
        {
            if (e.FocusState == FocusState.Pointer && !isHovered)
            {
                e.TryCancel();
            }
        };
    }

    private static string Describe(DiceRoll roll)
    {
        var dice = string.Join(" + ", roll.Dice.Where(d => !d.IsDropped).Select(d => d.Value.ToString(CultureInfo.InvariantCulture)));
        var dropped = roll.Dice.Where(d => d.IsDropped).Select(d => d.Value.ToString(CultureInfo.InvariantCulture)).ToList();
        var ignored = dropped.Count > 0 ? Tr($" ({string.Join(", ", dropped)} dropped)") : string.Empty;
        var bonus = roll.Modifier == 0 ? string.Empty : $" {Ui.WithSign(roll.Modifier)}";
        return $"{roll.Expression}: {dice}{bonus}{ignored}";
    }

    private static string StateOf(CheckResult? result) => result switch
    {
        null => Tr("rolls…"),
        _ => Outcome(result),
    };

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

    private List<LogEntry> Entries()
    {
        var search = new StorySearch(this.query);
        return [.. this.game.State.All<LogEntry>().Where(e => search.Matches(e.Text)).OrderByDescending(e => e.At).ThenByDescending(e => e.Id, StringComparer.Ordinal).Take(Shown)];
    }

    private UIElement Log()
    {
        var entries = this.Entries();
        if (entries.Count == 0 && this.query.Length > 0)
        {
            return Ui.Soft(Tr("Nothing found.")).Margin(12, 12);
        }

        // Building all lines anew for every throw left megabytes of discarded texts behind each time.
        var known = this.rows;
        this.rows = entries.Select(e => (Entry: e, Audience: this.Audience(e), Readers: PrivateMark.TextFor(this.game, e))).ToDictionary(k => k, k => known.GetValueOrDefault(k) ?? this.Line(k.Entry, k.Audience));
        foreach (var (_, old) in known.Where(k => !this.rows.ContainsKey(k.Key)))
        {
            this.lines.Children.Remove(old);
        }

        foreach (var (index, row) in this.rows.Values.Index())
        {
            if (index == this.lines.Children.Count || this.lines.Children[index] != row)
            {
                this.lines.Children.Insert(index, row);
            }
        }

        return this.scroll;
    }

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
            var row = Ui.Columns("*,Auto,Auto", 6, Ui.Text(this.game.NameOf(id)), Ui.Soft(StateOf(result)), this.game.IsDungeonMaster ? this.HelpAlong(check, id, result) : null);
            return Ui.Column(0, row, result is null ? null : this.HowOf(check, result));
        });
        var undecided = check.Ideas.Where(i => this.game.IsDungeonMaster && i.IsAccepted is null).Select(i => new IdeaCard(this.game, check, i, this.DraftOf(i)));
        return Ui.Card(Ui.Column(4,
            [Ui.Columns("*,Auto", 6, Ui.Text(Read(check.Title) + target, 14, "AccentBrush", true), this.game.IsDungeonMaster ? Ui.IconButton(Glyph.Clear, Tr("Close this check"), () => this.game.SendAsync(new CloseCheck(check.Id))) : null), .. people, .. undecided]), 10);
    }

    private IdeaDraft DraftOf(CheckIdea idea)
    {
        if (!this.ideas.TryGetValue(idea.Id, out var draft))
        {
            draft = new IdeaDraft();
            this.ideas[idea.Id] = draft;
        }

        return draft;
    }

    private Button? HelpAlong(Check check, string heroId, CheckResult? result) => result switch
    {
        null => Ui.IconButton(Glyph.Play, Tr($"Roll for {this.game.NameOf(heroId)}"), () => this.game.SendAsync(new RollCheck(check.Id, heroId))),
        { IsUndecided: true } => Ui.IconButton(Glyph.Check, Tr("Leave it at that"), () => this.game.SendAsync(new TurnCheck(check.Id, heroId, null))),
        _ => null,
    };

    private TextBlock? HowOf(Check check, CheckResult result)
    {
        var isOther = result.Way is { } way && (way.Ability != check.Ability || way.SkillId != check.SkillId);
        List<string> parts = [isOther ? ChallengeCard.NameOf(this.game, check.Kind, result.Way!) : string.Empty, .. result.Helped.Select(Read), result.IsUndecided ? Tr("may turn it around") : string.Empty];
        parts.RemoveAll(p => p.Length == 0);
        return parts.Count == 0 ? null : Ui.Soft(string.Join(" · ", parts), 11);
    }

    private Grid Line(LogEntry entry, string audience)
    {
        var isPrivate = PrivateMark.IsPrivate(entry);
        var words = entry.Kind == LogKind.Story ? entry.Text : Read(entry.Text);
        UIElement text = Ui.Column(1,
            isPrivate ? PrivateMark.Label(this.game, entry) : null,
            entry.PictureId is null ? Ui.Rich(words, this.game.Open, 13) : this.PictureLine(entry),
            entry.Roll is { } roll ? Ui.Soft(Describe(roll), 11) : null,
            this.Readers(entry, audience));
        text = isPrivate ? PrivateMark.Frame(text) : text;
        var row = Ui.Columns("20,*", 8, Ui.Icon(GlyphFor(entry.Kind), 13, entry.Kind == LogKind.Discovery ? "AccentBrush" : "TextSoftBrush").Align(HorizontalAlignment.Left, VerticalAlignment.Top).Margin(0, 3), text);
        row.Padding = new Thickness(0, 5, 0, 5);
        return row;
    }

    private UIElement Readers(LogEntry entry, string audience)
    {
        var text = Ui.Soft(audience, 10);
        return !this.game.IsDungeonMaster || entry.IsForEveryone
            ? text
            : Ui.Row(8, text, Ui.Ghost(Ui.Soft(Tr("Reveal"), 10), () => this.game.SendAsync(new RevealLogEntry(entry.Id)), Tr("Show this entry to everyone")).Tip(Tr("Show this entry to everyone")));
    }

    private Button PictureLine(LogEntry entry)
    {
        var caption = Chronicle.CaptionOf(entry);
        var words = caption.Length > 0 ? Tr($"Shown: {ReferenceText.ToPlainText(caption)}") : Read(entry.Text);
        var row = Ui.Ghost(Ui.Columns("*,64", 8, Ui.Text(words, 13, "AccentBrush"), new PictureView(this.game, entry.PictureId).At(width: 64, height: 46)), () => PictureDialog.OpenAsync(this.game, entry.PictureId!, caption), Tr("Look at the picture"));
        row.Padding = new Thickness(0, 2, 0, 2);
        row.HorizontalAlignment = HorizontalAlignment.Stretch;
        return row;
    }

    private string Audience(LogEntry entry)
    {
        var time = entry.At.ToLocalTime().ToString("t", Words.Culture);
        if (!this.game.IsDungeonMaster || entry.IsForEveryone || PrivateMark.IsPrivate(entry))
        {
            return time;
        }

        if (entry.CharacterIds.Count == 0)
        {
            return Tr($"{time} · only you");
        }

        var names = this.game.Heroes.All(h => entry.CharacterIds.Contains(h.Id)) ? string.Empty : PrivateMark.NamesOf(this.game, entry.CharacterIds);
        return names.Length > 0 ? $"{time} · {names}" : time;
    }

    private string RollLabel() => this switch
    {
        { IsSecret: true } => Tr("Roll in secret"),
        { game.IsDungeonMaster: true } => Tr("Roll openly"),
        _ => Tr("Roll"),
    };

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
        var roll = new Border();
        this.openly = Ui.Tick(Tr("Show the next throw to everyone"), this.showsNext, on =>
        {
            this.showsNext = on;
            roll.Child = Ui.Primary(this.RollLabel(), Roll);
        });
        roll.Child = Ui.Primary(this.RollLabel(), Roll);
        async Task Roll()
        {
            var hero = this.game.IsDungeonMaster ? null : this.game.Hero?.Id;
            var text = this.expression.Trim().Length > 0 ? this.expression.Trim() : "1d20";
            if ((await this.game.SendAsync(new RollDice(text, CharacterId: hero, IsSecret: this.IsSecret))).IsAccepted)
            {
                this.openly?.IsChecked = false;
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
            Child = Ui.Column(8, dice, Ui.Columns("*,Auto", 6, box, roll), this.game.IsDungeonMaster ? Ui.Column(0, this.openly, Ui.Soft(Tr("Otherwise only you see it. You can reveal it later in the log."), 11)) : null),
        };
    }
}
