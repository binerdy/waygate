using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Characters;
using Waygate.Core.Table;

namespace Waygate.App.Views;

// What a player would like to change about a hero in play, for the Dungeon Master to decide.
public sealed partial class ChangePanel : UserControl
{
    private readonly GameContext game;
    private readonly string heroId;
    private string comment = string.Empty;

    public ChangePanel(GameContext game, string heroId)
    {
        this.game = game;
        this.heroId = heroId;
        this.Content = new Live(game, () => LiveKey.Of(game.State.Get<Character>(heroId), game.State.Get<HeroChange>(HeroChange.IdOf(heroId))), this.Render);
    }

    public static StackPanel List(GameContext game, IReadOnlyList<HeroDifference> differences, bool isNarrow = false) =>
        Ui.Column(10, differences.Select(d => isNarrow ? Ui.Column(2, Ui.Soft(Tr(d.Field), 12), Show(game, d)) : (UIElement)Ui.Columns("170,*", 12, Ui.Soft(Tr(d.Field)), Show(game, d))));

    private static UIElement Show(GameContext game, HeroDifference difference)
    {
        if (difference.Field == "Portrait")
        {
            return Ui.Row(12, new PictureView(game, difference.Before.Length > 0 ? difference.Before : null).At(width: 72, height: 84), Ui.Text("→"), new PictureView(game, difference.After.Length > 0 ? difference.After : null).At(width: 72, height: 84));
        }

        if (difference.IsList)
        {
            return Ui.Column(2, [
                .. difference.Added.Select(a => Ui.Text($"+ {Tr(a)}", brush: "SuccessBrush")),
                .. difference.Removed.Select(r => Ui.Text($"− {Tr(r)}", brush: "DangerBrush")),
            ]);
        }

        var before = difference.Before.Length > 0 ? difference.Before : Tr("nothing");
        var after = difference.After.Length > 0 ? difference.After : Tr("nothing");
        return before.Length + after.Length < 60
            ? Ui.Text($"{before} → {after}")
            : Ui.Column(6, Ui.Label(Tr("Before")), Prose.Folded(before, 13), Ui.Label(Tr("After")), Prose.Folded(after, 14));
    }

    private static Border Earlier(ReviewComment said) => Ui.Card(Ui.Column(4, Ui.Row(8, Ui.Text(said.Text), Ui.Chip(said.IsResolved ? Tr("done") : Tr("open"))), said.Reply.Length > 0 ? Ui.Soft(Tr($"Answer: {said.Reply}")) : null), 10, "PanelRaisedBrush");

    private UIElement Render()
    {
        if (this.game.State.Get<Character>(this.heroId) is not { } hero || this.game.State.Get<HeroChange>(HeroChange.IdOf(this.heroId)) is not { } change)
        {
            return Ui.Empty(Glyph.Check, Tr("Nothing to decide"), Tr("The player has not suggested any changes."));
        }

        var after = change.ApplyTo(hero);
        var differences = HeroComparison.Between(hero, after, this.game.Pack, true);
        var known = CharacterAudit.Review(this.game.SheetOf(hero));
        var issues = CharacterAudit.Review(new CharacterSheet(after, this.game.Pack)).Except(known).ToList();
        var state = change.Status switch
        {
            CharacterStatus.Submitted => Tr("The hero stays as it is until you approve."),
            CharacterStatus.ChangesRequested => Tr("You commented. Waiting for the player."),
            _ => Tr("The player is still writing. You can decide as soon as it is sent."),
        };
        var column = Ui.Column(16,
            Ui.Section(Tr("What would change"), Ui.Column(12, Ui.Soft(state), differences.Count == 0 ? Ui.Text(Tr("Nothing any more.")) : List(this.game, differences))),
            issues.Count > 0 ? Ui.Section(Tr("Check against the rules"), Ui.Column(6, [Ui.Soft(Tr("Only hints. You decide what is allowed at your table.")), .. issues.Select(i => Ui.Text($"• {Read(i)}"))])) : null,
            change.Edited.Comments.Count > 0 ? Ui.Section(Tr("Earlier comments"), Ui.Column(8, change.Edited.Comments.Select(Earlier))) : null,
            change.IsWaiting ? this.Decision(hero, change) : null);
        column.MaxWidth = 820;
        return Ui.Scroll(column, 24);
    }

    private StackPanel Decision(Character hero, HeroChange change) => Ui.Column(12,
        Ui.Input(this.comment, t => this.comment = t, Tr("A comment for the player, if something should be different"), true),
        Ui.Flow(10,
            Ui.Primary(Tr("Approve the changes"), async () =>
            {
                if (await this.DecideAsync(new ReviewHeroChange(hero.Id, change.Version, true, [])))
                {
                    Toaster.Say(Tr($"{hero.Name} is changed."));
                }
            }, Glyph.Check),
            Ui.Button(Tr("Comment and wait"), async () =>
            {
                if (this.comment.Trim().Length == 0)
                {
                    Toaster.Fail(Tr("Write a comment, so the player knows what to change."));
                    return;
                }

                if (await this.DecideAsync(new ReviewHeroChange(hero.Id, change.Version, false, [new ReviewComment { Text = this.comment.Trim() }])))
                {
                    Toaster.Say(Tr("Sent back to the player."));
                }
            }, Glyph.Send),
            Ui.Danger(Tr("Decline"), async () =>
            {
                if (await Ask.ConfirmAsync(Tr("Decline these changes?"), Tr("They are thrown away. The hero stays as it is."), Tr("Decline")))
                {
                    await this.DecideAsync(new DropHeroChange(hero.Id));
                }
            })));

    private async Task<bool> DecideAsync(Command command)
    {
        var isDone = (await this.game.SendAsync(command)).IsAccepted;
        if (isDone)
        {
            this.comment = string.Empty;
        }

        return isDone;
    }
}
