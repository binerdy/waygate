using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Table;
using Waygate.Infrastructure.Ai;

namespace Waygate.App.Views;

public sealed partial class EntryEditor : UserControl
{
    private readonly GameContext game;
    private readonly Draft<CatalogEntry> draft;
    private readonly HashSet<string> open = [];
    private readonly Action close;

    public EntryEditor(GameContext game, CatalogEntry entry, string? textId, Action close)
    {
        this.game = game;
        this.close = close;
        if (textId is not null)
        {
            this.open.Add(textId);
        }

        this.draft = new Draft<CatalogEntry>(game, entry, e => new PutDocument(e, $"Edit {e.Name}"));
        foreach (var snippet in entry.Snippets.Where(s => s.Text.Length == 0))
        {
            this.open.Add(snippet.Id);
        }

        this.Content = new Live(game, () => LiveKey.Of(this.draft.Sync()), this.Render);
    }

    private string Id => this.draft.Value.Id;

    private ScrollViewer Render()
    {
        var entry = this.draft.Value;
        var main = Ui.Column(16, this.Head(entry), this.Pictures(entry), this.Texts(entry), this.Relations(entry), this.Belongings(entry), this.Stats(entry));
        main.MaxWidth = 860;
        return Ui.Scroll(main, 24);
    }

