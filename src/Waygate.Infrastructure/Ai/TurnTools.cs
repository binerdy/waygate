using System.ComponentModel;
using System.Globalization;
using Microsoft.Extensions.AI;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Checks;
using Waygate.Core.Dice;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.Infrastructure.Ai;

internal sealed class TurnTools(PlayerDesk desk)
{
    public IReadOnlyList<AIFunction> Functions =>
    [
        ToolFactory.Create(this.ReadTurn, "read_my_turn", "Returns what this player's hero can do right now: rolls the Dungeon Master asked for, the running battle with positions and possible targets, a reaction that waits, and spells or features that can be used, all with their ids."),
        ToolFactory.Create(this.ProposeAction, "propose_action", "Suggests that the hero uses a spell, attack, feature or item, in a battle or outside. Nothing happens until the player accepts it."),
        ToolFactory.Create(this.ProposeMove, "propose_move", "Suggests a move in the running battle. Nothing happens until the player accepts it."),
        ToolFactory.Create(this.ProposeBattleStep, "propose_battle_step", "Suggests rolling initiative, rolling the death save or ending the turn. Nothing happens until the player accepts it."),
        ToolFactory.Create(this.ProposeReaction, "propose_reaction", "Suggests an answer to the reaction that waits for the hero. Nothing happens until the player accepts it."),
        ToolFactory.Create(this.ProposeCheck, "propose_check", "Suggests how to deal with a roll the Dungeon Master asked for: roll it, use something afterwards, keep the result, or suggest another idea to the Dungeon Master. Nothing happens until the player accepts it."),
    ];

    private static string Describe(ActionDefinition action) =>
        $"{action.Id}: {action.Name} ({string.Join(", ", new[] { action.Cost.ToString(), action.SpellLevel > 0 ? $"spell of level {action.SpellLevel}" : null, action.Area is { } area ? $"{area.Shape} of {area.Feet} ft., needs a cell" : null, action.MaxTargets > 1 ? $"up to {action.MaxTargets} targets" : null, action.IsSelfOnly ? "self only" : $"range {action.RangeFeet} ft." }.OfType<string>())})";

    private static string At(Cell? cell) => cell is { } known ? string.Create(CultureInfo.InvariantCulture, $"x {known.X}, y {known.Y}") : "not on the map";

    private static SuggestionDetail Whom(IEnumerable<string> names) => new("Targets", string.Join(", ", names));

    private static ActionDefinition Named(IEnumerable<ActionDefinition> actions, string wanted)
    {
        var known = actions.DistinctBy(a => a.Id).ToList();
        return known.Find(a => a.Id == wanted.Trim()) ?? known.Find(a => PlayerDesk.IsCalled(wanted, a.Id, a.Name))
            ?? throw PlayerDesk.No($"The hero cannot use \"{wanted}\" right now. Possible: {string.Join(", ", known.Select(a => a.Name))}.");
    }

    private static Func<CampaignState, bool> WhileItIs(Battle battle) => s =>
        s.Get<Battle>(battle.Id) is { } now && now.Status == battle.Status && now.CurrentId == battle.CurrentId && now.Round == battle.Round;

    private static IEnumerable<string> Rolls(Check check, PlayerTurn turn, RulePack pack)
    {
        yield return $"Roll wanted by the Dungeon Master: {check.Title} (id: {check.Id}){(check.Mode == RollMode.Normal ? string.Empty : $", {check.Mode}")}";
        var result = check.ResultOf(turn.Hero.Id);
        if (result is not null)
        {
            var chances = result is { IsUndecided: true, Way: { } used } ? CheckRules.SecondChances(turn.Sheet, check.Kind, used) : [];
            yield return $"- rolled {result.Roll.Total}{(chances.Count > 0 ? $"; can still be changed with: {string.Join(", ", chances.Select(c => c.Name))}" : string.Empty)}";
            yield break;
        }

        foreach (var (way, index) in check.WaysFor(turn.Hero.Id).Select((w, i) => (w, i)))
        {
            var helps = CheckRules.Helps(turn.Sheet, check.Kind, way);
            var target = way.TargetNumber is { } number ? $" against {number}" : string.Empty;
            yield return string.Create(CultureInfo.InvariantCulture, $"- way {index}: {pack.FindSkill(way.SkillId)?.Name ?? way.Ability.ToString()} {CheckRules.BonusFor(turn.Sheet, check.Kind, way):+0;-0;+0}{target} {way.Text}{(helps.Count > 0 ? $"; can help: {string.Join(", ", helps.Select(h => h.Name))}" : string.Empty)}");
        }

        if (check.AllowsIdeas)
        {
            yield return "- the player may suggest another idea to the Dungeon Master";
        }
    }

