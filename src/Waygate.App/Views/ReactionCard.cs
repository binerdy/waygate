using System.Globalization;
using Waygate.App.Services;
using Waygate.Core.Battles;
using Waygate.Core.Characters;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.App.Views;

// Something happened that a trigger answers: what it was, and what each answer would change.
internal sealed partial class ReactionCard : UserControl
{
    private readonly GameContext game;
    private readonly Battle battle;
    private readonly PendingReaction reaction;
    private readonly Combatant reactor;
    private readonly List<ActionDefinition> triggers;

    public ReactionCard(GameContext game, Battle battle, PendingReaction reaction)
    {
        this.game = game;
        this.battle = battle;
        this.reaction = reaction;
        this.reactor = battle.Find(reaction.ReactorId)!;
        this.triggers = [.. Foresight.Of(game, battle).TriggersOf(this.reactor)];
        this.IsTabStop = false;
        var happened = new WayNode(ReactionTexts.Happened(battle, reaction)) { State = WayState.Chosen, Detail = RollText(reaction) };
        var pass = new WayNode(Tr("Let it pass"))
        {
            Detail = reaction.ActionIds.Any(this.CostsReaction) ? Tr("You keep your reaction.") : string.Empty,
            Tapped = () => this.AnswerAsync(null, 0),
        };
        this.Content = new WayGraph([new WayColumn(Tr("This happens"), [happened]), new WayColumn(Tr("What do you do?"), [.. reaction.ActionIds.SelectMany(this.NodesFor), pass]) { Share = 1.5 }]);
    }

    private static string RollText(PendingReaction reaction) =>
        reaction.About?.Roll is { } roll ? string.Create(CultureInfo.InvariantCulture, $"{roll.Expression} → {roll.Total}") : string.Empty;

    private ActionDefinition? RuleOf(string choice) => this.triggers.Find(t => t.Id == BattleTurn.Split(choice).RuleId);

    private bool CostsReaction(string choice) => this.RuleOf(choice)?.Cost == ActionCost.Reaction;

    private IEnumerable<WayNode> NodesFor(string choice)
    {
        if (this.RuleOf(choice) is not { } rule)
        {
            return [];
        }

        var strikeId = BattleTurn.Split(choice).StrikeId;
        var strike = this.reactor.Actions.FirstOrDefault(a => a.Id == strikeId);
        return this.LevelsOf(rule).Select(level => new WayNode(Read((strike ?? rule).Name))
        {
            Source = strike is null ? SourceNames.Of(rule) : Read(rule.Name),
            Detail = ReactionTexts.Consequence(this.reaction, this.reactor, rule, strike, level),
            Badge = level > 0 ? Tr($"Slot level {level}") : string.Empty,
            Tip = Read(rule.Text),
            Tapped = () => this.AnswerAsync(choice, level),
        });
    }

    private List<int> LevelsOf(ActionDefinition rule)
    {
        if (rule.SpellLevel == 0 || this.game.State.Get<Character>(this.reactor.CharacterId) is not { } hero)
        {
            return [rule.SpellLevel];
        }

        List<int> left = [.. this.game.SheetOf(hero).Slots.Where(s => s.Level >= rule.SpellLevel && s.Left > 0).Select(s => s.Level)];
        return rule.HigherLevelDice is null ? [left.DefaultIfEmpty(rule.SpellLevel).Min()] : left;
    }

    private async Task AnswerAsync(string? choice, int level) => await this.game.SendAsync(new AnswerReaction(this.battle.Id, this.reaction.Id, choice, level));
}
