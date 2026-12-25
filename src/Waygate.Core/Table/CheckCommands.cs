using System.Globalization;
using Waygate.Core.Campaigns;
using Waygate.Core.Characters;
using Waygate.Core.Checks;
using Waygate.Core.Dice;
using Waygate.Core.Rules;

namespace Waygate.Core.Table;

internal static class CheckCommands
{
    private const int MaxIdeaLength = 300;

    public static bool TryHandle(CommandContext context, Command command)
    {
        switch (command)
        {
            case CallCheck call: Call(context, call.Check); break;
            case RollCheck roll: Roll(context, roll); break;
            case TurnCheck turn: Turn(context, turn); break;
            case SuggestWay suggest: Suggest(context, suggest); break;
            case AnswerIdea answer: Judge(context, answer); break;
            case OverrideCheck change: Override(context, change); break;
            case CloseCheck close: Close(context, close.CheckId); break;
            default: return false;
        }

        return true;
    }

    private static void Call(CommandContext context, Check check)
    {
        context.RequireDungeonMaster();
        if (check.CharacterIds.Count == 0)
        {
            throw new RuleException("Choose who has to roll.");
        }

        var title = check.Title.Length > 0 ? check.Title : NameOf(context, check.Kind, new CheckWay(check.Ability, check.SkillId));
        context.Put(check with { Title = title, Results = [], Ideas = [], IsOpen = true, At = context.Now });
        context.CreatedId = check.Id;
        context.Label = $"Call {title}";
    }

    private static string NameOf(CommandContext context, CheckKind kind, CheckWay way)
    {
        if (context.Pack.FindSkill(way.SkillId) is { } skill)
        {
            return skill.Name;
        }

        return kind == CheckKind.Save ? $"{way.Ability} save" : $"{way.Ability} check";
    }

    private static void Roll(CommandContext context, RollCheck command)
    {
        var character = context.RequireOwnCharacter(command.CharacterId);
        var check = RequireOpen(context, command.CheckId, character.Id);
        if (check.ResultOf(character.Id) is not null)
        {
            throw new RuleException("You already rolled.");
        }

        var ways = check.WaysFor(character.Id);
        var way = command.Way >= 0 && command.Way < ways.Count ? ways[command.Way] : throw new RuleException("This way is not open to you.");
        RequireFairDie(context, command.PhysicalRoll);
        var helped = Prepare(context, character, check, way, command.HelpIds);
        var sheet = context.Sheet(context.Require<Character>(character.Id));
        var alwaysOn = CheckRules.AlwaysOn(sheet, check.Kind, way);
        var changes = alwaysOn.Concat(helped).Select(r => r.Change).OfType<RollChange>().ToList();
        var roll = CheckRules.Roll(CheckRules.BonusFor(sheet, check.Kind, way), check.Mode, changes, context.Dice, command.PhysicalRoll);
        var isSuccess = Reaches(roll, way);
        var result = new CheckResult(character.Id, roll, isSuccess, command.PhysicalRoll is not null)
        {
            Way = way with { TargetNumber = null },
            Helped = [.. alwaysOn.Where(r => CheckRules.Mattered(r.Change, roll)).Concat(helped).Select(r => r.Name).Distinct()],
            IsUndecided = isSuccess != true && CheckRules.SecondChances(sheet, check.Kind, way).Count > 0,
        };
        var title = command.Way == 0 ? check.Title : $"{check.Title} ({NameOf(context, check.Kind, way)})";
        Tell(context, check, character, title, result, command.PhysicalRoll is null ? string.Empty : " (physical die)");
        Settle(context, check with { Results = [.. check.Results, result] });
        context.Label = $"{character.Name} rolls {check.Title}";
    }

