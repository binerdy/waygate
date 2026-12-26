using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Characters;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public sealed partial class ReviewPanel : UserControl
{
    private static readonly string[] Topics = ["Story", "Abilities", "Class and skills", "Spells", "Equipment", "Something else"];

    private readonly GameContext game;
    private readonly string id;
    private readonly List<ReviewComment> added = [];
    private int version;

    public ReviewPanel(GameContext game, string id)
    {
        this.game = game;
        this.id = id;
        this.Content = new Live(game, () => LiveKey.Of(game.State.Get<Character>(id), game.State.Get<SeenHero>(SeenHero.IdOf(id)), this.version), this.Render);
    }

    private static Border Earlier(ReviewComment comment) => Ui.Card(Ui.Column(4, Ui.Row(8, Ui.Label(Tr(comment.Topic)), Ui.Chip(comment.IsResolved ? Tr("done") : Tr("open"))), Ui.Text(comment.Text), comment.Reply.Length > 0 ? Ui.Soft(Tr($"Answer: {comment.Reply}")) : null), 10, "PanelRaisedBrush");

    private UIElement Render()
    {
        if (this.game.State.Get<Character>(this.id) is not { } hero)
        {
            return Ui.Soft(Tr("This character is gone."));
        }

        var issues = CharacterAudit.Review(this.game.SheetOf(hero));
        var topic = Topics[0];
        var text = string.Empty;
        var write = Ui.Column(8,
            Ui.Choice(Topics, topic, Tr, t => topic = t),
            Ui.Input(string.Empty, t => text = t, Tr("What should change?"), true),
            Ui.Button(Tr("Add the comment"), () => this.Add(topic, text), Glyph.Add).Align(HorizontalAlignment.Left));
        var column = Ui.Column(16,
            this.News(hero),
            Ui.Section(Tr("Check against the rules"), issues.Count == 0 ? Ui.Text(Tr("Everything fits."), brush: "SuccessBrush") : Ui.Column(6, [Ui.Soft(Tr("Only hints. You decide what is allowed at your table.")), .. issues.Select(i => Ui.Columns("*,Auto", 8, Ui.Text($"• {Read(i)}"), Ui.Link(Tr("Comment on it"), () => this.Add("Rules", Read(i)))))])),
            hero.Comments.Count > 0 ? Ui.Section(Tr("Earlier comments"), Ui.Column(8, hero.Comments.Select(Earlier))) : null,
            Ui.Section(Tr("Your comments"), Ui.Column(12, [.. this.added.Select(c => (UIElement)Ui.Columns("110,*,Auto", 8, Ui.Soft(Tr(c.Topic)), Ui.Text(c.Text), Ui.IconButton(Glyph.Clear, Tr("Remove"), () => this.Remove(c)))), write])),
            Ui.Row(10,
                Ui.Primary(Tr("Approve"), async () =>
                {
                    if ((await this.game.SendAsync(new ReviewCharacter(hero.Id, true, [.. this.added]))).IsAccepted)
                    {
                        this.Forget();
                        Toaster.Say(Tr($"{hero.Name} is ready to play."));
                    }
                }, Glyph.Check),
                Ui.Button(Tr("Send the comments back"), async () =>
                {
                    if (this.added.Count == 0)
                    {
                        Toaster.Fail(Tr("Add at least one comment, so the player knows what to change."));
                        return;
                    }

                    if ((await this.game.SendAsync(new ReviewCharacter(hero.Id, false, [.. this.added]))).IsAccepted)
                    {
                        this.Forget();
                        Toaster.Say(Tr("Sent back to the player."));
                    }
                }, Glyph.Send)));
        column.MaxWidth = 820;
        return Ui.Scroll(column, 24);
    }

    private Border? News(Character hero)
    {
        if (hero.Status != CharacterStatus.Submitted || this.game.State.Get<SeenHero>(SeenHero.IdOf(this.id)) is not { } seen)
        {
            return null;
        }

        var differences = HeroComparison.Between(seen.Hero, hero, this.game.Pack);
        return Ui.Section(Tr("New since you last looked"), differences.Count == 0 ? Ui.Soft(Tr("Nothing is different.")) : ChangePanel.List(this.game, differences));
    }

    private void Add(string topic, string text)
    {
        if (text.Trim().Length > 0)
        {
            this.added.Add(new ReviewComment { Topic = topic, Text = text.Trim() });
            this.version++;
            this.game.Refresh();
        }
    }

    private void Forget()
    {
        this.added.Clear();
        this.version++;
        this.game.Refresh();
    }

    private void Remove(ReviewComment comment)
    {
        this.added.Remove(comment);
        this.version++;
        this.game.Refresh();
    }
}
