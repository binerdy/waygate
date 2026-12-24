using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Catalog;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public sealed partial class StoryPage : UserControl
{
    private readonly GameContext game;
    private readonly Selection selection;
    private string search = string.Empty;
    private string? kind;

    public StoryPage(GameContext game, Selection selection)
    {
        this.game = game;
        this.selection = selection;
        var list = new Live(game, () => LiveKey.Of(this.selection.EntryId, this.search, this.kind, game.State.All<CatalogEntry>().Select(e => (e.Id, e.Name, e.Kind, e.ParentId))), this.List);
        var detail = new Live(game, () => LiveKey.Of(this.selection.EntryId, game.State.Get<CatalogEntry>(this.selection.EntryId) is not null), this.Detail);
        var tools = Ui.Column(8,
            Ui.Columns("*,Auto", 6, Ui.Input(string.Empty, t =>
            {
                this.search = t;
                game.Refresh();
            }, Tr("Search")), this.AddButton()),
            Ui.Choice<string?>([null, .. EntryKind.BuiltIn], null, k => k ?? Tr("Everything"), k =>
            {
                this.kind = k;
                game.Refresh();
            }).At(width: 244));
        this.Content = Ui.Columns("276,*", 0, new Border { Child = Ui.Rows("Auto,*", 10, tools, list), Padding = new Thickness(16), BorderBrush = Ui.Brush("LineBrush"), BorderThickness = new Thickness(0, 0, 1, 0) }, detail);
    }

    public static string GlyphFor(string kind) => kind switch
    {
        EntryKind.Person or EntryKind.Hero => Glyph.Person,
        EntryKind.Creature or EntryKind.Battle => Glyph.Swords,
        EntryKind.Faction => Glyph.People,
        EntryKind.Location => Glyph.Map,
        EntryKind.Item => Glyph.Star,
        EntryKind.Secret => Glyph.Lock,
        EntryKind.Handout => Glyph.Picture,
        EntryKind.Session => Glyph.Notes,
        _ => Glyph.Library,
    };

    private Button AddButton()
    {
        var button = Ui.IconButton(Glyph.Add, Tr("New entry"), () => { }, "AccentBrush");
        var menu = new MenuFlyout();
        foreach (var name in EntryKind.BuiltIn)
        {
            var item = new MenuFlyoutItem { Text = name, Icon = new FontIcon { Glyph = GlyphFor(name) } };
            item.Click += async (_, _) => await this.AddAsync(name);
            menu.Items.Add(item);
        }

        button.Flyout = menu;
        return button;
    }

    private async Task AddAsync(string kindName)
    {
        if (await Ask.TextAsync(Tr($"New {Words.Inline(kindName)}"), Tr("Name"), yes: Tr("Create")) is not { } name)
        {
            return;
        }

        var parent = this.game.State.Get<CatalogEntry>(this.selection.EntryId) is { Kind: EntryKind.Location } place && kindName == EntryKind.Location ? place.Id : null;
        var entry = new CatalogEntry { Kind = kindName, Name = name, ParentId = parent, Snippets = [new Snippet()] };
        await this.game.SendAsync(new PutDocument(entry, $"Add {name}"));
        this.selection.EntryId = entry.Id;
        this.game.Refresh();
    }

    private UIElement List()
    {
        var all = this.game.State.All<CatalogEntry>().ToList();
        if (all.Count == 0)
        {
            return Ui.Empty(Glyph.Library, Tr("An empty world"), Tr("Start with a place, a person or your first session. Type @ in any text to link things together."));
        }

        var isFiltered = this.search.Trim().Length > 0 || this.kind is not null;
        var shown = all.Where(e => (this.kind is null || e.Kind == this.kind) && this.Matches(e)).ToList();
        if (isFiltered)
        {
            return Ui.Scroll(Ui.Column(1, shown.OrderBy(e => e.Name, StringComparer.CurrentCulture).Select(e => this.Line(e, 0))));
        }

        var children = all.Where(e => e.ParentId is not null).ToLookup(e => e.ParentId);
        var ids = all.Select(e => e.Id).ToHashSet();
        var groups = all.Where(e => e.ParentId is null || !ids.Contains(e.ParentId)).GroupBy(e => e.Kind).OrderBy(g => EntryKind.BuiltIn.Index().Where(k => k.Item == g.Key).Select(k => k.Index).DefaultIfEmpty(99).First());
        return Ui.Scroll(Ui.Column(12, groups.Select(g => Ui.Column(1, [Ui.Label(Tr(g.Key)), .. g.OrderBy(e => e.Name, StringComparer.CurrentCulture).SelectMany(e => this.Branch(e, children, 0))]))));
    }

    private IEnumerable<Button> Branch(CatalogEntry entry, ILookup<string?, CatalogEntry> children, int depth)
    {
        yield return this.Line(entry, depth);

        // Deeper nesting is cut off, which also protects against entries that contain each other.
        if (depth < 8)
        {
            foreach (var line in children[entry.Id].OrderBy(e => e.Name, StringComparer.CurrentCulture).SelectMany(e => this.Branch(e, children, depth + 1)))
            {
                yield return line;
            }
        }
    }

    private bool Matches(CatalogEntry entry)
    {
        var text = this.search.Trim();
        return text.Length == 0 || entry.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase) || entry.Alias.Contains(text, StringComparison.CurrentCultureIgnoreCase)
            || entry.Tags.Any(t => t.Contains(text, StringComparison.CurrentCultureIgnoreCase))
            || entry.Snippets.Any(s => s.Title.Contains(text, StringComparison.CurrentCultureIgnoreCase) || s.Text.Contains(text, StringComparison.CurrentCultureIgnoreCase));
    }

    private Button Line(CatalogEntry entry, int depth) => Ui.Pick(
        Ui.Columns("18,*", 8, Ui.Icon(GlyphFor(entry.Kind), 13, "TextSoftBrush"), Ui.Text(entry.Name.Length > 0 ? entry.Name : Tr("Unnamed"), wraps: false)).Margin(depth * 14),
        entry.Id == this.selection.EntryId,
        () =>
        {
            this.selection.EntryId = entry.Id;
            this.game.Refresh();
        },
        entry.Name);

    private UIElement Detail() => this.game.State.Get<CatalogEntry>(this.selection.EntryId) is { } entry
        ? new EntryEditor(this.game, entry)
        : Ui.Empty(Glyph.Library, Tr("Your story"), Tr("Choose something on the left, or create it. Players only ever see what you unlock for them."));
}
