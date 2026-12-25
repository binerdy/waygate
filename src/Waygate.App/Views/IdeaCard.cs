using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Characters;
using Waygate.Core.Checks;
using Waygate.Core.Table;

namespace Waygate.App.Views;

// A player wants to go about a challenge in their own way; the Dungeon Master decides whether it works and what it takes.
internal sealed partial class IdeaCard : UserControl
{
    private readonly GameContext game;
    private readonly Check check;
    private readonly CheckIdea idea;
    private readonly IdeaDraft draft;

    public IdeaCard(GameContext game, Check check, CheckIdea idea, IdeaDraft draft)
    {
        this.game = game;
        this.check = check;
        this.idea = idea;
        this.draft = draft;
        this.IsTabStop = false;
        this.Render();
    }

    private void Render() => this.Content = new Border
    {
        Child = Ui.Column(
            8,
            Ui.Text(Tr($"{this.game.NameOf(this.idea.CharacterId)} has an idea"), 13, "AccentBrush", true),
            Ui.Text(this.idea.Text),
            this.draft.IsApproving ? this.Terms() : this.Verdict()),
        Padding = new Thickness(10),
        CornerRadius = new CornerRadius(10),
        BorderThickness = new Thickness(1),
        BorderBrush = Ui.Brush("AccentBrush"),
    };

    private FlowPanel Verdict() => Ui.Flow(
        8,
        Ui.Primary(Tr("Approve"), () => this.Approve(true), Glyph.Check),
        Ui.Button(Tr("Not this time"), () => this.AnswerAsync(false, null)));

    private StackPanel Terms()
    {
        var ways = CheckWays.All(this.game);
        this.draft.Way ??= ways.Find(w => w.Ability == this.check.Ability && w.SkillId == this.check.SkillId) ?? ways[0];
        return Ui.Column(
            8,
            Ui.Choice(ways, this.draft.Way, this.NameOf, w => this.draft.Way = w, Tr("What do they roll?")),
            Ui.Number(this.draft.TargetNumber, n => this.draft.TargetNumber = (int?)n, Tr("Target number"), 110),
            Ui.Soft(Tr("The number goes into your log. Only you see it until you reveal it."), 11),
            Ui.Flow(
                8,
                Ui.Primary(Tr("Let them roll"), () => this.AnswerAsync(true, this.draft.Way with { TargetNumber = this.draft.TargetNumber }), Glyph.Star),
                Ui.Button(Tr("No check, it works"), () => this.AnswerAsync(true, null), Glyph.Check),
                Ui.Link(Tr("Back"), () => _ = this.Approve(false))));
    }

    private string NameOf(CheckWay way)
    {
        var name = ChallengeCard.NameOf(this.game, CheckKind.Ability, way);
        return this.game.State.Get<Character>(this.idea.CharacterId) is { } hero ? $"{name} {Ui.WithSign(CheckRules.BonusFor(this.game.SheetOf(hero), CheckKind.Ability, way))}" : name;
    }

    private Task Approve(bool isOn)
    {
        this.draft.IsApproving = isOn;
        this.draft.TargetNumber ??= this.check.TargetNumber;
        this.Render();
        return Task.CompletedTask;
    }

    private async Task AnswerAsync(bool isAccepted, CheckWay? way) => await this.game.SendAsync(new AnswerIdea(this.check.Id, this.idea.Id, isAccepted, way));
}