    private static IEnumerable<string> Fighting(PlayerTurn turn, Battle battle, Combatant self)
    {
        var board = new Board(battle, turn.Map, true);
        var current = battle.CurrentId == self.Id ? "this hero" : battle.Find(battle.CurrentId)?.Name ?? "somebody hidden";
        yield return $"Battle {battle.Name}, {(battle.Status == BattleStatus.Initiative ? "initiative is being rolled" : $"round {battle.Round}, turn of {current}")}.";
        yield return $"The hero stands at {At(self.Cell)}, has {self.Turn.FeetLeft} ft. left, action {(self.Turn.HasAction ? "free" : "used")}, attacks left {self.Turn.AttacksLeft}, bonus action {(self.Turn.HasBonusAction ? "free" : "used")}, reaction {(self.HasReaction ? "free" : "used")}{(self.Initiative is null ? ", initiative not rolled yet" : string.Empty)}{(self.IsDown ? $", down with {self.DeathSaveSuccesses} successes and {self.DeathSaveFailures} failures" : string.Empty)}.";
        yield return "Others:";
        foreach (var other in battle.Combatants.Where(c => c.Id != self.Id))
        {
            yield return $"- {other.Name} (id: {other.Id}, {other.Side}) at {At(other.Cell)}, {board.DistanceFeet(self, other)} ft. away, {(other.Health.Length > 0 ? other.Health : $"HP {other.HitPoints} of {other.MaxHitPoints}")}{(other.Conditions.Count > 0 ? $", {string.Join(", ", other.Conditions)}" : string.Empty)}";
        }

        if (turn.Pending is { } pending)
        {
            yield return $"A reaction waits ({pending.Moment}, because of {battle.Find(pending.SourceId)?.Name ?? "somebody"}). Answers: {string.Join(", ", pending.ActionIds)}, or none to let it pass.";
        }

        yield return "Actions:";
        foreach (var option in turn.Options)
        {
            var targets = option.TargetIds.Select(id => battle.Find(id)?.Name).OfType<string>().ToList();
            yield return $"- {Describe(option.Action)}{(option.IsAvailable ? string.Empty : $", not now: {option.Reason}")}{(targets.Count > 0 && !option.Action.IsSelfOnly ? $"; targets: {string.Join(", ", targets)}" : string.Empty)}";
        }
    }

    private PlayerTurn Turn(string? hero) => new(desk, desk.Hero(hero));

    private (Battle Battle, Combatant Self, PlayerTurn Turn) Fight(string? hero)
    {
        var turn = this.Turn(hero);
        return turn is { Battle: { } battle, Self: { } self } ? (battle, self, turn) : throw PlayerDesk.No("There is no battle with this hero right now.");
    }

    private string ReadTurn([Description("Name of the hero, only when the player has several.")] string? hero = null) => PlayerDesk.Answer(() =>
    {
        var turn = this.Turn(hero);
        var lines = new List<string> { $"{turn.Hero.Name}: HP {turn.Hero.HitPoints} of {turn.Sheet.MaxHitPoints}. {(turn.Sheet.Slots.Count > 0 ? $"Slots left: {string.Join(", ", turn.Sheet.Slots.Select(s => $"level {s.Level}: {s.Left}"))}." : string.Empty)}" };
        if (desk.State.Scene is { Kind: not SceneKind.Nothing } scene)
        {
            lines.Add($"On the table: {scene.Kind} {scene.Caption}".TrimEnd());
        }

        lines.AddRange(turn.Checks.SelectMany(c => Rolls(c, turn, desk.Session.Pack)));
        if (turn is { Battle: { } battle, Self: { } self })
        {
            lines.AddRange(Fighting(turn, battle, self));
        }
        else
        {
            lines.Add("No battle is going on for this hero. Usable now:");
            lines.AddRange(turn.Adventuring.Select(a => $"- {Describe(a)}{(ActionMenu.Exhausted(turn.Sheet, a) is { } reason ? $", not now: {reason}" : string.Empty)}").DefaultIfEmpty("- nothing"));
        }

        return string.Join('\n', lines);
    });