    private static void Turn(CommandContext context, TurnCheck command)
    {
        var character = context.RequireOwnCharacter(command.CharacterId);
        var check = RequireOpen(context, command.CheckId, character.Id);
        if (check.ResultOf(character.Id) is not { IsUndecided: true, Way: { } way } result)
        {
            throw new RuleException("This roll is settled.");
        }

        var changed = result with { IsUndecided = false };
        if (command.ActionId is { } actionId)
        {
            var rule = CheckRules.SecondChances(context.Sheet(character), check.Kind, way).FirstOrDefault(r => r.Id == actionId) ?? throw new RuleException("This does not help here.");
            Pay(context, character, rule);
            var target = check.WaysFor(character.Id).FirstOrDefault(w => w with { TargetNumber = null } == way)?.TargetNumber;
            var roll = CheckRules.Changed(result.Roll, rule.Change!, context.Dice);
            var isSuccess = rule.Change!.Succeeds ? true : Reaches(roll, way with { TargetNumber = target });
            changed = changed with
            {
                Roll = roll,
                IsSuccess = isSuccess,
                Helped = [.. result.Helped, rule.Name],
                IsUndecided = isSuccess != true && CheckRules.SecondChances(context.Sheet(context.Require<Character>(character.Id)), check.Kind, way).Count > 0,
            };
            Tell(context, check, character, $"{check.Title} ({rule.Name})", changed, string.Empty);
        }

        Settle(context, check with { Results = [.. check.Results.Select(r => r.CharacterId == character.Id ? changed : r)] });
        context.Label = $"{character.Name} decides {check.Title}";
    }

    private static void Suggest(CommandContext context, SuggestWay suggest)
    {
        var character = context.RequireOwnCharacter(suggest.CharacterId);
        var check = RequireOpen(context, suggest.CheckId, character.Id);
        if (!check.AllowsIdeas || check.ResultOf(character.Id) is not null)
        {
            throw new RuleException("Your Dungeon Master wants exactly this roll.");
        }

        var text = TableCommands.Limit(suggest.Text.Trim(), MaxIdeaLength);
        if (text.Length == 0)
        {
            throw new RuleException("Say what you want to try.");
        }

        context.Put(check with { Ideas = [.. check.Ideas.Where(i => i.CharacterId != character.Id || i.IsAccepted is not null), new CheckIdea { CharacterId = character.Id, Text = text }] });
        context.Label = $"{character.Name} has an idea";
    }

    private static void Judge(CommandContext context, AnswerIdea answer)
    {
        context.RequireDungeonMaster();
        var check = context.Require<Check>(answer.CheckId);
        var idea = check.Ideas.FirstOrDefault(i => i.Id == answer.IdeaId) ?? throw new RuleException("This no longer exists.");
        var name = context.Require<Character>(idea.CharacterId).Name;
        context.Label = "Answer an idea";
        check = check with { Ideas = [.. check.Ideas.Select(i => i.Id == idea.Id ? i with { IsAccepted = answer.IsAccepted } : i)] };
        if (!answer.IsAccepted)
        {
            context.Put(check);
            context.Log(LogKind.Check, $"{name} suggests “{idea.Text}”: not this time.", [idea.CharacterId]);
        }
        else if (answer.Way is { } chosen)
        {
            var way = chosen with { Text = idea.Text, CharacterId = idea.CharacterId };
            context.Put(check with { OtherWays = [.. check.OtherWays, way] });
            var target = (way.TargetNumber ?? check.TargetNumber)?.ToString(CultureInfo.InvariantCulture) ?? "no number";
            context.Log(LogKind.Check, $"{name} suggests “{idea.Text}”: {NameOf(context, check.Kind, way)} against {target}.", []);
        }
        else
        {
            context.Log(LogKind.Check, $"{name} suggests “{idea.Text}”: it works without a roll.", [idea.CharacterId]);
            Settle(context, check with { CharacterIds = [.. check.CharacterIds.Where(id => id != idea.CharacterId)] });
        }
    }

    private static Check RequireOpen(CommandContext context, string checkId, string characterId)
    {
        var check = context.Require<Check>(checkId);
        return check.IsOpen && check.CharacterIds.Contains(characterId) ? check : throw new RuleException("This roll is not open for you.");
    }

    private static void RequireFairDie(CommandContext context, int? natural)
    {
        if (natural is null)
        {
            return;
        }

        if (context.Find<CampaignInfo>(CampaignInfo.FixedId)?.AllowsPhysicalDice == false && !context.Actor.IsDungeonMaster)
        {
            throw new RuleException("Physical dice are not allowed in this campaign.");
        }

        if (natural is < 1 or > 20)
        {
            throw new RuleException("A d20 shows 1 to 20.");
        }
    }

