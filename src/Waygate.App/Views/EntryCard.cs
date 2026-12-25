using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;

namespace Waygate.App.Views;

// Reading view of an entry. For players it contains only what the hub sent them.
public sealed partial class EntryCard : UserControl
{
    private readonly GameContext game;
    private readonly string id;

    public EntryCard(GameContext game, string id)
    {
        this.game = game;
        this.id = id;
        this.Content = new Live(game, () => LiveKey.Of(game.State.Get<CatalogEntry>(id), game.State.Get<Character>(id), NotesView.Mentioning(game, id), WrittenFor(game, id)), this.Render);
    }

    public static StackPanel Notes(GameContext game, string id, string name)
    {
        var notes = NotesView.Mentioning(game, id).ToList();
        return Ui.Column(4, [
            notes.Count > 0 ? Ui.Label(Tr("In your notes")) : null,
            .. notes.Select(n => NotesView.Line(game, n, false, () => game.Open(n.Id))),
            game.IsDungeonMaster || game.Hero is not null
                ? Ui.Link(Tr("Write a note about it"), async () =>
                {
                    if (await NotesView.AddAsync(game, name, $"{ReferenceText.Write(name, id)}: ") is { } note)
                    {
                        game.Open(note.Id);
                    }
                }).Align(HorizontalAlignment.Left)
                : null,
        ]);
    }

    public static StackPanel Hero(GameContext game, Character hero, bool isNamed = true)
    {
        var sheet = game.SheetOf(hero);
        var player = game.State.Get<Member>(hero.MemberId)?.Name;
        var what = $"{sheet.Species?.Name} {sheet.Class?.Name}".Trim();
        return Ui.Column(12,
            hero.PortraitId is null ? null : new PictureView(game, hero.PortraitId, Stretch.Uniform).At(height: 280),
            isNamed ? Ui.Heading(hero.Name) : null,
            Ui.Row(6, what.Length > 0 ? Ui.Chip(what) : null, what.Length > 0 ? Ui.Chip(Tr($"Level {hero.Level}")) : null, player is null ? null : Ui.Soft(Tr($"played by {player}"))),
            Ui.Rich(hero.Appearance.Length > 0 ? hero.Appearance : Tr("Nothing is known about their looks yet."), game.Open, 15, hero.Appearance.Length > 0 ? "TextBrush" : "TextSoftBrush"));
    }

    private static IEnumerable<Note> WrittenFor(GameContext game, string heroId) => game.IsDungeonMaster ? NotesView.Sorted(game).Where(n => n.CharacterId == heroId) : [];

    private StackPanel OwnNotes(Character hero)
    {
        var notes = WrittenFor(this.game, hero.Id).ToList();
        return Ui.Column(4, [
            Ui.Label(Tr($"Notes of {hero.Name}")),
            notes.Count == 0 ? Ui.Soft(Tr("Nothing written yet."), 12) : null,
            .. notes.Select(n => NotesView.Line(this.game, n, false, () => this.game.Open(n.Id))),
            Ui.Link(Tr($"Add a note for {hero.Name}"), async () =>
            {
                if (await NotesView.AddAsync(this.game, string.Empty, string.Empty, hero.Id) is { } note)
                {
                    this.game.Open(note.Id);
                }
            }).Align(HorizontalAlignment.Left),
        ]);
    }

    private UIElement Render()
    {
        if (this.game.State.Get<Character>(this.id) is { } hero)
        {
            return Ui.Column(14, Hero(this.game, hero), this.game.IsDungeonMaster ? this.OwnNotes(hero) : null, Notes(this.game, hero.Id, hero.Name));
        }

        if (this.game.State.Get<CatalogEntry>(this.id) is not { } entry)
        {
            return Ui.Soft(Tr("You do not know this yet."));
        }

        var fresh = this.game.Marks?.NewTexts(entry.Id);
        this.game.Marks?.Read(entry.Id);
        var links = entry.Relations.Select(r => (UIElement)Ui.Row(6, Ui.Soft(r.Label.Length > 0 ? r.Label : Tr("connected with")), Ui.Link(this.game.NameOf(r.TargetId), () => this.game.Open(r.TargetId)))).ToList();
        return Ui.Column(14, [
            Ui.Column(4, Ui.Heading(Words.NameOf(entry)), Ui.Row(6, Ui.Chip(Tr(entry.Kind)), entry.ParentId is { } parent && this.game.NameOf(parent) is { } place ? Ui.Link(place, () => this.game.Open(parent)) : null)),
            .. entry.PictureIds.Select(p => PictureDialog.Opener(this.game, p, Words.NameOf(entry), 230)),
            .. entry.Snippets.Where(s => s.Text.Length + s.Title.Length > 0).Select(s => Ui.Column(4, Ui.Row(8, s.Title.Length > 0 ? Ui.Text(s.Title, isBold: true) : null, fresh?.Contains(s.Id) == true ? NewChip.Make() : null), Ui.Rich(s.Text, this.game.Open))),
            links.Count > 0 ? Ui.Label(Tr("Connections")) : null,
            .. links,
            Notes(this.game, entry.Id, Words.NameOf(entry)),
        ]);
    }
}
