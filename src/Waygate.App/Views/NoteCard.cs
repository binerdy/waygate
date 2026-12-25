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
    private Note? before;

    public NoteCard(GameContext game, string id)
    {
        this.game = game;
        this.id = id;
        if (game.State.Get<Note>(id) is { Text.Length: 0 } empty && MayWrite(game, empty))
        {
            this.Begin(empty);
        }

        this.Content = new Live(game, () => this.draft is null ? LiveKey.Of(this.Note, this.Note is { } note && NotesView.Mentioning(game, note.Id).Any()) : LiveKey.Of(this.Note is not null), this.Render);
    }

    private Note? Note => this.game.State.Get<Note>(this.id);

    // Players may be lazy, so the Dungeon Master can write for every hero.
    public static bool MayWrite(GameContext game, Note note) => game.IsDungeonMaster || IsOwn(game, note);

    public static bool IsOwn(GameContext game, Note note) => game.IsDungeonMaster ? note.CharacterId is null : game.OwnHeroes.Any(h => h.Id == note.CharacterId);

    public static string About(GameContext game, Note note)
    {
        if (note.IsByDungeonMaster)
        {
            return game.IsDungeonMaster ? Tr($"for {game.NameOf(note.CharacterId)}, by you") : Tr("added by the Dungeon Master");
        }

        if (IsOwn(game, note))
        {
            return note.IsShared ? Tr("Everyone may read it") : string.Empty;
        }

        var author = note.CharacterId is null ? Tr("Dungeon Master") : game.NameOf(note.CharacterId);
        return Tr($"by {author}");
    }

    private static bool IsSame(Note left, Note right) => (left.Title, left.Text, left.IsShared, left.IsOnlyThisPlaythrough) == (right.Title, right.Text, right.IsShared, right.IsOnlyThisPlaythrough);

    private void Begin(Note note)
    {
        this.before = note;
        this.draft = new Draft<Note>(this.game, note, n => new SaveNote(n));
    }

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
        var tools = MayWrite(this.game, note)
            ? Ui.Row(4,
                Ui.Button(Tr("Edit"), () =>
                {
                    this.Begin(note);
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
            Ui.Columns("*,Auto,Auto,Auto", 10,
                title,
                Ui.Primary(Tr("Done"), this.FinishAsync, Glyph.Check),
                Ui.Button(Tr("Discard"), () => this.DiscardAsync(open), Glyph.Undo).Tip(Tr("Go back to what the note said before")),
                Ui.IconButton(Glyph.Delete, Tr("Remove"), () => this.RemoveAsync(note))),
            new ReferenceBox(this.game, note.Text, t => open.Edit(n => n with { Text = t }), Tr("Write… type @ to link a person, place or thing"), 320),
            Ui.Flow(16,
                Ui.Tick(Tr("Everyone may read it"), note.IsShared, on => open.Edit(n => n with { IsShared = on })),
                this.game.IsDungeonMaster && note.CharacterId is null ? Ui.Tick(Tr("Only for this playthrough"), note.IsOnlyThisPlaythrough, on => open.Edit(n => n with { IsOnlyThisPlaythrough = on })) : null),
            this.Reader(note)), 20);
    }

    private TextBlock? Reader(Note note) => note switch
    {
        _ when !this.game.IsDungeonMaster => Ui.Soft(Tr("Your Dungeon Master can read all your notes."), 12),
        { CharacterId: { } heroId } => Ui.Soft(Tr($"The player of {this.game.NameOf(heroId)} reads this. What they do not know yet stays hidden in it."), 12),
        _ => null,
    };

    private async Task DiscardAsync(Draft<Note> open)
    {
        var old = this.before!;
        if (old is { Title.Length: 0, Text.Length: 0 })
        {
            if (IsSame(old, open.Value) || await Ask.ConfirmAsync(Tr("Discard what you wrote?"), Tr("This new note goes away with it."), Tr("Discard")))
            {
                await open.FlushAsync();
                await this.game.SendAsync(new RemoveNote(old.Id));
            }

            return;
        }

        if (!IsSame(old, open.Value))
        {
            if (!await Ask.ConfirmAsync(Tr("Discard what you wrote?"), Tr("The note then says what it said before."), Tr("Discard")))
            {
                return;
            }

            open.Edit(n => n with { Title = old.Title, Text = old.Text, IsShared = old.IsShared, IsOnlyThisPlaythrough = old.IsOnlyThisPlaythrough });
        }

        await this.FinishAsync();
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
