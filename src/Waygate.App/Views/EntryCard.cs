using Waygate.App.Services;
using Waygate.App.Toolkit;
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
        this.Content = new Live(game, () => LiveKey.Of(game.State.Get<CatalogEntry>(id), game.State.Get<Character>(id)), this.Render);
    }

    private UIElement Render()
    {
        if (this.game.State.Get<Character>(this.id) is { } hero)
        {
            var sheet = this.game.SheetOf(hero);
            return Ui.Column(12, new PictureView(this.game, hero.PortraitId).At(height: 220), Ui.Heading(hero.Name), Ui.Soft($"{sheet.Species?.Name} {sheet.Class?.Name}".Trim()), Ui.Text(hero.Appearance));
        }

        if (this.game.State.Get<CatalogEntry>(this.id) is not { } entry)
        {
            return Ui.Soft(Tr("You do not know this yet."));
        }

        var links = entry.Relations.Select(r => (UIElement)Ui.Row(6, Ui.Soft(r.Label.Length > 0 ? r.Label : Tr("connected with")), Ui.Link(this.game.NameOf(r.TargetId), () => this.game.Open(r.TargetId)))).ToList();
        return Ui.Column(14, [
            Ui.Column(4, Ui.Heading(Words.NameOf(entry)), Ui.Row(6, Ui.Chip(Tr(entry.Kind)), entry.ParentId is { } parent && this.game.NameOf(parent) is { } place ? Ui.Link(place, () => this.game.Open(parent)) : null)),
            .. entry.PictureIds.Select(p => new PictureView(this.game, p, Stretch.Uniform).At(height: 230)),
            .. entry.Snippets.Where(s => s.Text.Length + s.Title.Length > 0).Select(s => Ui.Column(4, s.Title.Length > 0 ? Ui.Text(s.Title, isBold: true) : null, Ui.Rich(s.Text, this.game.Open))),
            links.Count > 0 ? Ui.Label(Tr("Connections")) : null,
            .. links,
        ]);
    }
}
