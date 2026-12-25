using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public sealed partial class NotesView : UserControl
{
    private readonly GameContext game;
    private readonly Selection selection;

    public NotesView(GameContext game, Selection selection)
    {
        this.game = game;
        this.selection = selection;
        var list = new Live(game, () => LiveKey.Of(selection.NoteId, Sorted(game).Select(n => (n.Id, n.Title, n.IsShared, n.CharacterId, n.IsByDungeonMaster, game.Marks?.IsNew(n.Id))), game.IsDungeonMaster ? game.Heroes.Select(h => h.Name) : []), this.List);
        var note = new Live(game, () => LiveKey.Of(selection.NoteId, game.State.Get<Note>(selection.NoteId) is not null), this.Note);
        this.Content = Ui.Columns("250,*", 18, list, note);
    }

    // The Dungeon Master's notes are a plan in order, those of a player a diary with the newest page on top.
    public static IReadOnlyList<Note> Sorted(GameContext game) => game.IsDungeonMaster
        ? [.. game.State.All<Note>().OrderBy(n => n.CharacterId is not null).ThenBy(n => game.NameOf(n.CharacterId), Words.Order).ThenBy(n => n.Title, Words.Order).ThenBy(n => n.Id, StringComparer.Ordinal)]
        : [.. game.State.All<Note>().OrderBy(n => !NoteCard.IsOwn(game, n)).ThenByDescending(n => n.UpdatedAt).ThenBy(n => n.Id, StringComparer.Ordinal)];

    public static IEnumerable<Note> Mentioning(GameContext game, string id) => Sorted(game).Where(n => n.Id != id && ReferenceText.TargetsIn(n.Text).Contains(id));

    public static async Task<Note?> AddAsync(GameContext game, string title, string text, string? heroId = null)
    {
        var note = new Note { CharacterId = game.IsDungeonMaster ? heroId : game.Hero?.Id, Title = title, Text = text };
        return (await game.SendAsync(new SaveNote(note))).IsAccepted ? note : null;
    }

    public static Button Line(GameContext game, Note note, bool isSelected, Action open)
    {
        var about = NoteCard.About(game, note);
        var name = game.NameOf(note.Id);
        return Ui.Pick(Ui.Columns("*,Auto", 6, Ui.Column(0, Ui.Text(name, wraps: false), about.Length > 0 ? Ui.Soft(about, 11, false) : null), game.Marks?.IsNew(note.Id) == true ? NewChip.Make() : null), isSelected, open, name);
    }

    private Grid List()
    {
        var add = Ui.Primary(Tr("New note"), () => this.AddAsync(null), Glyph.Add);
        var heroes = this.game.IsDungeonMaster ? this.game.Heroes : [];
        var forHero = heroes.Count == 0 ? null : Ui.Choice<Character>(heroes, null, h => h.Name, h => _ = this.AddAsync(h.Id), placeholder: Tr("New note for…"));
        return Ui.Rows("Auto,*", 10, Ui.Flow(8, add, forHero), Ui.Scroll(Ui.Column(2, Sorted(this.game).Select(n => Line(this.game, n, n.Id == this.selection.NoteId, () => this.Open(n.Id))))));
    }

    private async Task AddAsync(string? heroId)
    {
        if (await AddAsync(this.game, string.Empty, string.Empty, heroId) is { } note)
        {
            this.Open(note.Id);
        }
    }

    private void Open(string id)
    {
        this.selection.NoteId = id;
        this.game.Refresh();
    }

    private UIElement Note() => this.game.State.Get<Note>(this.selection.NoteId) is { } note
        ? Ui.Scroll(new NoteCard(this.game, note.Id))
        : Ui.Empty(Glyph.Notes, Tr("Your notes"), Tr("Theories, debts, names you should not forget. Type @ to link to something you know."));
}
