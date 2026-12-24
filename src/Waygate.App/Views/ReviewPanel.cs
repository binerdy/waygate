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
        this.Content = new Live(game, () => LiveKey.Of(game.State.Get<Character>(id), this.version), this.Render);
    }

    private static Border Earlier(ReviewComment comment) => Ui.Card(Ui.Column(4, Ui.Row(8, Ui.Label(comment.Topic), Ui.Chip(comment.IsResolved ? "done" : "open")), Ui.Text(comment.Text), comment.Reply.Length > 0 ? Ui.Soft($"Answer: {comment.Reply}") : null), 10, "PanelRaisedBrush");

    private UIElement Render()
    {
        if (this.game.State.Get<Character>(this.id) is not { } hero)
        {
            return Ui.Soft("This character is gone.");
        }

        var issues = CharacterAudit.Review(this.game.SheetOf(hero));
        var topic = Topics[0];
        var text = string.Empty;
        var write = Ui.Column(8,
            Ui.Choice(Topics, topic, t => t, t => topic = t),
            Ui.Input(string.Empty, t => text = t, "What should change?", true),
            Ui.Button("Add the comment", () => this.Add(topic, text), Glyph.Add).Align(HorizontalAlignment.Left));
        var column = Ui.Column(16,
            Ui.Section("Check against the rules", issues.Count == 0 ? Ui.Text("Everything fits.", brush: "SuccessBrush") : Ui.Column(6, [Ui.Soft("Only hints. You decide what is allowed at your table."), .. issues.Select(i => Ui.Columns("*,Auto", 8, Ui.Text($"• {i}"), Ui.Link("Comment on it", () => this.Add("Rules", i))))])),
            hero.Comments.Count > 0 ? Ui.Section("Earlier comments", Ui.Column(8, hero.Comments.Select(Earlier))) : null,
            Ui.Section("Your comments", Ui.Column(12, [.. this.added.Select(c => (UIElement)Ui.Columns("110,*,Auto", 8, Ui.Soft(c.Topic), Ui.Text(c.Text), Ui.IconButton(Glyph.Clear, "Remove", () => this.Remove(c)))), write])),
            Ui.Row(10,
                Ui.Primary("Approve", async () =>
                {
                    if ((await this.game.SendAsync(new ReviewCharacter(hero.Id, true, [.. this.added]))).IsAccepted)
                    {
                        this.added.Clear();
                        Toaster.Say($"{hero.Name} is ready to play.");
                    }
                }, Glyph.Check),
                Ui.Button("Send the comments back", async () =>
                {
                    if (this.added.Count == 0)
                    {
                        Toaster.Fail("Add at least one comment, so the player knows what to change.");
                        return;
                    }

                    if ((await this.game.SendAsync(new ReviewCharacter(hero.Id, false, [.. this.added]))).IsAccepted)
                    {
                        this.added.Clear();
                        Toaster.Say("Sent back to the player.");
                    }
                }, Glyph.Send)));
        column.MaxWidth = 820;
        return Ui.Scroll(column, 24);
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

    private void Remove(ReviewComment comment)
    {
        this.added.Remove(comment);
        this.version++;
        this.game.Refresh();
    }
}