    private string ProposeAction(
        [Description("Id or name of the action, from read_my_turn.")] string action,
        [Description("Names or ids of those it is aimed at. Leave empty for the hero.")] IReadOnlyList<string>? targets = null,
        [Description("For areas: the column of the cell it is aimed at.")] int? x = null,
        [Description("For areas: the row of the cell it is aimed at.")] int? y = null,
        [Description("Level of the spell slot. 0 takes the lowest one that is left.")] int slotLevel = 0,
        [Description("One sentence for the player: why this is a good choice.")] string? reason = null,
        [Description("Name of the hero, only when the player has several.")] string? hero = null) => PlayerDesk.Answer(() =>
    {
        var turn = this.Turn(hero);
        if (turn is not { Battle: { } battle, Self: { } self })
        {
            return this.ProposeUse(turn, Named(turn.Adventuring, action), targets ?? [], slotLevel, reason);
        }

        var used = Named(turn.Options.Select(o => o.Action), action);
        var aimed = (targets ?? []).Select(t => battle.Combatants.FirstOrDefault(c => PlayerDesk.IsCalled(t, c.Id, c.Name)) ?? throw PlayerDesk.No($"\"{t}\" is not in this battle.")).ToList();
        if (used.IsSelfOnly && used.Area is null)
        {
            aimed = [self];
        }

        Cell? cell = used.Area is null ? null : new Cell(x ?? throw PlayerDesk.No("This needs a cell: give x and y."), y ?? throw PlayerDesk.No("This needs a cell: give x and y."));
        var command = new UseAction(battle.Id, self.Id, used.Id, [.. aimed.Select(t => t.Id)]) { AreaCell = cell, SpellLevel = turn.LevelFor(used, slotLevel) };
        return desk.Suggest(used.UsedBy(turn.Hero.Name), [command], reason, [Whom(cell is null ? aimed.Select(t => t.Name) : [At(cell)])], stillFits: WhileItIs(battle));
    });

    private string ProposeUse(PlayerTurn turn, ActionDefinition action, IReadOnlyList<string> targets, int slotLevel, string? reason)
    {
        var heroes = desk.State.All<Character>().Where(c => c.IsActive).ToList();
        var aimed = targets.Select(t => heroes.Find(h => PlayerDesk.IsCalled(t, h.Id, h.Name)) ?? throw PlayerDesk.No($"There is no hero \"{t}\". Outside a battle only heroes can be chosen.")).DefaultIfEmpty(turn.Hero).ToList();
        return desk.Suggest(action.UsedBy(turn.Hero.Name), [new UseAbility(turn.Hero.Id, action.Id, [.. aimed.Select(t => t.Id)], turn.LevelFor(action, slotLevel))], reason, [Whom(aimed.Select(t => t.Name))]);
    }

    private string ProposeMove(
        [Description("Column of the cell.")] int x,
        [Description("Row of the cell.")] int y,
        [Description("One sentence for the player: why there.")] string? reason = null,
        [Description("Name of the hero, only when the player has several.")] string? hero = null) => PlayerDesk.Answer(() =>
    {
        var (battle, self, turn) = this.Fight(hero);
        return desk.Suggest($"{turn.Hero.Name}: move", [new MoveCombatant(battle.Id, self.Id, new Cell(x, y))], reason, [new SuggestionDetail("Place", $"{At(self.Cell)} → {At(new Cell(x, y))}")], stillFits: WhileItIs(battle));
    });

    private string ProposeBattleStep(
        [Description("What to do.")] BattleStep step,
        [Description("One sentence for the player.")] string? reason = null,
        [Description("Name of the hero, only when the player has several.")] string? hero = null) => PlayerDesk.Answer(() =>
    {
        var (battle, self, turn) = this.Fight(hero);
        return step switch
        {
            BattleStep.RollInitiative => desk.Suggest($"{turn.Hero.Name}: roll initiative", [new RollInitiative(battle.Id, self.Id)], reason, stillFits: WhileItIs(battle)),
            BattleStep.RollDeathSave => desk.Suggest($"{turn.Hero.Name}: roll the death save", [new RollDeathSave(battle.Id, self.Id)], reason, stillFits: WhileItIs(battle)),
            _ => desk.Suggest($"{turn.Hero.Name}: end the turn", [new EndTurn(battle.Id)], reason, stillFits: WhileItIs(battle)),
        };
    });