    private Border Head(CatalogEntry entry)
    {
        var name = Ui.Input(entry.Name, t => this.draft.Edit(e => e with { Name = t }), Tr("Name"), header: Tr("Name"));
        name.FontSize = 20;
        var places = this.game.State.All<CatalogEntry>().Where(e => e.Id != entry.Id && e.Kind is EntryKind.Location or EntryKind.Faction or EntryKind.Quest or EntryKind.Session).OrderBy(e => e.Name, Words.Order).ToList();
        CatalogEntry?[] parents = [null, .. places];
        var kinds = EntryKind.BuiltIn.Contains(entry.Kind) ? EntryKind.BuiltIn : [.. EntryKind.BuiltIn, entry.Kind];
        return Ui.Card(Ui.Column(12,
            Ui.Columns("*,Auto", 12, name, Ui.Row(4, Ui.Primary(Tr("Done"), this.CloseAsync, Glyph.Check), this.LockFor(Unlock.Name, Tr("The name")), Ui.IconButton(Glyph.Delete, Tr("Remove"), this.RemoveAsync)).Align(HorizontalAlignment.Right, VerticalAlignment.Bottom)),
            Ui.Flow(12,
                Ui.Choice(kinds, entry.Kind, Tr, k => this.draft.Edit(e => e with { Kind = k }), Tr("Kind")),
                Ui.Choice(parents, places.Find(p => p.Id == entry.ParentId), p => p?.Name ?? Tr("Nowhere"), p => this.draft.Edit(e => e with { ParentId = p?.Id }), Tr("Part of")),
                Ui.Input(entry.Alias, t => this.draft.Edit(e => e with { Alias = t }), Tr("The hooded stranger"), header: Tr("Name until unlocked")).At(width: 220),
                Ui.Input(string.Join(", ", entry.Tags), t => this.draft.Edit(e => e with { Tags = [.. t.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)] }), Tr("smuggler, ally"), header: Tr("Tags")).At(width: 220)),
            Ui.Soft(Tr("Players see the alias as soon as they know anything about this entry, and the real name only once you unlock it."), 12)));
    }

    private UnlockButton LockFor(string partId, string what) => new(this.game, this.Id, partId, what, this.draft.FlushAsync);

    // Closing replaces this form, so it waits until the click is over.
    private async Task CloseAsync()
    {
        await this.draft.FlushAsync();
        this.DispatcherQueue.TryEnqueue(() => this.close());
    }

    private async Task RemoveAsync()
    {
        if (await Ask.ConfirmAsync(Tr($"Remove {this.draft.Value.Name}?"), Tr("Links to it disappear too. You can undo this."), Tr("Remove")))
        {
            await this.game.SendAsync(new RemoveDocument(this.Id));
        }
    }

    private Border Pictures(CatalogEntry entry)
    {
        var tiles = entry.PictureIds.Select(id => (UIElement)Ui.Column(4, new PictureView(this.game, id).At(width: 150, height: 150), Ui.Row(0,
            this.LockFor(id, Tr("This picture")),
            Ui.IconButton(Glyph.Eye, Tr("Show it to your players"), () => ShowDialog.OpenAsync(this.game, SceneKind.Picture, id, entry.Name)),
            Ui.IconButton(Glyph.Clear, Tr("Take it off this entry"), () => this.draft.Edit(e => e with { PictureIds = [.. e.PictureIds.Where(p => p != id)] }, true)))));
        return Ui.Section(Tr("Pictures"), tiles.Any() ? Ui.Flow(12, tiles) : Ui.Soft(Tr("None yet.")),
            Ui.IconButton(Glyph.Library, Tr("Choose from your pictures"), () => this.AddPictureAsync(() => PicturePicker.ChooseAsync(this.game))),
            Ui.IconButton(Glyph.Upload, Tr("Upload"), () => this.AddPictureAsync(() => PicturePicker.UploadAsync(this.game))),
            Ui.IconButton(Glyph.Bot, Tr("Paint with AI"), () => this.AddPictureAsync(async () => await PicturePicker.PaintAsync(this.game, await this.WishAsync()))));
    }

    private async Task<string> WishAsync()
    {
        var ai = this.game.Services.Settings.Ai;
        return ai is { IsChatReady: true, IsPictureReady: true } ? await new CampaignAssistant(this.game.Session, ai).DescribePictureAsync(this.draft.Value) : $"{this.draft.Value.Kind}: {this.draft.Value.Name}";
    }

    private async Task AddPictureAsync(Func<Task<string?>> pick)
    {
        if (await pick() is { } id)
        {
            this.draft.Edit(e => e with { PictureIds = [.. e.PictureIds.Where(p => p != id), id] }, true);
        }
    }

    private Border Texts(CatalogEntry entry) => Ui.Section(Tr("Story"), Ui.Column(12, entry.Snippets.Select(this.Text)),
        Ui.Button(Tr("Add a paragraph"), () =>
        {
            var snippet = new Snippet();
            this.open.Add(snippet.Id);
            this.draft.Edit(e => e with { Snippets = [.. e.Snippets, snippet] }, true);
        }, Glyph.Add));

    private Border Text(Snippet snippet)
    {
        void Change(Func<Snippet, Snippet> edit, bool rebuilds = false) => this.draft.Edit(e => e with { Snippets = [.. e.Snippets.Select(s => s.Id == snippet.Id ? edit(s) : s)] }, rebuilds);
        void Toggle()
        {
            if (!this.open.Remove(snippet.Id))
            {
                this.open.Add(snippet.Id);
            }

            this.draft.Edit(e => e, true);
        }

        var isOpen = this.open.Contains(snippet.Id);
        var tools = Ui.Row(0,
            this.LockFor(snippet.Id, snippet.Title.Length > 0 ? snippet.Title : Tr("This paragraph")),
            Ui.IconButton(isOpen ? Glyph.Check : Glyph.Edit, isOpen ? Tr("Done") : Tr("Edit"), Toggle),
            isOpen ? Ui.IconButton(Glyph.Delete, Tr("Remove"), () => this.draft.Edit(e => e with { Snippets = [.. e.Snippets.Where(s => s.Id != snippet.Id)] }, true)) : null);
        if (!isOpen)
        {
            var reading = Ui.Column(6, snippet.Title.Length > 0 ? Ui.Text(snippet.Title, 14, isBold: true) : null, snippet.Text.Length > 0 ? Ui.Rich(snippet.Text, this.game.Open) : Ui.Soft(Tr("Nothing written yet.")));
            return Ui.Card(Ui.Columns("*,Auto", 8, reading, tools.Align(HorizontalAlignment.Right, VerticalAlignment.Top)), 12, "PanelRaisedBrush");
        }

        var writing = Ui.Column(8, Ui.Input(snippet.Title, t => Change(s => s with { Title = t }), Tr("Title (optional)")), new ReferenceBox(this.game, snippet.Text, t => Change(s => s with { Text = t }), Tr("Write… type @ to link a person, place or thing"), 120));
        return Ui.Card(Ui.Columns("*,Auto", 8, writing, tools.Align(HorizontalAlignment.Right, VerticalAlignment.Top)), 12, "PanelRaisedBrush");
    }

    private Border Relations(CatalogEntry entry)
    {
        var made = entry.Relations.Select(r => (UIElement)Ui.Columns("180,*,Auto,Auto", 8,
            Ui.Input(r.Label, t => this.draft.Edit(e => e with { Relations = [.. e.Relations.Select(o => o.Id == r.Id ? o with { Label = t } : o)] }), Tr("is related to")),
            Ui.Link(this.game.NameOf(r.TargetId), () => this.game.Open(r.TargetId)),
            this.LockFor(r.Id, Tr("This connection")),
            Ui.IconButton(Glyph.Clear, Tr("Remove"), () => this.draft.Edit(e => e with { Relations = [.. e.Relations.Where(o => o.Id != r.Id)] }, true))));
        var others = this.game.State.All<CatalogEntry>().Where(e => e.Id != entry.Id).Select(e => (e.Id, e.Name)).Concat(this.game.Heroes.Select(h => (h.Id, h.Name))).OrderBy(e => e.Name, Words.Order).ToList();
        var add = Ui.Choice(others, default, o => o.Name, o => this.draft.Edit(e => e with { Relations = [.. e.Relations, new Relation { TargetId = o.Id }] }, true), placeholder: Tr("Connect with…")).At(width: 220);
        var graph = CampaignGraph.Build(this.game.State);
        var incoming = graph.Edges.Where(e => e.ToId == entry.Id).DistinctBy(e => e.FromId).Select(e => (UIElement)Ui.Link(this.game.NameOf(e.FromId), () => this.game.Open(e.FromId))).ToList();
        return Ui.Section(Tr("Connections"), Ui.Column(8, [.. made, add, incoming.Count > 0 ? Ui.Label(Tr("Mentioned by")) : null, incoming.Count > 0 ? Ui.Flow(6, incoming) : null]));
    }

    private Border? Belongings(CatalogEntry entry) => entry.Kind is EntryKind.Person or EntryKind.Creature or EntryKind.Faction or EntryKind.Location
        ? Ui.Section(Tr("Belongings"), new InventoryEditor(this.game, entry.Inventory, items => this.draft.Edit(e => e with { Inventory = items })))
        : null;

    private Border? Stats(CatalogEntry entry)
    {
        if (entry.Kind is not (EntryKind.Person or EntryKind.Creature))
        {
            return null;
        }

        var pick = Ui.Button(entry.Stats is null ? Tr("Take stats from a creature") : Tr("Take other stats"), async () =>
        {
            if (await CreaturePicker.ChooseAsync(this.game) is { } creature)
            {
                this.draft.Edit(e => e with { Stats = creature }, true);
            }
        }, Glyph.Swords);
        return entry.Stats is null
            ? Ui.Section(Tr("Fight"), Ui.Soft(Tr("Without stats this one takes no part in battles.")), pick)
            : Ui.Section(Tr("Fight"), new CreatureEditor(this.game, entry.Stats, c => this.draft.Edit(e => e with { Stats = c })), pick, Ui.IconButton(Glyph.Clear, Tr("Remove the stats"), () => this.draft.Edit(e => e with { Stats = null }, true)));
    }
}
