using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Rules;

namespace Waygate.Core.Table;

internal static class BattleCommands
{
    public static bool TryHandle(CommandContext context, Command command)
    {
        switch (command)
        {
            case StartBattle start: Start(context, start); break;
            case RollInitiative roll: Initiative(context, roll); break;
            case BeginRounds begin: Begin(context, begin.BattleId); break;
            case MoveCombatant move: Move(context, move); break;
            case UseAction use: Use(context, use); break;
            case AnswerReaction answer: Answer(context, answer); break;
            case RollDeathSave save: DeathSave(context, save); break;
            case EndTurn end: End(context, end.BattleId); break;
            case ChangeCombatant change: Change(context, change); break;
            case EndBattle end: Finish(context, end.BattleId); break;
            default: return false;
        }

        return true;
    }

    // Outside a turn, a character's sheet and its token must agree.
    public static void MirrorChanges(CommandContext context)
    {
        foreach (var change in context.Changes)
        {
            if (change is { Before: Character before, After: Character after } &&
                (before.HitPoints != after.HitPoints || before.TemporaryHitPoints != after.TemporaryHitPoints || !before.Conditions.SequenceEqual(after.Conditions)))
            {
                MirrorToBattles(context, after);
            }
        }
    }

    private static void MirrorToBattles(CommandContext context, Character character)
    {
        foreach (var battle in context.All<Battle>().Where(b => b.Status is BattleStatus.Initiative or BattleStatus.Running).ToList())
        {
            if (battle.Combatants.FirstOrDefault(c => c.CharacterId == character.Id) is { } token)
            {
                var changed = token.WithHitPoints(character.HitPoints) with { TemporaryHitPoints = character.TemporaryHitPoints, Conditions = character.Conditions };
                Play(context, battle, turn => turn.Replace(changed));
            }
        }
    }

    private static void Start(CommandContext context, StartBattle start)
    {
        context.RequireDungeonMaster();
        var prepared = context.Require<Battle>(start.BattleId);
        var heroes = context.All<Character>()
            .Where(c => start.AddsHeroes && c.IsActive && c.Status == CharacterStatus.Approved && prepared.Combatants.All(p => p.CharacterId != c.Id))
            .OrderBy(c => c.Name, StringComparer.Ordinal)
            .Select(c => CombatantFactory.From(context.Sheet(c)));
        var refreshed = prepared.Combatants.Select(c => context.Find<Character>(c.CharacterId) is { } character
            ? CombatantFactory.From(context.Sheet(character)) with { Id = c.Id, Cell = c.Cell, IsHidden = c.IsHidden }
            : c);
        var running = prepared with { Id = Ids.New(), Status = BattleStatus.Initiative, Round = 0, CurrentId = null, Pending = [], Suspended = null, Combatants = [.. refreshed, .. heroes] };
        running = PlaceHeroes(running, context.Find<GameMap>(running.MapId) ?? new GameMap());
        context.Put(running);
        context.Put(new Scene { Kind = SceneKind.Battle, TargetId = running.Id, Caption = running.Name });
        context.Log(LogKind.Battle, $"A battle begins: {running.Name}. Roll initiative!", [], true);
        context.Signal(new TableSignal { Kind = SignalKind.BattleStarted, BattleId = running.Id, Text = running.Name });
        context.CreatedId = running.Id;
        context.Label = $"Start {running.Name}";
    }

    private static Battle PlaceHeroes(Battle battle, GameMap map)
    {
        var middle = map.Grid.Rows / 2;
        var cells = Enumerable.Range(0, map.Grid.Columns)
            .SelectMany(column => Enumerable.Range(0, map.Grid.Rows).OrderBy(row => Math.Abs(row - middle)).Select(row => new Cell(column, row)))
            .Where(c => !map.Walls.Contains(c))
            .ToList();
        foreach (var hero in battle.Combatants.Where(c => c is { Side: Side.Heroes, Cell: null }).ToList())
        {
            var board = new Board(battle, map);
            var free = cells.Where(c => board.InArea([c]).Count == 0).Select(c => (Cell?)c).FirstOrDefault();
            battle = battle.With(hero with { Cell = free });
        }

        return battle;
    }