    private string ProposeReaction(
        [Description("One of the answers from read_my_turn. Leave empty to let it pass.")] string? answer = null,
        [Description("Level of the spell slot. 0 takes the lowest one that is left.")] int slotLevel = 0,
        [Description("One sentence for the player.")] string? reason = null,
        [Description("Name of the hero, only when the player has several.")] string? hero = null) => PlayerDesk.Answer(() =>
    {
        var (battle, _, turn) = this.Fight(hero);
        var pending = turn.Pending ?? throw PlayerDesk.No("No reaction waits for this hero.");
        bool IsWaiting(CampaignState state) => state.Get<Battle>(battle.Id)?.Pending.Any(p => p.Id == pending.Id) == true;
        if (string.IsNullOrWhiteSpace(answer))
        {
            return desk.Suggest($"{turn.Hero.Name}: let it pass", [new AnswerReaction(battle.Id, pending.Id, null)], reason, stillFits: IsWaiting);
        }

        var choice = pending.ActionIds.FirstOrDefault(a => a.Equals(answer.Trim(), StringComparison.OrdinalIgnoreCase)) ?? throw PlayerDesk.No($"Possible answers: {string.Join(", ", pending.ActionIds)}.");
        var rule = turn.Sheet.Triggers.Concat(BasicActions.Triggered).FirstOrDefault(t => t.Id == BattleTurn.Split(choice).RuleId);
        return rule is null
            ? desk.Suggest($"{turn.Hero.Name}: react", [new AnswerReaction(battle.Id, pending.Id, choice, slotLevel)], reason, stillFits: IsWaiting)
            : desk.Suggest(rule.UsedBy(turn.Hero.Name), [new AnswerReaction(battle.Id, pending.Id, choice, turn.LevelFor(rule, slotLevel))], reason, stillFits: IsWaiting);
    });

    private string ProposeCheck(
        [Description("Roll it, use something that helps after the roll, keep the result, or suggest another idea.")] CheckStep step,
        [Description("Number of the way, from read_my_turn. 0 is what the Dungeon Master asked for.")] int way = 0,
        [Description("Names of what helps, from read_my_turn.")] IReadOnlyList<string>? helps = null,
        [Description("For SuggestIdea: what the hero tries instead, one sentence.")] string? idea = null,
        [Description("One sentence for the player.")] string? reason = null,
        [Description("Id of the check, only when several are open.")] string? check = null,
        [Description("Name of the hero, only when the player has several.")] string? hero = null) => PlayerDesk.Answer(() =>
    {
        var turn = this.Turn(hero);
        var open = turn.Checks.Where(c => check is null || c.Id == check.Trim()).ToList();
        if (open is not [var asked, ..])
        {
            throw PlayerDesk.No("The Dungeon Master is not waiting for a roll of this hero. Only they decide what is rolled.");
        }

        var known = turn.Hero;
        var result = asked.ResultOf(known.Id);
        bool IsSame(CampaignState state) => state.Get<Check>(asked.Id) is { IsOpen: true } now && now.ResultOf(known.Id)?.Roll == result?.Roll;
        switch (step)
        {
            case CheckStep.Roll:
                var ways = asked.WaysFor(known.Id);
                var offered = way >= 0 && way < ways.Count ? CheckRules.Helps(turn.Sheet, asked.Kind, ways[way]) : throw PlayerDesk.No($"There are the ways 0 to {ways.Count - 1}.");
                var added = (helps ?? []).Select(h => Named(offered, h)).ToList();
                return desk.Suggest($"{known.Name}: roll {asked.Title}", [new RollCheck(asked.Id, known.Id) { Way = way, HelpIds = [.. added.Select(a => a.Id)] }], reason, added.Count > 0 ? [new SuggestionDetail("With the help of", string.Join(", ", added.Select(a => a.Name)))] : null, stillFits: IsSame);
            case CheckStep.SuggestIdea:
                var text = PlayerDesk.Limit(idea, 300);
                return desk.Suggest($"{known.Name}: share an idea", [new SuggestWay(asked.Id, known.Id, text)], reason, [new SuggestionDetail("Idea", text)], stillFits: IsSame);
            case CheckStep.UseHelp when result is { Way: { } used }:
                var chosen = Named(CheckRules.SecondChances(turn.Sheet, asked.Kind, used), helps is [var first, ..] ? first : string.Empty);
                return desk.Suggest(chosen.UsedBy(known.Name), [new TurnCheck(asked.Id, known.Id, chosen.Id)], reason, stillFits: IsSame);
            default:
                return desk.Suggest($"{known.Name}: leave the result as it is", [new TurnCheck(asked.Id, known.Id, null)], reason, stillFits: IsSame);
        }
    });
}
