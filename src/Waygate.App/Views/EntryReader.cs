using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;

namespace Waygate.App.Views;

public sealed partial class EntryReader : UserControl
{
    private readonly GameContext game;
    private readonly string id;
    private readonly Action<string?> edit;

    public EntryReader(GameContext game, string id, Action<string?> edit)
    {
        this.game = game;
        this.id = id;
        this.edit = edit;
        this.Content = new Live(game, () => LiveKey.Of(game.State.Get<CatalogEntry>(id), NotesView.Mentioning(game, id)), this.Render);
    }

    private static Task NothingToSave() => Task.CompletedTask;

    // The button must not be replaced while its click is still running.
    private Task EditAsync(string? textId)
    {
        this.DispatcherQueue.TryEnqueue(() => this.edit(textId));
        return Task.CompletedTask;
    }

    private UIElement Render()
    {
        if (this.game.State.Get<CatalogEntry>(this.id) is not { } entry)
        {
            return new Border();
        }

        var texts = entry.Snippets.Where(s => s.Text.Length + s.Title.Length > 0).ToList();
        var column = Ui.Column(18, [
            this.Head(entry, texts.Count > 0),
            entry.PictureIds.Count > 0 ? Ui.Flow(12, entry.PictureIds.Select(p => this.Picture(entry, p))) : null,
            texts.Count == 0 ? Ui.Soft(Tr("Nothing written yet.")) : null,
            .. texts.Select(s => this.Text(entry, s)),
            this.Connections(entry),
            EntryCard.Notes(this.game, entry.Id, entry.Name),
            entry.Inventory.Count > 0 ? Ui.Column(4, Ui.Label(Tr("Belongings")), Ui.Text(string.Join(", ", entry.Inventory.Select(i => i.Quantity == 1 ? this.game.Pack.NameOf(i) : $"{i.Quantity} × {this.game.Pack.NameOf(i)}")))) : null,
            entry.Stats is null ? null : Ui.Column(4, Ui.Label(Tr("Fight")), Prose.Folded(CreaturePicker.Describe(entry.Stats), 14)),
        ]);
        column.MaxWidth = 820;
        column.HorizontalAlignment = HorizontalAlignment.Left;
        return Ui.Scroll(column, 28);
    }

    private StackPanel Head(CatalogEntry entry, bool hasTexts) => Ui.Column(12,
        Ui.Column(6,
            Ui.Display(entry.Name.Length > 0 ? entry.Name : Tr("Unnamed"), 28),
            Ui.Flow(8, [
                Ui.Chip(Tr(entry.Kind)),
                this.game.State.Get<CatalogEntry>(entry.ParentId) is { } parent ? Ui.Link(parent.Name, () => this.game.Open(parent.Id)) : null,
                entry.Alias.Length > 0 ? Ui.Soft(Tr($"Players call it \"{entry.Alias}\" until they know the name.")) : null,
                .. entry.Tags.Select(t => Ui.Soft($"#{t}")),
            ])),
        Ui.Flow(8,
            Ui.Primary(Tr("Edit"), () => this.EditAsync(null), Glyph.Edit),
            Ui.Button(Tr("Let the players know"), () => RevealDialog.OpenAsync(this.game, entry.Id), Glyph.Unlock),
            hasTexts ? Ui.Button(Tr("Tell it"), () => TellDialog.OpenAsync(this.game, entry), Glyph.Send) : null,
            new UnlockButton(this.game, entry.Id, Unlock.Name, Tr("The name"), NothingToSave, true)));

    private StackPanel Picture(CatalogEntry entry, string pictureId) => Ui.Column(4,
        PictureDialog.Opener(this.game, pictureId, entry.Name, 230),
        Ui.Row(4,
            Ui.Button(Tr("Show"), () => ShowDialog.OpenAsync(this.game, SceneKind.Picture, pictureId, entry.Name), Glyph.Eye),
            new UnlockButton(this.game, entry.Id, pictureId, Tr("This picture"), NothingToSave)));

    private Grid Text(CatalogEntry entry, Snippet snippet)
    {
        var words = Ui.Column(6, snippet.Title.Length > 0 ? Ui.Heading(snippet.Title) : null, Ui.Rich(snippet.Text, this.game.Open, 15));
        var tools = Ui.Row(0,
            new UnlockButton(this.game, entry.Id, snippet.Id, snippet.Title.Length > 0 ? snippet.Title : Tr("This paragraph"), NothingToSave),
            Ui.IconButton(Glyph.Edit, Tr("Edit"), () => this.EditAsync(snippet.Id)));
        return Ui.Columns("*,Auto", 10, words, tools.Align(HorizontalAlignment.Right, VerticalAlignment.Top));
    }

    private StackPanel? Connections(CatalogEntry entry)
    {
        var made = entry.Relations.Select(r => (UIElement)Ui.Row(6,
            Ui.Soft(r.Label.Length > 0 ? r.Label : Tr("connected with")),
            Ui.Link(this.game.NameOf(r.TargetId), () => this.game.Open(r.TargetId)),
            new UnlockButton(this.game, entry.Id, r.Id, Tr("This connection"), NothingToSave))).ToList();
        var incoming = CampaignGraph.Build(this.game.State).Edges.Where(e => e.ToId == entry.Id).Select(e => e.FromId).Distinct().Select(from => (UIElement)Ui.Link(this.game.NameOf(from), () => this.game.Open(from))).ToList();
        if (made.Count + incoming.Count == 0)
        {
            return null;
        }

        var own = made.Count == 0 ? null : Ui.Column(6, [Ui.Label(Tr("Connections")), .. made]);
        return Ui.Column(6, Ui.Line(), own, incoming.Count == 0 ? null : Ui.Column(6, Ui.Label(Tr("Mentioned by")), Ui.Flow(6, incoming)));
    }
}