    private static void Initiative(CommandContext context, RollInitiative command)
    {
        var battle = context.Require<Battle>(command.BattleId);
        if (command.CombatantId is null)
        {
            context.RequireDungeonMaster();
            Run(context, battle, turn =>
            {
                foreach (var id in battle.Combatants.Where(c => c.Initiative is null && c.Side != Side.Heroes).Select(c => c.Id))
                {
                    turn.RollInitiative(id);
                }
            });
        }
        else
        {
            var combatant = RequireControl(context, battle, command.CombatantId);
            if (combatant.Initiative is not null && !context.Actor.IsDungeonMaster)
            {
                throw new RuleException("You already rolled initiative.");
            }

            if (command.PhysicalRoll is not null && !context.Actor.IsDungeonMaster && context.Find<CampaignInfo>(CampaignInfo.FixedId)?.AllowsPhysicalDice == false)
            {
                throw new RuleException("Physical dice are not allowed in this campaign.");
            }

            Run(context, battle, turn => turn.RollInitiative(combatant.Id, command.PhysicalRoll));
        }

        context.Label = "Roll initiative";
    }

    private static void Begin(CommandContext context, string battleId)
    {
        context.RequireDungeonMaster();
        var battle = context.Require<Battle>(battleId);
        if (battle.Combatants.All(c => c.IsDead))
        {
            throw new RuleException("Nobody is there to fight.");
        }

        Run(context, battle, turn => turn.Begin());
        context.Label = "Begin the battle";
    }

    private static void Move(CommandContext context, MoveCombatant move)
    {
        var battle = context.Require<Battle>(move.BattleId);
        RequireControl(context, battle, move.CombatantId);
        if (move.IsFree)
        {
            context.RequireDungeonMaster();
            Run(context, battle, turn => turn.Place(move.CombatantId, move.Destination));
        }
        else
        {
            Run(context, battle, turn => turn.Move(move.CombatantId, move.Destination));
        }

        context.Label = $"Move {battle.Find(move.CombatantId)?.Name}";
    }

    private static void Use(CommandContext context, UseAction use)
    {
        var battle = context.Require<Battle>(use.BattleId);
        var combatant = RequireControl(context, battle, use.CombatantId);
        var ignoresRules = use.IgnoresRules && context.Actor.IsDungeonMaster;
        var action = combatant.Actions.FirstOrDefault(a => a.Id == use.ActionId);
        var level = action is null ? 0 : LevelFor(context, combatant, action, use.SpellLevel);
        if (!context.Actor.IsDungeonMaster)
        {
            RequireFairUse(new Fog(context.Find<GameMap>(battle.MapId)).Shroud(battle), use);
        }

        if (action is not null && !ignoresRules)
        {
            RequireResources(context, combatant, action, level);
        }

        Run(context, battle, turn => turn.Use(combatant.Id, use.ActionId, use.TargetIds, use.AreaCell, level, ignoresRules));
        if (action is not null && !ignoresRules)
        {
            SpendResources(context, combatant, action, level);
        }

        context.Label = $"{combatant.Name}: {action?.Name ?? "action"}";
    }

    private static void Answer(CommandContext context, AnswerReaction answer)
    {
        var battle = context.Require<Battle>(answer.BattleId);
        var pending = battle.Pending.FirstOrDefault(p => p.Id == answer.ReactionId) ?? throw new RuleException("This reaction is no longer possible.");
        var reactor = RequireControl(context, battle, pending.ReactorId);
        var action = reactor.Actions.FirstOrDefault(a => a.Id == answer.ActionId);
        if (action is not null)
        {
            RequireResources(context, reactor, action, action.SpellLevel);
        }

        Run(context, battle, turn => turn.Answer(answer.ReactionId, answer.ActionId));
        if (action is not null)
        {
            SpendResources(context, reactor, action, action.SpellLevel);
        }

        context.Label = "React";
    }

    private static void DeathSave(CommandContext context, RollDeathSave save)
    {
        var battle = context.Require<Battle>(save.BattleId);
        var combatant = RequireControl(context, battle, save.CombatantId);
        if (!context.Actor.IsDungeonMaster)
        {
            if (battle.CurrentId != save.CombatantId)
            {
                throw new RuleException("Death saves are rolled on your own turn.");
            }

            if (combatant.IsStable)
            {
                throw new RuleException($"{combatant.Name} is stable. End the turn.");
            }

            RequireNothingPending(battle);
        }

        Run(context, battle, turn =>
        {
            turn.RollDeathSave(save.CombatantId);
            if (battle.CurrentId == save.CombatantId && turn.Battle.Find(save.CombatantId)!.IsDown)
            {
                turn.EndTurn();
            }
        });
        context.Label = "Death save";
    }

    private static void End(CommandContext context, string battleId)
    {
        var battle = context.Require<Battle>(battleId);
        if (battle.Status != BattleStatus.Running)
        {
            throw new RuleException("The battle is not running.");
        }

        if (!context.Actor.IsDungeonMaster)
        {
            RequireControl(context, battle, battle.CurrentId);
            RequireNothingPending(battle);
        }

        Run(context, battle, turn => turn.EndTurn());
        context.Label = "End turn";
    }