    // Pays for what the player adds; what has to be cast first is laid on the hero.
    private static List<ActionDefinition> Prepare(CommandContext context, Character character, Check check, CheckWay way, IReadOnlyList<string> helpIds)
    {
        var known = CheckRules.Helps(context.Sheet(character), check.Kind, way);
        var helped = helpIds.Distinct().Select(id => known.FirstOrDefault(h => h.Id == id) ?? throw new RuleException("This does not help here.")).ToList();
        foreach (var help in helped)
        {
            Pay(context, character, help);
            if (help.Trigger is null)
            {
                var user = context.Require<Character>(character.Id);
                AdventureCommands.Lay(context, user, help, [user]);
                context.Log(LogKind.Character, help.UsedBy(user.Name), [user.Id]);
            }
        }

        return helped.FindAll(h => h.Trigger is not null);
    }

    private static void Pay(CommandContext context, Character character, ActionDefinition rule)
    {
        var level = Expenses.LevelFor(context, character.Id, rule, rule.SpellLevel);
        Expenses.Require(context, character.Id, rule, level);
        Expenses.Spend(context, character.Id, rule, level);
        if (rule.EndsEffect)
        {
            var user = context.Require<Character>(character.Id);
            context.Put(user with { Effects = [.. user.Effects.Where(e => e.Triggers.All(t => t.Id != rule.Id))] });
        }
    }

    private static bool? Reaches(DiceRoll roll, CheckWay way) => way.TargetNumber is { } target ? roll.Total >= target : null;

    private static void Tell(CommandContext context, Check check, Character character, string title, CheckResult result, string source)
    {
        var outcome = OutcomeText(result.IsSuccess);
        context.Throw(result.Roll, character.Name, title, character.Id, outcome, hidesOutcome: !check.ShowsTargetNumber);
        context.Log(LogKind.Check, string.Create(CultureInfo.InvariantCulture, $"{character.Name}: {title} {result.Roll.Total}{(outcome is null ? string.Empty : $" – {outcome}")}{source}"), [character.Id], roll: result.Roll);
    }

    private static void Settle(CommandContext context, Check check)
    {
        var isDone = check.Results.Count == check.CharacterIds.Count && check.Results.All(r => !r.IsUndecided);
        context.Put(check with { IsOpen = !isDone });
        if (isDone)
        {
            Conclude(context, check);
        }
    }

    private static string? OutcomeText(bool? isSuccess) => isSuccess switch
    {
        true => "Success",
        false => "Failure",
        _ => null,
    };

    private static void Override(CommandContext context, OverrideCheck change)
    {
        context.RequireDungeonMaster();
        var check = context.Require<Check>(change.CheckId);
        context.Put(check with { Results = [.. check.Results.Select(r => r.CharacterId == change.CharacterId ? r with { IsSuccess = change.IsSuccess, IsOverridden = true } : r)] });
        var name = context.Find<Character>(change.CharacterId)?.Name;
        var verdict = change.IsSuccess ? "success" : "failure";
        context.Log(LogKind.Check, $"{name}: {check.Title} counts as {verdict}.", [change.CharacterId]);
        context.Label = "Decide a check";
    }

    private static void Close(CommandContext context, string checkId)
    {
        context.RequireDungeonMaster();
        var check = context.Require<Check>(checkId);
        context.Put(check with { IsOpen = false });
        if (check.IsOpen)
        {
            Conclude(context, check);
        }

        context.Label = "Close a check";
    }

    // Everybody saw the dice; whether it was enough stays with those involved.
    private static void Conclude(CommandContext context, Check check)
    {
        if (check.Results.Count > 0)
        {
            var results = check.Results.Select(r => string.Create(CultureInfo.InvariantCulture, $"{context.Find<Character>(r.CharacterId)?.Name} {r.Roll.Total}"));
            context.Log(LogKind.Check, $"{check.Title}: {string.Join(", ", results)}", [], true);
        }
    }
}
