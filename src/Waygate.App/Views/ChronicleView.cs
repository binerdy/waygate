using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;

namespace Waygate.App.Views;

public sealed partial class ChronicleView : UserControl
{
    private const int EveningsAtFirst = 3;

    private readonly GameContext game;
    private string query = string.Empty;
    private ChronicleKind? kind;
    private int shown = EveningsAtFirst;

    public ChronicleView(GameContext game)
    {
        this.game = game;
        var tools = new Live(game, () => LiveKey.Of(this.kind), this.Filters);
        var evenings = new Live(game, () => LiveKey.Of(this.query, this.kind, this.shown, game.State.All<LogEntry>().Count(), game.State.All<LogEntry>().Select(l => l.At).DefaultIfEmpty().Max(), game.State.All<CatalogEntry>().Select(e => e.Name)), this.Evenings);
        this.Content = Ui.Rows("Auto,*", 14, tools, evenings);
    }

    public void Search(string text)
    {
        this.query = text;
        this.game.Refresh();
    }

    private static string Summary(Evening evening)
    {
        (ChronicleKind Kind, Func<int, string> Text)[] parts =
        [
            (ChronicleKind.Told, n => Tr($"{n} told")),
            (ChronicleKind.Shown, n => Tr($"{n} shown")),
            (ChronicleKind.Discovered, n => Tr($"{n} discovered")),
        ];
        return string.Join(" · ", parts.Select(p => (p.Text, Count: evening.Count(p.Kind))).Where(p => p.Count > 0).Select(p => p.Text(p.Count)));
    }

    private static string TitleOf(DateOnly day)
    {
        var text = day.ToString("D", Words.Culture);
        return char.ToUpper(text[0], Words.Culture) + text[1..];
    }

    private FlowPanel Filters() => Ui.Flow(4,
        this.Filter(Tr("Everything"), null),
        this.Filter(Tr("Told"), ChronicleKind.Told),
        this.Filter(Tr("Shown"), ChronicleKind.Shown),
        this.Filter(Tr("Discovered"), ChronicleKind.Discovered),
        this.Filter(Tr("Battles"), ChronicleKind.Battle));

    private Button Filter(string text, ChronicleKind? wanted) => Ui.Pick(Ui.Text(text, 13, isBold: this.kind == wanted, wraps: false), this.kind == wanted, () =>
    {
        this.kind = wanted;
        this.game.Refresh();
    }, text);

    private UIElement Evenings()
    {
        var search = new StorySearch(this.query);
        var all = Chronicle.Of(this.game.State, TimeZoneInfo.Local, (e, k) => (this.kind is null || this.kind == k) && search.Matches(e.Text, this.game.State.Get<CatalogEntry>(e.EntryId)?.Name));
        if (all.Count == 0)
        {
            return search.IsEmpty && this.kind is null
                ? Ui.Empty(Glyph.History, Tr("Nothing has happened yet"), Tr("What is told, shown and discovered at the table is written down here, evening by evening."))
                : Ui.Soft(Tr("Nothing found."));
        }

        var visible = search.IsEmpty ? all.Take(this.shown) : all;
        var column = Ui.Column(18, [
            .. visible.Select(this.Evening),
            search.IsEmpty && all.Count > this.shown
                ? Ui.Button(Tr("Show earlier evenings"), () =>
                {
                    this.shown += EveningsAtFirst;
                    this.game.Refresh();
                }).Align(HorizontalAlignment.Center)
                : null,
        ]);
        var readable = new Grid { ColumnDefinitions = { new ColumnDefinition { MaxWidth = 860 } }, Children = { column.Margin(0, 0, 14) } };
        return Ui.Scroll(readable);
    }

    private Border Evening(Evening evening)
    {
        var summary = Summary(evening);
        return Ui.Card(Ui.Column(14, [
            Ui.Column(2, Ui.Heading(TitleOf(evening.Day)), summary.Length > 0 ? Ui.Soft(summary, 12) : null),
            .. evening.Events.Select(e => ChronicleRow.Build(this.game, e)),
        ]), 20);
    }
}
