using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public sealed partial class ChronicleView : UserControl
{
    private const int EveningsAtFirst = 3;

    private readonly GameContext game;
    private readonly HashSet<DateOnly> unfolded = [];
    private string query = string.Empty;
    private ChronicleKind? kind;
    private DateOnly? editing;
    private bool isReading;
    private int shown = EveningsAtFirst;

    public ChronicleView(GameContext game)
    {
        this.game = game;
        this.isReading = !game.IsDungeonMaster && game.State.All<SessionRecord>().Any();
        var tools = new Live(game, () => LiveKey.Of(this.kind, this.isReading), this.Filters);
        var evenings = new Live(game, () => LiveKey.Of(this.query, this.kind, this.isReading, this.unfolded, game.State.All<SessionRecord>(), this.shown, game.State.All<LogEntry>().Count(), game.State.All<LogEntry>().Select(l => l.At).DefaultIfEmpty().Max(), game.State.All<CatalogEntry>().Select(e => e.Name)), this.Evenings);
        var pages = Ui.Rows("Auto,*", 14, tools, evenings);
        this.Content = new Live(game, () => LiveKey.Of(this.editing), () => this.Editor() ?? (UIElement)pages);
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

    private static ScrollViewer Readable(StackPanel column) => Ui.Scroll(new Grid { ColumnDefinitions = { new ColumnDefinition { MaxWidth = 860 } }, Children = { column.Margin(0, 0, 14) } });

    private static string TitleOf(DateOnly day)
    {
        var text = day.ToString("D", Words.Culture);
        return char.ToUpper(text[0], Words.Culture) + text[1..];
    }

    private FlowPanel Filters() => Ui.Flow(4,
        this.Filter(Tr("What happened so far"), null, true),
        this.Filter(Tr("Everything"), null),
        this.Filter(Tr("Told"), ChronicleKind.Told),
        this.Filter(Tr("Shown"), ChronicleKind.Shown),
        this.Filter(Tr("Discovered"), ChronicleKind.Discovered),
        this.Filter(Tr("Battles"), ChronicleKind.Battle));

    private Button Filter(string text, ChronicleKind? wanted, bool isRecords = false)
    {
        var isOn = this.isReading == isRecords && this.kind == wanted;
        return Ui.Pick(Ui.Text(text, 13, isBold: isOn, wraps: false), isOn, () =>
        {
            this.kind = wanted;
            this.isReading = isRecords;
            this.game.Refresh();
        }, text);
    }

    private RecordEditor? Editor()
    {
        if (this.editing is not { } day || this.RecordOf(day) is not { } record)
        {
            return null;
        }

        var evening = Chronicle.Of(this.game.State, TimeZoneInfo.Local).FirstOrDefault(e => e.Day == day);
        return new RecordEditor(this.game, record, Ui.Column(14, (evening?.Events ?? []).Select(e => ChronicleRow.Build(this.game, e))), () => this.Edit(null));
    }

    private SessionRecord? RecordOf(DateOnly day) => this.game.State.All<SessionRecord>().FirstOrDefault(r => r.Day == day);

    private void Edit(DateOnly? day)
    {
        this.editing = day;
        this.game.Refresh();
    }

    private async Task WriteAsync(DateOnly day)
    {
        if (this.RecordOf(day) is null)
        {
            await this.game.SendAsync(new PutDocument(new SessionRecord { Day = day, Text = RecordFacts.Of(this.game, day, false) }, "Write a record"));
        }

        this.Edit(day);
    }

    private UIElement Records(StorySearch search)
    {
        var records = this.game.State.All<SessionRecord>().Where(r => search.Matches(r.Title, r.Text)).OrderBy(r => r.Day).ToList();
        if (records.Count == 0)
        {
            var hint = this.game.IsDungeonMaster ? Tr("Choose an evening under Everything and write down what happened. Your players read it once you publish it.") : Tr("Your Dungeon Master has not written down an evening yet.");
            return search.IsEmpty ? Ui.Empty(Glyph.Library, Tr("No record yet"), hint) : Ui.Soft(Tr("Nothing found."));
        }

        return Readable(Ui.Column(18, records.Select(r => Ui.Card(this.Record(r), 24))));
    }

    private StackPanel Record(SessionRecord record) => Ui.Column(
        10,
        Ui.Columns(
            "*,Auto,Auto",
            10,
            Ui.Column(2, Ui.Heading(record.Title.Length > 0 ? ReferenceText.ToPlainText(record.Title) : TitleOf(record.Day)), record.Title.Length > 0 ? Ui.Soft(TitleOf(record.Day), 12) : null),
            record.IsPublished ? null : Ui.Chip(Tr("Only you see it")),
            this.game.IsDungeonMaster ? Ui.IconButton(Glyph.Edit, Tr("Edit the record"), () => this.Edit(record.Day)) : null),
        Ui.Rich(record.Text, this.game.Open, 16));

    private UIElement Evenings()
    {
        var search = new StorySearch(this.query);
        if (this.isReading)
        {
            return this.Records(search);
        }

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
        return Readable(column);
    }

    private Border Evening(Evening evening)
    {
        var summary = Summary(evening);
        var record = this.kind is null && this.query.Trim().Length == 0 ? this.RecordOf(evening.Day) : null;
        var isFolded = record is not null && !this.unfolded.Contains(evening.Day);
        var write = this.game.IsDungeonMaster && this.RecordOf(evening.Day) is null ? Ui.Button(Tr("Write a record"), () => this.WriteAsync(evening.Day), Glyph.Edit) : null;
        var about = summary.Length > 0 ? Ui.Soft(summary, 12) : null;
        var fold = isFolded ? Tr("Show everything that happened") : Tr("Show the record only");
        return Ui.Card(Ui.Column(14, [
            record is null ? Ui.Columns("*,Auto", 10, Ui.Column(2, Ui.Heading(TitleOf(evening.Day)), about), write) : this.Record(record),
            record is null ? null : Ui.Link(fold, () => this.Fold(evening.Day)),
            .. isFolded ? [] : evening.Events.Select(e => ChronicleRow.Build(this.game, e)),
        ]), 20);
    }

    private void Fold(DateOnly day)
    {
        if (!this.unfolded.Remove(day))
        {
            this.unfolded.Add(day);
        }

        this.game.Refresh();
    }
}
