using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;

namespace Waygate.App.Views;

public sealed partial class JournalPage : UserControl
{
    private const int MostHits = 60;

    private readonly GameContext game;
    private readonly Selection selection;
    private string query = string.Empty;
    private string? hitId;

    public JournalPage(GameContext game, Selection selection)
    {
        this.game = game;
        this.selection = selection;
        var search = Ui.Input(string.Empty, t =>
        {
            this.query = t;
            game.Refresh();
        }, Tr("Search everything")).At(width: 230).Align(HorizontalAlignment.Right);
        var body = new Live(game, () => LiveKey.Of(this.IsSearching, this.selection.Tab), this.Body);
        var tabs = new Live(game, () => LiveKey.Of(this.IsSearching, this.selection.Tab, game.Marks?.CountNotes("journal")), () => Ui.Row(6, this.Tab(Tr("What you know"), JournalTab.Known), this.Tab(Tr("Chronicle"), JournalTab.Chronicle), this.Tab(Tr("Notes"), JournalTab.Notes)));
        this.Content = Ui.Rows("Auto,*", 16, Ui.Columns("*,Auto,Auto", 14, Ui.Title(Tr("Journal")), tabs, search), body).Margin(24, 24, 24, 24);
    }

    private bool IsSearching => this.query.Trim().Length > 0;

    private Button Tab(string text, string tab)
    {
        var isOpen = !this.IsSearching && this.selection.Tab == tab;
        return Ui.Pick(Ui.Text(text, isBold: isOpen, wraps: false), isOpen, () =>
        {
            this.selection.Tab = tab;
            this.game.Refresh();
        }, text).Enabled(!this.IsSearching);
    }

    private UIElement Body() => this.selection.Tab switch
    {
        _ when this.IsSearching => this.Found(),
        JournalTab.Chronicle => new ChronicleView(this.game),
        JournalTab.Notes => new NotesView(this.game, this.selection),
        _ => this.Known(),
    };

    private Grid Known()
    {
        var list = new Live(this.game, () => LiveKey.Of(this.selection.EntryId, this.game.State.All<CatalogEntry>(), this.game.State.All<CatalogEntry>().Select(e => this.game.Marks?.IsNew(e.Id))), () =>
        {
            var groups = this.game.State.All<CatalogEntry>().GroupBy(e => e.Kind).OrderBy(g => Tr(g.Key), Words.Order).ToList();
            return groups.Count == 0
                ? Ui.Soft(Tr("Nothing yet. Whatever your character learns appears here."))
                : Ui.Scroll(Ui.Column(12, groups.Select(this.Group)));
        });
        var detail = new Live(this.game, () => LiveKey.Of(this.selection.EntryId), () => this.selection.EntryId is { } id
            ? Ui.Scroll(Ui.Card(new EntryCard(this.game, id), 20))
            : Ui.Empty(Glyph.Library, Tr("What you know"), Tr("Choose something on the left.")));
        return Ui.Columns("250,*", 18, list, detail);
    }

    private StackPanel Group(IGrouping<string, CatalogEntry> group) =>
        Ui.Column(1, [Ui.Label(Tr(group.Key)), .. group.OrderBy(Words.NameOf, Words.Order).Select(this.Line)]);

    private Button Line(CatalogEntry entry) => Ui.Pick(Ui.Columns("*,Auto", 6, Ui.Text(Words.NameOf(entry), wraps: false), this.game.Marks?.IsNew(entry.Id) == true ? NewChip.Make() : null), entry.Id == this.selection.EntryId, () =>
    {
        this.selection.EntryId = entry.Id;
        this.game.Refresh();
    }, entry.Name);

    // The hits stay beside the page that is read, so one can go through them.
    private Grid Found()
    {
        var list = new Live(this.game, () => LiveKey.Of(this.query, this.hitId, this.game.State.All<CatalogEntry>(), this.game.State.All<Note>(), this.game.State.All<LogEntry>().Count()), this.Hits);
        var detail = new Live(this.game, () => LiveKey.Of(this.hitId), () => this.hitId switch
        {
            { } id when this.game.State.Get<CatalogEntry>(id) is not null => Ui.Scroll(Ui.Card(new EntryCard(this.game, id), 20)),
            { } id when this.game.State.Get<Note>(id) is not null => Ui.Scroll(new NoteCard(this.game, id)),
            { } id when this.game.State.Get<LogEntry>(id) is { } entry && Chronicle.KindOf(entry) is { } kind => Ui.Scroll(Ui.Card(Ui.Column(14, Ui.Heading(entry.At.ToLocalTime().ToString("D", Words.Culture)), ChronicleRow.Build(this.game, new ChronicleEvent(kind, [entry]))), 20)),
            _ => Ui.Empty(Glyph.Search, Tr("Search everything"), Tr("What you know, what was told and shown, and all notes you can read.")),
        });
        return Ui.Columns("310,*", 18, list, detail);
    }

    private UIElement Hits()
    {
        var search = new StorySearch(this.query);
        var known = this.game.State.All<CatalogEntry>()
            .Where(e => search.Matches([Words.NameOf(e), .. e.Snippets.SelectMany(s => new[] { s.Title, s.Text })]))
            .OrderBy(e => !search.Matches(Words.NameOf(e))).ThenBy(Words.NameOf, Words.Order)
            .Select(e => this.Hit(e.Id, StoryPage.GlyphFor(e.Kind), Words.NameOf(e), e.Snippets.Select(s => search.Excerpt(s.Text)).FirstOrDefault(t => t is not null)))
            .ToList();
        var notes = NotesView.Sorted(this.game).Where(n => search.Matches(n.Title, n.Text)).Select(n => this.Hit(n.Id, Glyph.Notes, this.game.NameOf(n.Id), search.Excerpt(n.Text) ?? NoteCard.About(this.game, n))).ToList();
        var told = this.game.State.All<LogEntry>().Where(l => l.Kind == LogKind.Story && search.Matches(l.Text)).OrderByDescending(l => l.At).Take(MostHits)
            .Select(l => this.Hit(l.Id, l.PictureId is null ? Glyph.Library : Glyph.Picture, l.At.ToLocalTime().ToString("g", Words.Culture), search.Excerpt(l.PictureId is null ? l.Text : Chronicle.CaptionOf(l)))).ToList();
        return known.Count + notes.Count + told.Count == 0
            ? Ui.Soft(Tr("Nothing found.")).Align(HorizontalAlignment.Left, VerticalAlignment.Top)
            : Ui.Scroll(Ui.Column(14, Section(Tr("What you know"), known), Section(Tr("Told and shown"), told), Section(Tr("Notes"), notes)));

        static StackPanel? Section(string title, List<Button> hits) => hits.Count == 0 ? null : Ui.Column(1, [Ui.Label(title), .. hits]);
    }

    private Button Hit(string id, string glyph, string title, string? excerpt) => Ui.Pick(
        Ui.Columns("18,*", 8, Ui.Icon(glyph, 13, "TextSoftBrush").Align(HorizontalAlignment.Left, VerticalAlignment.Top).Margin(0, 2), Ui.Column(1, Ui.Text(title, wraps: false), excerpt is { Length: > 0 } ? Ui.Soft(excerpt, 12) : null)),
        id == this.hitId,
        () =>
        {
            this.hitId = id;
            this.game.Refresh();
        },
        title);
}