    private static void Change(CommandContext context, ChangeCombatant change)
    {
        context.RequireDungeonMaster();
        var battle = context.Require<Battle>(change.BattleId);
        var combatant = battle.Find(change.CombatantId) ?? throw new RuleException("This combatant is not part of the battle.");
        Run(context, battle, turn =>
        {
            if (change.HitPointChange is { } delta and not 0)
            {
                if (delta < 0)
                {
                    turn.Damage(combatant.Id, -delta);
                }
                else
                {
                    turn.Heal(combatant.Id, delta);
                }
            }

            if (change.TakesTurnNow)
            {
                turn.TakeTurn(combatant.Id);
            }
        });
        var current = context.Require<Battle>(battle.Id);
        var known = current.Find(combatant.Id)!;
        var changed = known.WithHitPoints(change.HitPoints ?? known.HitPoints);
        var edited = changed with
        {
            Name = change.Name ?? changed.Name,
            MaxHitPoints = change.MaxHitPoints ?? changed.MaxHitPoints,
            ArmorClass = change.ArmorClass ?? changed.ArmorClass,
            Initiative = change.Initiative ?? changed.Initiative,
            IsHidden = change.IsHidden ?? changed.IsHidden,
            IsDead = change.IsDead ?? (changed.IsDead && change.HitPoints is null or <= 0),
            Conditions = change.Conditions ?? changed.Conditions,
            Turn = change.RestoresTurn ? new TurnResources { FeetLeft = changed.Speed } : changed.Turn,
            HasReaction = change.RestoresTurn || changed.HasReaction,
        };
        Run(context, current, turn => turn.Replace(new Fog(context.Find<GameMap>(battle.MapId)).Shroud(edited)));
        if (change.IsHidden is not null)
        {
            context.Put(context.Require<Battle>(battle.Id).With(context.Require<Battle>(battle.Id).Find(combatant.Id)! with { IsHidden = edited.IsHidden }));
        }

        if (change.LeavesBattle)
        {
            Run(context, context.Require<Battle>(battle.Id), turn => turn.Remove(combatant.Id));
        }

        context.Label = $"Edit {combatant.Name}";
    }

    private static void Finish(CommandContext context, string battleId)
    {
        context.RequireDungeonMaster();
        var battle = context.Require<Battle>(battleId);
        var (isForEveryone, characterIds) = AudienceOf(context, battle);
        context.Put(battle with { Status = BattleStatus.Finished, Pending = [], Suspended = null, CurrentId = null });
        if (context.Find<Scene>(Scene.FixedId)?.TargetId == battleId)
        {
            context.Put(new Scene());
        }

        context.Signal(new TableSignal { Kind = SignalKind.BattleEnded, BattleId = battle.Id, Text = battle.Name, Amount = OutcomeOf(new Fog(context.Find<GameMap>(battle.MapId)).Shroud(battle)), CharacterIds = isForEveryone ? null : characterIds });
        context.Log(LogKind.Battle, $"The battle is over: {battle.Name}.", characterIds, isForEveryone);
        context.Label = $"End {battle.Name}";
    }

    // 1 won, -1 lost, 0 neither. Somebody still hiding is not counted, or the result would give them away.
    private static int OutcomeOf(Battle battle)
    {
        var seen = battle.Combatants.Where(c => !c.IsHidden).ToList();
        if (seen.Exists(c => c.Side == Side.Heroes) && seen.TrueForAll(c => c.Side != Side.Heroes || c.IsDown || c.IsDead))
        {
            return -1;
        }

        return seen.Exists(c => c.Side == Side.Foes) && seen.TrueForAll(c => c.Side != Side.Foes || c.IsDown || c.IsDead) ? 1 : 0;
    }

    private static void Run(CommandContext context, Battle battle, Action<BattleTurn> play) => Store(context, Play(context, battle, play));

    private static Battle Play(CommandContext context, Battle battle, Action<BattleTurn> play)
    {
        var map = context.Find<GameMap>(battle.MapId);
        var turn = new BattleTurn(new Fog(map).Shroud(battle), map, context.Dice) { SkinOf = c => context.SkinFor(c.CharacterId), IsForPlayer = !context.Actor.IsDungeonMaster };
        play(turn);
        var (isForEveryone, characterIds) = AudienceOf(context, battle);
        foreach (var signal in turn.Signals)
        {
            context.Signal(signal with { CharacterIds = isForEveryone ? null : characterIds });
        }

        foreach (var line in turn.Lines)
        {
            context.Log(LogKind.Battle, line.Text, line.IsSecret ? [] : characterIds, isForEveryone && !line.IsSecret, line.Roll);
        }

        var played = turn.Battle with { Combatants = [.. turn.Battle.Combatants.Select(c => battle.Find(c.Id) is { } before ? c with { IsHidden = before.IsHidden } : c)] };
        context.Put(played);
        return played;
    }

