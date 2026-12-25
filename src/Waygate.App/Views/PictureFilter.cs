using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Catalog;

namespace Waygate.App.Views;

public sealed class PictureFilter
{
    private readonly GameContext game;
    private readonly Action changed;
    private readonly ContentControl chips = new() { IsTabStop = false, HorizontalContentAlignment = HorizontalAlignment.Stretch };
    private string query = string.Empty;
    private PictureUse? use;

    public PictureFilter(GameContext game, Action changed)
    {
        this.game = game;
        this.changed = changed;
        this.Show();
        this.Bar = Ui.Columns("220,*", 12, Ui.Input(string.Empty, t =>
        {
            this.query = t;
            changed();
        }, Tr("Search")), this.chips);
    }

    public Grid Bar { get; }

    public object Key => (this.query, this.use);

    public IReadOnlyList<Picture> Found()
    {
        var uses = new PictureUses(this.game.State);
        var search = new StorySearch(this.query);
        return
        [
            .. this.game.State.All<Picture>()
                .Where(p => (this.use is not { } wanted || uses.IsUsedAs(p.Id, wanted)) && search.Matches([p.Name, .. p.Tags, .. uses.NamesOf(p.Id)]))
                .OrderBy(p => p.Name, Words.Order),
        ];
    }

    private void Show() => this.chips.Content = Ui.Flow(4,
        this.Chip(Tr("Everything"), null),
        this.Chip(Tr("People and creatures"), PictureUse.Figure),
        this.Chip(Tr("Maps"), PictureUse.Map),
        this.Chip(Tr("Handouts"), PictureUse.Handout),
        this.Chip(Tr("Places and more"), PictureUse.Other));

    private Button Chip(string text, PictureUse? wanted) => Ui.Pick(Ui.Text(text, 13, isBold: this.use == wanted, wraps: false), this.use == wanted, () =>
    {
        this.use = wanted;
        this.Show();
        this.changed();
    }, text);
}
