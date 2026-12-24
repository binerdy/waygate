using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Catalog;

namespace Waygate.App.Views;

public sealed partial class JournalPage : UserControl
{
    private readonly GameContext game;
    private readonly Selection selection;
    private bool showsNotes;

    public JournalPage(GameContext game, Selection selection)
    {
        this.game = game;
        this.selection = selection;
        this.showsNotes = selection.EntryId is null;
        var body = new Live(game, () => LiveKey.Of(this.showsNotes), () => this.showsNotes ? new NotesView(game) : this.Known());
        var tabs = new Live(game, () => LiveKey.Of(this.showsNotes), () => Ui.Row(6, this.Tab(Tr("Notes"), true), this.Tab(Tr("What you know"), false)));
        this.Content = Ui.Rows("Auto,*", 16, Ui.Columns("*,Auto", 12, Ui.Title(Tr("Journal")), tabs), body).Margin(24, 24, 24, 24);
    }

    private Button Tab(string text, bool isNotes) => Ui.Pick(Ui.Text(text, isBold: this.showsNotes == isNotes), this.showsNotes == isNotes, () =>
    {
        this.showsNotes = isNotes;
        this.game.Refresh();
    }, text);

    private Grid Known()
    {
        var list = new Live(this.game, () => LiveKey.Of(this.selection.EntryId, this.game.State.All<CatalogEntry>()), () =>
        {
            var groups = this.game.State.All<CatalogEntry>().GroupBy(e => e.Kind).OrderBy(g => g.Key, StringComparer.CurrentCulture).ToList();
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
        Ui.Column(1, [Ui.Label(Tr(group.Key)), .. group.OrderBy(e => e.Name, StringComparer.CurrentCulture).Select(this.Line)]);

    private Button Line(CatalogEntry entry) => Ui.Pick(Ui.Text(Words.NameOf(entry), wraps: false), entry.Id == this.selection.EntryId, () =>
    {
        this.selection.EntryId = entry.Id;
        this.game.Refresh();
    }, entry.Name);
}
