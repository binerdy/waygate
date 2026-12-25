using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Battles;
using Waygate.Core.Catalog;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public sealed partial class StoryPage : UserControl
{
    private readonly GameContext game;
    private readonly Selection selection;
    private string query = string.Empty;
    private string? kind;
    private string? textId;

    public StoryPage(GameContext game, Selection selection)
    {
        this.game = game;
        this.selection = selection;
        var list = new Live(game, () => LiveKey.Of(this.selection.EntryId, this.query, this.kind, game.State.All<CatalogEntry>().Select(e => (e.Id, e.Name, e.Kind, e.ParentId)), game.State.All<GameMap>().Select(m => m.Name), game.State.All<Battle>().Where(b => b.Status == BattleStatus.Prepared).Select(b => b.Name)), this.List);
        var detail = new Live(game, () => LiveKey.Of(this.selection.EntryId, this.selection.EditedId, game.State.Get<CatalogEntry>(this.selection.EntryId) is not null), this.Detail);
        var tools = Ui.Column(8,
            Ui.Columns("*,Auto", 6, Ui.Input(string.Empty, t =>
            {
                this.query = t;
                game.Refresh();
            }, Tr("Search")), this.AddButton()),
            Ui.Choice<string?>([null, .. EntryKind.BuiltIn], null, k => k is null ? Tr("Everything") : Tr(k), k =>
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
        EntryKind.Session or EntryKind.Note => Glyph.Notes,
        _ => Glyph.Library,
    };

    private Button AddButton()
    {
        var button = Ui.IconButton(Glyph.Add, Tr("New entry"), () => { }, "AccentBrush");
        var menu = new MenuFlyout();
        foreach (var name in EntryKind.BuiltIn)
        {
            var item = new MenuFlyoutItem { Text = Tr(name), Icon = new FontIcon { Glyph = GlyphFor(name) } };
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
        this.Edit(null);
    }

    private void Edit(string? text)
    {
        this.textId = text;
        this.selection.EditedId = this.selection.EntryId;
        this.game.Refresh();
    }

    private UIElement List()
    {
        var all = this.game.State.All<CatalogEntry>().ToList();
        if (all.Count == 0)
        {
            return Ui.Empty(Glyph.Library, Tr("An empty world"), Tr("Start with a place, a person or your first session. Type @ in any text to link things together."));
        }

        var search = new StorySearch(this.query);
        if (!search.IsEmpty || this.kind is not null)
        {
            return this.Found(all, search);
        }

        var children = all.Where(e => e.ParentId is not null).ToLookup(e => e.ParentId);
        var ids = all.Select(e => e.Id).ToHashSet();
        var groups = all.Where(e => e.ParentId is null || !ids.Contains(e.ParentId)).GroupBy(e => e.Kind).OrderBy(g => EntryKind.BuiltIn.Index().Where(k => k.Item == g.Key).Select(k => k.Index).DefaultIfEmpty(99).First());
        return Ui.Scroll(Ui.Column(12, groups.Select(g => Ui.Column(1, [Ui.Label(Tr(g.Key)), .. g.OrderBy(e => e.Name, Words.Order).SelectMany(e => this.Branch(e, children, 0))]))));
    }

    private IEnumerable<Button> Branch(CatalogEntry entry, ILookup<string?, CatalogEntry> children, int depth)
    {
        yield return this.Line(entry, depth);

        // Deeper nesting is cut off, which also protects against entries that contain each other.
        if (depth < 8)
        {
            foreach (var line in children[entry.Id].OrderBy(e => e.Name, Words.Order).SelectMany(e => this.Branch(e, children, depth + 1)))
            {
                yield return line;
            }
        }
    }

    private UIElement Found(List<CatalogEntry> all, StorySearch search)
    {
        string? Excerpt(CatalogEntry entry, bool isNamed) => isNamed ? null : entry.Snippets.Select(s => search.Excerpt(s.Text, 90)).FirstOrDefault(t => t is not null);
        var entries = all.Where(e => this.kind is null || e.Kind == this.kind)
            .Select(e => (Entry: e, IsNamed: search.Matches(e.Name, e.Alias)))
            .Where(e => e.IsNamed || search.Matches([e.Entry.Name, e.Entry.Alias, .. e.Entry.Tags, .. e.Entry.Snippets.SelectMany(s => new[] { s.Title, s.Text })]))
            .OrderBy(e => !e.IsNamed)
            .ThenBy(e => e.Entry.Name, Words.Order)
            .Select(e => (UIElement)this.Line(e.Entry, 0, Excerpt(e.Entry, e.IsNamed)))
            .ToList();
        List<Button> battles = search.IsEmpty ? [] : [.. this.game.State.All<Battle>().Where(b => b.Status == BattleStatus.Prepared && search.Matches([b.Name, b.Notes, .. b.Combatants.Select(c => c.Name)])).OrderBy(b => b.Name, Words.Order).Select(b => this.Other(Glyph.Swords, b.Name, b.Id))];
        List<Button> maps = search.IsEmpty ? [] : [.. this.game.State.All<GameMap>().Where(m => search.Matches([m.Name, .. m.Markers.Select(k => k.Label)])).OrderBy(m => m.Name, Words.Order).Select(m => this.Other(Glyph.Map, m.Name, m.Id))];
        return entries.Count + battles.Count + maps.Count == 0
            ? Ui.Soft(Tr("Nothing found."))
            : Ui.Scroll(Ui.Column(12, Group(null, entries), Group(Tr("Battles"), battles), Group(Tr("Maps"), maps)));

        static StackPanel? Group(string? title, IReadOnlyList<UIElement> lines)
        {
            var heading = title is null ? null : Ui.Label(title);
            return lines.Count == 0 ? null : Ui.Column(1, [heading, .. lines]);
        }
    }

    private Button Other(string glyph, string name, string id) => Ui.Pick(Ui.Columns("18,*", 8, Ui.Icon(glyph, 13, "TextSoftBrush"), Ui.Text(name, wraps: false)), false, () => this.game.Open(id), name);

    private UserControl Page(CatalogEntry entry) => this.selection.EditedId == entry.Id
        ? new EntryEditor(this.game, entry, this.textId, () =>
        {
            this.selection.EditedId = null;
            this.game.Refresh();
        })
        : new EntryReader(this.game, entry.Id, this.Edit);

    private Button Line(CatalogEntry entry, int depth, string? excerpt = null) => Ui.Pick(
        Ui.Columns("18,*", 8, Ui.Icon(GlyphFor(entry.Kind), 13, "TextSoftBrush"), Ui.Column(1, Ui.Text(entry.Name.Length > 0 ? entry.Name : Tr("Unnamed"), wraps: false), excerpt is null ? null : Ui.Soft(excerpt, 11))).Margin(depth * 14),
        entry.Id == this.selection.EntryId,
        () =>
        {
            this.selection.EntryId = entry.Id;
            this.selection.EditedId = null;
            this.game.Refresh();
        },
        entry.Name);

    private UIElement Detail() => this.game.State.Get<CatalogEntry>(this.selection.EntryId) is { } entry
        ? this.Page(entry)
        : Ui.Empty(Glyph.Library, Tr("Your story"), Tr("Choose something on the left, or create it. Players only ever see what you unlock for them."));
}
