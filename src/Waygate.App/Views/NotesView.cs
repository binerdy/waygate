using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public sealed partial class NotesView : UserControl
{
    private readonly GameContext game;
    private string? openId;

    public NotesView(GameContext game)
    {
        this.game = game;
        var list = new Live(game, () => LiveKey.Of(this.openId, this.Notes().Select(n => (n.Id, n.Title, n.IsShared, n.CharacterId))), this.List);
        var editor = new Live(game, () => LiveKey.Of(this.openId, game.State.Get<Note>(this.openId) is not null), this.Editor);
        this.Content = Ui.Columns("250,*", 18, list, editor);
    }

    private string? OwnerId => this.game.IsDungeonMaster ? null : this.game.Hero?.Id;

    private List<Note> Notes() => [.. this.game.State.All<Note>().OrderByDescending(n => n.UpdatedAt).ThenBy(n => n.Id, StringComparer.Ordinal)];

    private bool IsOwn(Note note) => this.game.IsDungeonMaster ? note.CharacterId is null : this.game.OwnHeroes.Any(h => h.Id == note.CharacterId);

    private string About(Note note)
    {
        if (this.IsOwn(note))
        {
            return note.IsShared ? "shared" : string.Empty;
        }

        var author = note.CharacterId is null ? Tr("Dungeon Master") : this.game.NameOf(note.CharacterId);
        return Tr($"by {author}");
    }

    private Grid List()
    {
        var lines = this.Notes().Select(n =>
        {
            var about = this.About(n);
            return Ui.Pick(Ui.Column(0, Ui.Text(n.Title.Length > 0 ? n.Title : Tr("Untitled"), wraps: false), about.Length > 0 ? Ui.Soft(about, 11) : null), n.Id == this.openId, () =>
            {
                this.openId = n.Id;
                this.game.Refresh();
            }, n.Title.Length > 0 ? n.Title : Tr("Untitled"));
        });
        return Ui.Rows("Auto,*", 10, Ui.Primary(Tr("New note"), this.AddAsync, Glyph.Add), Ui.Scroll(Ui.Column(2, lines)));
    }

    private async Task AddAsync()
    {
        var note = new Note { CharacterId = this.OwnerId, Title = string.Empty };
        await this.game.SendAsync(new SaveNote(note));
        this.openId = note.Id;
        this.game.Refresh();
    }

    private UIElement Editor()
    {
        if (this.game.State.Get<Note>(this.openId) is not { } note)
        {
            return Ui.Empty(Glyph.Notes, Tr("Your notes"), Tr("Theories, debts, names you should not forget. Type @ to link to something you know."));
        }

        if (!this.IsOwn(note))
        {
            return Ui.Scroll(Ui.Section(note.Title, Ui.Rich(note.Text, this.game.Open)));
        }

        var draft = new Draft<Note>(this.game, note, n => new SaveNote(n));
        return Ui.Scroll(Ui.Column(10,
            Ui.Columns("*,Auto,Auto,Auto", 10,
                Ui.Input(note.Title, t => draft.Edit(n => n with { Title = t }), Tr("Title")),
                Ui.Tick(Tr("Everyone may read it"), note.IsShared, on => draft.Edit(n => n with { IsShared = on })),
                this.game.IsDungeonMaster ? Ui.Tick(Tr("Only for this playthrough"), note.IsOnlyThisPlaythrough, on => draft.Edit(n => n with { IsOnlyThisPlaythrough = on })) : null,
                Ui.IconButton(Glyph.Delete, Tr("Remove"), async () =>
                {
                    if (await Ask.ConfirmAsync(Tr("Remove this note?"), note.Title, Tr("Remove")))
                    {
                        await this.game.SendAsync(new RemoveNote(note.Id));
                    }
                })),
            new ReferenceBox(this.game, note.Text, t => draft.Edit(n => n with { Text = t }), Tr("Write…"), 360),
            this.game.IsDungeonMaster ? null : Ui.Soft(Tr("Your Dungeon Master can read all your notes."), 12)));
    }
}