    // Whoever is shown the battle follows it; while something else is on the table, those who fight do.
    private static Audience AudienceOf(CommandContext context, Battle battle)
    {
        var heroes = battle.Combatants.Select(c => c.CharacterId).OfType<string>().ToList();
        if (context.Find<Scene>(Scene.FixedId) is not { Kind: SceneKind.Battle } scene || scene.TargetId != battle.Id)
        {
            return new Audience(false, heroes);
        }

        return scene.CharacterIds.Count == 0 ? new Audience(true, heroes) : new Audience(false, scene.CharacterIds);
    }

    private static void Store(CommandContext context, Battle battle)
    {
        context.Put(battle);
        foreach (var token in battle.Combatants.Where(c => c.CharacterId is not null))
        {
            if (context.Find<Character>(token.CharacterId) is { } character &&
                (character.HitPoints != token.HitPoints || character.TemporaryHitPoints != token.TemporaryHitPoints || !character.Conditions.SequenceEqual(token.Conditions)))
            {
                context.Put(character with { HitPoints = token.HitPoints, TemporaryHitPoints = token.TemporaryHitPoints, Conditions = token.Conditions });
            }
        }
    }

    private static Combatant RequireControl(CommandContext context, Battle battle, string? combatantId)
    {
        var combatant = battle.Find(combatantId) ?? throw new RuleException(context.Actor.IsDungeonMaster ? "Choose a combatant first." : "It is not your turn.");
        if (!context.Actor.IsDungeonMaster)
        {
            context.RequireOwnCharacter(combatant.CharacterId);
        }

        return combatant;
    }

    private static void RequireNothingPending(Battle battle)
    {
        if (battle.Pending.Count > 0)
        {
            throw new RuleException("Somebody still has to answer a reaction.");
        }
    }

    private static void RequireFairUse(Battle battle, UseAction use)
    {
        if (battle.Status != BattleStatus.Running)
        {
            throw new RuleException("The battle is not running.");
        }

        if (use.TargetIds.Any(id => battle.Find(id) is null or { IsHidden: true }))
        {
            throw new RuleException("Choose a target you can see.");
        }
    }

    private static int LevelFor(CommandContext context, Combatant combatant, ActionDefinition action, int wanted)
    {
        const int Highest = 9;
        if (action is not { IsSpell: true, SpellLevel: > 0 })
        {
            return action.SpellLevel;
        }

        var highest = context.Find<Character>(combatant.CharacterId) is { } character ? context.Sheet(character).Slots.Select(s => s.Level).DefaultIfEmpty(0).Max() : Highest;
        return Math.Clamp(wanted, action.SpellLevel, Math.Max(action.SpellLevel, Math.Min(highest, Highest)));
    }

    private static void RequireResources(CommandContext context, Combatant combatant, ActionDefinition action, int level)
    {
        if (context.Find<Character>(combatant.CharacterId) is not { } character)
        {
            return;
        }

        var sheet = context.Sheet(character);
        if (action is { IsSpell: true, SpellLevel: > 0 } && sheet.Slots.FirstOrDefault(s => s.Level == level) is not { Left: > 0 })
        {
            throw new RuleException("No spell slot of that level is left.");
        }

        if (action.ResourceId is { } id && sheet.Resources.FirstOrDefault(r => r.Id == id) is { } resource && resource.Left < action.ResourceCost)
        {
            throw new RuleException($"Not enough {resource.Name} left.");
        }
    }

    private static void SpendResources(CommandContext context, Combatant combatant, ActionDefinition action, int level)
    {
        if (context.Find<Character>(combatant.CharacterId) is not { } character)
        {
            return;
        }

        if (action is { IsSpell: true, SpellLevel: > 0 })
        {
            var used = Enumerable.Range(0, Math.Max(level, character.SlotsUsed.Count)).Select(i => (character.SlotsUsed.Count > i ? character.SlotsUsed[i] : 0) + (i == level - 1 ? 1 : 0));
            character = character with { SlotsUsed = [.. used] };
        }

        if (action.ResourceId is { } id)
        {
            character = character with { ResourcesUsed = new Dictionary<string, int>(character.ResourcesUsed) { [id] = character.ResourcesUsed.GetValueOrDefault(id) + action.ResourceCost } };
        }

        context.Put(character);
    }
}
