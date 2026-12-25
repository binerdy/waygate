using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public sealed partial class NoteCard : UserControl
{
    private readonly GameContext game;
    private readonly string id;
    private Draft<Note>? draft;

    public NoteCard(GameContext game, string id)
    {
        this.game = game;
        this.id = id;
        if (game.State.Get<Note>(id) is { Text.Length: 0 } empty && IsOwn(game, empty))
        {
            this.draft = this.DraftOf(empty);
        }

        this.Content = new Live(game, () => this.draft is null ? LiveKey.Of(this.Note, this.Note is { } note && NotesView.Mentioning(game, note.Id).Any()) : LiveKey.Of(this.Note is not null), this.Render);
    }

    private Note? Note => this.game.State.Get<Note>(this.id);

    public static bool IsOwn(GameContext game, Note note) => game.IsDungeonMaster ? note.CharacterId is null : game.OwnHeroes.Any(h => h.Id == note.CharacterId);

    public static string About(GameContext game, Note note)
    {
        if (IsOwn(game, note))
        {
            return note.IsShared ? Tr("Everyone may read it") : string.Empty;
        }

        var author = note.CharacterId is null ? Tr("Dungeon Master") : game.NameOf(note.CharacterId);
        return Tr($"by {author}");
    }

    private Draft<Note> DraftOf(Note note) => new(this.game, note, n => new SaveNote(n));

    private Border Render()
    {
        if (this.Note is not { } note)
        {
            return new Border();
        }

        this.game.Marks?.Read(note.Id);
        return this.draft is null ? this.Reading(note) : this.Writing(this.draft);
    }

    private Border Reading(Note note)
    {
        var about = About(this.game, note);
        var tools = IsOwn(this.game, note)
            ? Ui.Row(4,
                Ui.Button(Tr("Edit"), () =>
                {
                    this.draft = this.DraftOf(note);
                    this.game.Refresh();
                }, Glyph.Edit),
                Ui.IconButton(Glyph.Delete, Tr("Remove"), () => this.RemoveAsync(note)))
            : null;
        var mentions = NotesView.Mentioning(this.game, note.Id).ToList();
        return Ui.Card(Ui.Column(
            14,
            Ui.Columns("*,Auto", 12, Ui.Column(2, Ui.Heading(this.game.NameOf(note.Id)), about.Length > 0 ? Ui.Soft(about, 12) : null), tools),
            note.Text.Trim().Length > 0 ? Ui.Rich(note.Text, this.game.Open, 15) : Ui.Soft(Tr("Nothing written yet.")),
            mentions.Count > 0 ? Ui.Label(Tr("Mentioned by")) : null,
            mentions.Count > 0 ? Ui.Flow(6, mentions.Select(n => Ui.Link(this.game.NameOf(n.Id), () => this.game.Open(n.Id)))) : null), 20);
    }

    private Border Writing(Draft<Note> open)
    {
        var note = open.Value;
        var title = Ui.Input(note.Title, t => open.Edit(n => n with { Title = t }), Tr("Title"));
        if (note.Title.Length == 0)
        {
            title.Loaded += (_, _) => title.Focus(FocusState.Programmatic);
        }

        return Ui.Card(Ui.Column(10,
            Ui.Columns("*,Auto,Auto", 10,
                title,
                Ui.Primary(Tr("Done"), this.FinishAsync, Glyph.Check),
                Ui.IconButton(Glyph.Delete, Tr("Remove"), () => this.RemoveAsync(note))),
            new ReferenceBox(this.game, note.Text, t => open.Edit(n => n with { Text = t }), Tr("Write… type @ to link a person, place or thing"), 320),
            Ui.Flow(16,
                Ui.Tick(Tr("Everyone may read it"), note.IsShared, on => open.Edit(n => n with { IsShared = on })),
                this.game.IsDungeonMaster ? Ui.Tick(Tr("Only for this playthrough"), note.IsOnlyThisPlaythrough, on => open.Edit(n => n with { IsOnlyThisPlaythrough = on })) : null),
            this.game.IsDungeonMaster ? null : Ui.Soft(Tr("Your Dungeon Master can read all your notes."), 12)), 20);
    }

    private async Task FinishAsync()
    {
        await this.draft!.FlushAsync();
        this.draft = null;
        this.game.Refresh();
    }

    private async Task RemoveAsync(Note note)
    {
        if (await Ask.ConfirmAsync(Tr("Remove this note?"), note.Title, Tr("Remove")))
        {
            await this.game.SendAsync(new RemoveNote(note.Id));
        }
    }
}
