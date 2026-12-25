using System.Globalization;
using Waygate.Core.Catalog;
using Waygate.Core.Dice;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.Core.Battles;

public sealed partial class BattleTurn(Battle battle, GameMap? map, IDiceSource dice)
{
    private const string Prone = "prone";
    private const string Grappled = "grappled";
    private const string Restrained = "restrained";

    private static readonly string[] Exposed = ["blinded", "paralyzed", "petrified", "restrained", "stunned", "unconscious"];

    private readonly List<TableSignal> animated = [];
    private readonly List<BattleLogLine> spoken = [];

    public Battle Battle { get; private set; } = battle;

    public IReadOnlyList<TableSignal> Signals => this.animated;

    public IReadOnlyList<BattleLogLine> Lines => this.spoken;

    // Lets the caller attach the skin of the player who owns the throwing combatant.
    public Func<Combatant, string> SkinOf { get; init; } = _ => DiceSkin.DefaultId;

    public bool IsForPlayer { get; init; }

    // Whoever has a player rolls their own saving throws.
    public Func<Combatant, bool> RollsOwnSaves { get; init; } = _ => false;

    public IPurse Purse { get; init; } = EndlessPurse.Instance;

    // Conditions of the rules that bring triggers of their own.
    public IReadOnlyList<RuleText> Conditions { get; init; } = [];

    private Board Board => new(this.Battle, map, this.IsForPlayer);

    // A reference instead of the bare name: every reader sees the name they know.
    public static string Called(Combatant combatant)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        return combatant.EntryId is null ? combatant.Name : ReferenceText.Write(combatant.Name, combatant.EntryId);
    }

    public static DiceExpression WithHigherLevel(ActionDefinition action, string text, int level, bool isFirst)
    {
        var expression = DiceExpression.TryParse(text, out var parsed) ? parsed : new DiceExpression([], 0);
        var extra = level - action.SpellLevel;
        if (!isFirst || extra <= 0 || !DiceExpression.TryParse(action.HigherLevelDice, out var perLevel))
        {
            return expression;
        }

        return new DiceExpression([.. expression.Terms, .. perLevel.Terms.Select(t => t with { Count = t.Count * extra })], expression.Modifier + (perLevel.Modifier * extra));
    }

    public void RollInitiative(string combatantId, int? physicalRoll = null)
    {
        var combatant = this.Require(combatantId);
        var roll = physicalRoll is { } natural
            ? new DiceRoll(DiceExpression.D20(combatant.InitiativeBonus).ToString(), [new DieResult(20, Math.Clamp(natural, 1, 20))], combatant.InitiativeBonus, Math.Clamp(natural, 1, 20) + combatant.InitiativeBonus)
            : DiceExpression.D20(combatant.InitiativeBonus).Roll(dice);
        this.Change(combatant with { Initiative = roll.Total });
        this.Throw(combatant, roll, "Initiative");
        this.Say(combatant, $"{Called(combatant)} rolls {roll.Total} for initiative.", roll);
    }

    public void Begin()
    {
        foreach (var missing in this.Battle.Combatants.Where(c => c.Initiative is null).Select(c => c.Id).ToList())
        {
            this.RollInitiative(missing);
        }

        this.Battle = this.Battle with { Status = BattleStatus.Running, Pending = [], Suspended = null };
        this.StartRound(1);
        foreach (var combatant in this.Battle.InOrder.Where(c => !c.IsDead).ToList())
        {
            this.TriggerFor(Moment.BattleStarts, combatant);
        }

        this.StartTurn(this.Battle.InOrder.First(c => !c.IsDead));
    }

    public void EndTurn()
    {
        this.LetPendingPass();
        var order = this.Battle.InOrder.Where(c => !c.IsDead || c.Id == this.Battle.CurrentId).ToList();
        if (order.All(c => c.IsDead))
        {
            return;
        }

        var index = order.FindIndex(c => c.Id == this.Battle.CurrentId);
        do
        {
            index++;
            if (index >= order.Count)
            {
                index = 0;
                this.StartRound(this.Battle.Round + 1);
            }
        }
        while (order[index].IsDead || (IsAsleep(order[index]) && !order.TrueForAll(c => c.IsDead || IsAsleep(c))));
        this.StartTurn(this.Require(order[index].Id));
    }

    public void TakeTurn(string combatantId)
    {
        this.LetPendingPass();
        this.StartTurn(this.Require(combatantId));
    }

    public void Remove(string combatantId)
    {
        if (this.Battle.Status == BattleStatus.Running && this.Battle.CurrentId == combatantId)
        {
            this.EndTurn();
        }

        this.Battle = this.Battle with
        {
            Combatants = [.. this.Battle.Combatants.Where(c => c.Id != combatantId)],
            Pending = [.. this.Battle.Pending.Where(p => p.ReactorId != combatantId && p.SourceId != combatantId)],
            CurrentId = this.Battle.CurrentId == combatantId ? null : this.Battle.CurrentId,
            Suspended = this.Battle.Suspended?.CombatantId == combatantId ? null : this.Battle.Suspended,
        };
        this.ContinueSuspendedMove();
    }

    public void StartTurn(Combatant combatant)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        foreach (var helped in this.Battle.Combatants.Where(c => c.HelpedById == combatant.Id).ToList())
        {
            this.Change(helped with { HelpedById = null });
        }

        combatant = this.Require(combatant.Id);
        this.Change(combatant with
        {
            Effects = [.. combatant.Effects.Where(e => !e.EndsNextTurn)],
            Turn = new TurnResources { FeetLeft = Battles.Board.CanMove(combatant) ? combatant.Speed : 0 },
            HasReaction = true,
            IsDodging = false,
            ArmorClassBonusUntilTurn = 0,
        });
        this.Battle = this.Battle with { CurrentId = combatant.Id };
        this.animated.Add(new TableSignal { Kind = SignalKind.TurnStarted, BattleId = this.Battle.Id, SourceId = combatant.Id, IsForDungeonMasterOnly = combatant.IsHidden });
        this.TriggerFor(Moment.TurnStarts, combatant);
    }

    public void Move(string combatantId, Cell destination)
    {
        var combatant = this.Require(combatantId);
        this.RequireQuiet();
        if (this.Battle.CurrentId != combatantId)
        {
            throw new RuleException("It is not this combatant's turn.");
        }

        if (!Battles.Board.CanMove(combatant))
        {
            throw new RuleException($"{Called(combatant)} cannot move right now.");
        }

        var path = this.Board.PathTo(combatant, destination, combatant.Turn.FeetLeft) ?? throw new RuleException("That place is out of reach.");
        this.Walk(combatantId, path, []);
    }

    public void Place(string combatantId, Cell? cell)
    {
        var combatant = this.Require(combatantId);
        this.Change(combatant with { Cell = cell });
        if (cell is { } to)
        {
            this.Signal(SignalKind.Move, combatant, combatant, path: combatant.Cell is { } from ? [from, to] : [to]);
        }
    }

    public ActionDefinition Use(string combatantId, string actionId, IReadOnlyList<string> targetIds, Cell? areaCell, int spellLevel, bool ignoresRules = false)
    {
        ArgumentNullException.ThrowIfNull(targetIds);
        var actor = this.Require(combatantId);
        this.RequireQuiet();
        var action = actor.Actions.Concat(BasicActions.Standard).FirstOrDefault(a => a.Id == actionId) ?? throw new RuleException("This action does not exist.");
        if (!ignoresRules && ActionMenu.Obstacle(this.Battle, actor, action) is { } obstacle)
        {
            throw new RuleException($"{action.Name}: {obstacle}.");
        }

        if (action.Id.StartsWith("basic-", StringComparison.Ordinal))
        {
            this.UseBasic(actor, action, targetIds, ignoresRules);
            return action;
        }

        var level = Math.Max(action.SpellLevel, spellLevel);
        var targets = this.TargetsFor(actor, action, targetIds, areaCell, ignoresRules);
        this.Spend(actor, action);
        this.ShowUse(actor, action, areaCell, level);
        if (!action.IsAttack)
        {
            this.Say(actor, action.Automation == Automation.Text ? $"{Called(actor)}: {action.Name}. The Dungeon Master decides what happens." : action.UsedBy(Called(actor)));
        }

        var cast = new Occasion { SourceId = actor.Id, TargetId = targets is [var first, ..] ? first.Id : actor.Id, ActionId = action.Id, Title = action.Name, SpellLevel = level, TargetIds = [.. targets.Select(t => t.Id)] };
        this.Cast(cast);
        return action;
    }

    public void RollDeathSave(string combatantId)
    {
        var combatant = this.Require(combatantId);
        if (!combatant.IsDown || combatant.IsDead)
        {
            throw new RuleException($"{Called(combatant)} is not dying.");
        }

        var roll = this.D20(combatant, 0);
        this.Throw(combatant, roll, "Death save");
        var changed = roll switch
        {
            { Natural: 20 } => combatant.WithHitPoints(1),
            { Natural: 1 } => combatant with { DeathSaveFailures = combatant.DeathSaveFailures + 2 },
            { Total: >= 10 } => combatant with { DeathSaveSuccesses = combatant.DeathSaveSuccesses + 1 },
            _ => combatant with { DeathSaveFailures = combatant.DeathSaveFailures + 1 },
        };
        this.Change(changed with { IsDead = changed.DeathSaveFailures >= 3 });
        this.ShowDeathSave(combatant, changed);
        this.Say(combatant, DeathSaveText(changed), roll);
    }

    public void Damage(string combatantId, int amount, string type = "", bool isCritical = false) => this.Hurt(combatantId, [(type, amount)], isCritical);

    public void Heal(string combatantId, int amount)
    {
        var target = this.Require(combatantId);
        if (target.IsDead)
        {
            throw new RuleException($"{Called(target)} is dead.");
        }

        var hitPoints = Math.Min(target.MaxHitPoints, target.HitPoints + Math.Max(0, amount));
        this.Change(target.WithHitPoints(hitPoints));
        this.Signal(SignalKind.Heal, target, target, hitPoints - target.HitPoints);
        if (target.IsDown && hitPoints > 0)
        {
            this.Signal(SignalKind.Revived, target, target);
        }

        this.Say(target, $"{Called(target)} regains {Quantity.Of(hitPoints - target.HitPoints, "hit point")}.");
    }

    // For changes that were not played out, such as an edited sheet: what differs is what happened.
    public void Replace(Combatant changed)
    {
        ArgumentNullException.ThrowIfNull(changed);
        var known = this.Require(changed.Id);
        this.Change(changed);
        var difference = changed.HitPoints - known.HitPoints;
        if (difference != 0)
        {
            this.Signal(difference < 0 ? SignalKind.Damage : SignalKind.Heal, changed, changed, Math.Abs(difference));
        }

        if (changed.TemporaryHitPoints > known.TemporaryHitPoints)
        {
            this.Signal(SignalKind.Shield, changed, changed, changed.TemporaryHitPoints - known.TemporaryHitPoints);
        }

        if (changed is { IsDead: true } && !known.IsDead)
        {
            this.Signal(SignalKind.Death, changed, changed);
        }
        else if (changed.IsDown && !known.IsDown)
        {
            this.Signal(SignalKind.Down, changed, changed);
        }
        else if (!changed.IsDown && !changed.IsDead && (known.IsDown || known.IsDead))
        {
            this.Signal(SignalKind.Revived, changed, changed);
        }

        this.ShowConditions(changed, SignalKind.Condition, changed.Conditions.Except(known.Conditions));
        this.ShowConditions(changed, SignalKind.ConditionEnded, known.Conditions.Except(changed.Conditions));
    }

    private static string DeathSaveText(Combatant combatant)
    {
        if (combatant.HitPoints > 0)
        {
            return $"{Called(combatant)} gets back up with 1 hit point!";
        }

        if (combatant.DeathSaveFailures >= 3)
        {
            return $"{Called(combatant)} dies.";
        }

        return combatant.DeathSaveSuccesses >= 3
            ? $"{Called(combatant)} is stable."
            : $"{Called(combatant)}: {Quantity.Of(combatant.DeathSaveSuccesses, "success", "successes")}, {Quantity.Of(combatant.DeathSaveFailures, "failure")}.";
    }

    private static int Resisted(Combatant target, int amount, string type)
    {
        if (type.Length > 0 && Matches(target.Immunities, type))
        {
            return 0;
        }

        var result = Math.Max(0, amount);
        if (type.Length > 0 && (Matches(target.Resistances, type) || target.Effects.Any(e => Matches(e.Resistances, type))))
        {
            result /= 2;
        }

        return type.Length > 0 && Matches(target.Vulnerabilities, type) ? result * 2 : result;
    }

    private static string DefenceText(int amount, int rolled)
    {
        if (amount > rolled)
        {
            return "Vulnerable";
        }

        return amount == 0 && rolled > 1 ? "Immune" : "Resisted";
    }

    // Entries such as "piercing from nonmagical attacks" stay the Dungeon Master's call.
    private static bool Matches(IReadOnlyList<string> types, string type) => types.Any(t => t.Equals(type, StringComparison.OrdinalIgnoreCase));

    private static bool IsAutomaticFailure(Combatant target, Ability ability) =>
        ability is Ability.Strength or Ability.Dexterity && (target.Has("paralyzed") || target.Has("stunned") || target.Has("unconscious") || target.Has("petrified"));

    private static bool IsBlow(ActionDefinition action) => action is { IsAttack: true, IsRanged: false, IsSpell: false, Cost: ActionCost.Action };

    private static bool IsAsleep(Combatant combatant) => combatant.Side != Side.Heroes && combatant.Has(Combatant.Unconscious);

    private Combatant Require(string id) => this.Battle.Find(id) ?? throw new RuleException("This combatant is not part of the battle.");

    // One hit is one blow, whatever it consists of: one failed death save and one concentration roll.
    private void Hurt(string combatantId, List<(string Type, int Amount)> parts, bool isCritical)
    {
        if (parts.Count == 0)
        {
            return;
        }

        var target = this.Require(combatantId);
        var dealt = parts.Select(p => (p.Type, Amount: Resisted(target, p.Amount, p.Type))).ToList();
        var total = dealt.Sum(d => d.Amount);
        var fromTemporary = Math.Min(target.TemporaryHitPoints, total);
        var hitPoints = Math.Max(0, target.HitPoints - (total - fromTemporary));
        var changed = target with { TemporaryHitPoints = target.TemporaryHitPoints - fromTemporary, HitPoints = hitPoints };
        if (fromTemporary > 0)
        {
            this.Signal(SignalKind.Shield, target, target, -fromTemporary);
        }

        foreach (var ((type, amount), (_, rolled)) in dealt.Zip(parts))
        {
            this.Signal(SignalKind.Damage, target, target, amount, type);
            if (rolled > 0 && amount != rolled)
            {
                this.Signal(SignalKind.Defence, target, target, text: DefenceText(amount, rolled), style: type);
            }
        }

        var list = string.Join(" and ", dealt.Where(d => d.Amount > 0).GroupBy(d => d.Type).Select(g => string.Create(CultureInfo.InvariantCulture, $"{g.Sum(d => d.Amount)} {g.Key}").TrimEnd()));
        this.Say(target, total == 0 ? $"{Called(target)} takes no damage." : $"{Called(target)} takes {list} damage.");
        if (hitPoints == 0 && total > 0)
        {
            changed = this.GoDown(changed, target.IsDown, total - fromTemporary - target.HitPoints, isCritical);
        }

        // Pain wakes up whoever a spell put to sleep.
        if (hitPoints > 0 && total > 0 && changed.Has(Combatant.Unconscious))
        {
            changed = changed.Without(Combatant.Unconscious);
            this.ShowConditions(target, SignalKind.ConditionEnded, [Combatant.Unconscious]);
            this.Say(target, $"{Called(target)} wakes up.");
        }

        this.Change(changed);
        if (hitPoints > 0 && total > 0 && changed.ConcentratesOn is not null)
        {
            this.KeepConcentration(changed, total);
        }
    }

    private void StartRound(int round)
    {
        this.Battle = this.Battle with { Round = round };
        this.animated.Add(new TableSignal { Kind = SignalKind.RoundStarted, BattleId = this.Battle.Id, Amount = round });
    }

    private void ShowUse(Combatant actor, ActionDefinition action, Cell? areaCell, int level)
    {
        if (action.IsSpell || !action.IsAttack)
        {
            this.Signal(SignalKind.Cast, actor, actor, level, action.Name, look: action);
        }

        if (action.Area is { } area && areaCell is { } cell)
        {
            this.Signal(SignalKind.Area, actor, actor, text: action.Name, path: [.. this.Board.AreaCells(area, actor, cell)], look: action);
        }
    }

    private void ShowDeathSave(Combatant before, Combatant after)
    {
        if (!after.IsDown)
        {
            this.Signal(SignalKind.Revived, before, before);
            return;
        }

        if (after.DeathSaveSuccesses > before.DeathSaveSuccesses)
        {
            this.Signal(SignalKind.DeathSaveSucceeded, before, before, after.DeathSaveSuccesses);
            if (after.IsStable)
            {
                this.Signal(SignalKind.Stable, before, before);
            }

            return;
        }

        this.Signal(SignalKind.DeathSaveFailed, before, before, Math.Min(3, after.DeathSaveFailures));
        if (after.DeathSaveFailures >= 3)
        {
            this.Signal(SignalKind.Death, before, before);
        }
    }

    private void ShowConditions(Combatant combatant, SignalKind kind, IEnumerable<string> conditions)
    {
        var list = string.Join(", ", conditions);
        if (list.Length > 0)
        {
            this.Signal(kind, combatant, combatant, text: list);
        }
    }

    // Whoever did not answer lets it pass; a hit that waited for the answer still lands.
    private void LetPendingPass()
    {
        this.Battle = this.Battle with { Suspended = null };
        while (this.Battle.Pending is [var next, ..])
        {
            this.Battle = this.Battle with { Pending = [.. this.Battle.Pending.Skip(1)] };
            this.Pass(next);
        }
    }

    private void RequireQuiet()
    {
        if (this.Battle.Pending is [var first, ..])
        {
            throw new RuleException(first.Moment == Moment.SavingThrow ? $"{Called(this.Require(first.ReactorId))} still has to roll a saving throw." : "Somebody still has to answer a reaction.");
        }
    }

    private void Change(Combatant combatant) => this.Battle = this.Battle.With(combatant);

    private bool KeepsRolls(Combatant combatant) => combatant.Side != Side.Heroes && this.Battle.HidesFoeRolls;

    private void Say(Combatant about, string text, DiceRoll? roll = null, Combatant? other = null) =>
        this.spoken.Add(new BattleLogLine(text, roll, about.IsHidden || other?.IsHidden == true || (roll is not null && this.KeepsRolls(about))));

    private void Throw(Combatant thrower, DiceRoll roll, string label, string? outcome = null, Combatant? other = null)
    {
        var isSecret = thrower.IsHidden || other?.IsHidden == true || this.KeepsRolls(thrower);
        this.animated.Add(new TableSignal
        {
            Kind = SignalKind.Throw,
            BattleId = this.Battle.Id,
            SourceId = thrower.Id,
            IsForDungeonMasterOnly = isSecret,
            Throw = new DiceThrow { Thrower = Called(thrower), CharacterId = thrower.CharacterId, Label = label, SkinId = this.SkinOf(thrower), Seed = dice.Roll(1_000_000), Roll = roll, Outcome = outcome, IsSecret = isSecret },
        });
    }

    private void Signal(SignalKind kind, Combatant source, Combatant target, int amount = 0, string text = "", IReadOnlyList<Cell>? path = null, ActionDefinition? look = null, string style = "", bool isCritical = false, bool isSecret = false) =>
        this.animated.Add(new TableSignal
        {
            Kind = kind,
            BattleId = this.Battle.Id,
            SourceId = source.Id,
            TargetId = target.Id,
            Amount = amount,
            Text = text,
            Path = path ?? [],
            Style = look is { Damage: [var first, ..] } ? first.Type : style,
            IsSpell = look?.IsSpell == true,
            IsCritical = isCritical,
            IsForDungeonMasterOnly = isSecret || source.IsHidden || target.IsHidden,
        });

    private void ContinueSuspendedMove()
    {
        if (this.Battle.Pending.Count > 0 || this.Battle.Suspended is not { } move)
        {
            return;
        }

        this.Battle = this.Battle with { Suspended = null };
        if (Battles.Board.CanMove(this.Require(move.CombatantId)))
        {
            this.Walk(move.CombatantId, move.Path, move.PassedIds);
        }
    }

    private void Spend(Combatant actor, ActionDefinition action)
    {
        var turn = actor.Turn;
        if (ActionMenu.IsFollowUp(actor, action) && action.Cost == ActionCost.Action)
        {
            this.Change(actor with { Turn = turn with { AttacksLeft = turn.AttacksLeft - 1, HasAttacked = true } });
            return;
        }

        this.Change(action.Cost switch
        {
            ActionCost.Action => actor with { Turn = turn with { HasAction = false, HasAttacked = turn.HasAttacked || ActionMenu.IsAttackAction(action), AttacksLeft = ActionMenu.IsAttackAction(action) ? actor.AttacksPerAction - 1 : 0 } },
            ActionCost.BonusAction => actor with { Turn = turn with { HasBonusAction = false } },
            ActionCost.Reaction => actor with { HasReaction = false },
            _ => actor,
        });
    }

    private List<Combatant> TargetsFor(Combatant actor, ActionDefinition action, IReadOnlyList<string> targetIds, Cell? areaCell, bool ignoresRules)
    {
        if (action.Area is { } area && areaCell is { } cell)
        {
            var isFromSelf = area.Shape is AreaShape.Cone or AreaShape.Line || action.IsSelfOnly;
            if (!ignoresRules && !isFromSelf && actor.Cell is { } at && this.Board.DistanceFeet(at, actor.Size, cell, 1) > action.RangeFeet)
            {
                throw new RuleException("That point is out of range.");
            }

            var covered = this.Board.AreaCells(area, actor, cell);
            return [.. this.Board.InArea(covered).Where(c => !isFromSelf || c.Id != actor.Id)];
        }

        if (this.IsForPlayer && action.Area is not null && actor.Cell is not null)
        {
            throw new RuleException($"{action.Name}: choose a place on the map.");
        }

        if (action.IsSelfOnly && action.Area is null)
        {
            return [actor];
        }

        var targets = targetIds.Distinct().Select(this.Require).ToList();
        if (ignoresRules)
        {
            return targets;
        }

        if (this.IsForPlayer && targets.Find(t => t.IsDead) is { } dead)
        {
            throw new RuleException($"{Called(dead)} is dead.");
        }

        var limit = action.Area is null ? Math.Max(1, action.MaxTargets) : int.MaxValue;
        if (targets.Count > limit)
        {
            throw new RuleException(string.Create(CultureInfo.InvariantCulture, $"{action.Name} can have {limit} target(s)."));
        }

        if (targets.Count == 0 && !ActionMenu.IsHelpful(action))
        {
            throw new RuleException("Choose a target first.");
        }

        var tooFar = targets.Find(t => this.Board.DistanceFeet(actor, t) > (action.LongRangeFeet ?? action.RangeFeet));
        return tooFar is null ? targets : throw new RuleException($"{Called(tooFar)} is out of reach.");
    }

    private void Affect(Combatant actor, ActionDefinition action, List<Combatant> targets, int spellLevel)
    {
        if (action.Healing is { } healing)
        {
            var roll = WithHigherLevel(action, healing, spellLevel, true).Roll(dice);
            this.Throw(actor, roll, action.Name);
            foreach (var target in targets)
            {
                this.Heal(target.Id, roll.Total);
            }

            return;
        }

        if (action.TemporaryHitPoints is { } extra)
        {
            this.Fortify(actor, action, targets, WithHigherLevel(action, extra, spellLevel, true).Roll(dice));
        }

        foreach (var target in targets)
        {
            this.Relieve(this.Require(target.Id), action);
        }

        // Rolled even when nobody is hit: otherwise missing dice would tell apart an empty place and one where somebody hides.
        var damage = action.Damage.Select((part, i) => (part.Type, Amount: this.RollDamage(actor, action, part, spellLevel, i == 0, false))).ToList();
        foreach (var target in targets)
        {
            if (action.Save is not null)
            {
                this.AskForSave(actor, action, target, [.. damage.Select(d => new DealtDamage(d.Type, d.Amount))]);
                continue;
            }

            if (damage.Count > 0)
            {
                this.Signal(SignalKind.Strike, actor, target, text: action.Name, look: action);
                this.HurtBy(new Occasion { SourceId = actor.Id, TargetId = target.Id, ActionId = action.Id, Title = action.Name }, damage, false);
            }

            this.Afflict(target.Id, action, actor);
        }
    }

    private void Afflict(string combatantId, ActionDefinition action, Combatant source)
    {
        var target = this.Require(combatantId);
        var added = action.Conditions.Where(c => !target.Has(c) && !target.ConditionImmunities.Contains(c, StringComparer.OrdinalIgnoreCase)).ToList();
        if (added.Count == 0 || target.IsDead)
        {
            return;
        }

        this.Change(target with
        {
            Conditions = [.. target.Conditions, .. added],
            Holds = [.. target.Holds, .. added.Select(c => new Hold(c, source.Id, action.Save?.Dc ?? 10, action.NeedsConcentration))],
        });
        this.Signal(SignalKind.Condition, target, target, text: string.Join(", ", added));
        this.Say(target, $"{Called(target)} is now {string.Join(", ", added)}.");
    }

    private int RollDamage(Combatant actor, ActionDefinition action, DamagePart part, int spellLevel, bool isFirst, bool isCritical, Combatant? target = null, int weaponDice = 0)
    {
        var expression = WithHigherLevel(action, part.Dice, spellLevel, isFirst);
        if (isCritical)
        {
            expression = expression.WithDoubledDice();
        }

        if (weaponDice > 0 && isFirst && expression.Terms is [var weaponDie, ..])
        {
            expression = expression with { Terms = [.. expression.Terms, weaponDie with { Count = weaponDice }] };
        }

        return this.ThrowDamage(actor, action, part, expression, isCritical, target);
    }

    private int ThrowDamage(Combatant actor, ActionDefinition action, DamagePart part, DiceExpression expression, bool isCritical, Combatant? target)
    {
        var roll = action.RerollsLowDamage ? expression.Roll(dice).WithLowDiceRerolled(dice) : expression.Roll(dice);
        if (roll.Dice.Count > 0)
        {
            this.Throw(actor, roll, $"{action.Name}: {part.Type} damage", isCritical ? "Critical" : null, target);
        }

        return Math.Max(0, roll.Total);
    }

    private Combatant GoDown(Combatant target, bool wasDown, int excess, bool isCritical)
    {
        if (!wasDown && excess < target.MaxHitPoints && this.Automatic(Moment.WhenFalling, target, new Occasion { SourceId = target.Id, TargetId = target.Id }).Find(r => r.Change?.StaysUp == true) is { } rescue)
        {
            this.Purse.Pay(target, rescue, rescue.SpellLevel);
            this.Signal(SignalKind.Revived, target, target);
            this.Say(target, $"{Called(target)} refuses to fall and stays up with 1 hit point!");
            return this.Marked(target, rescue) with { HitPoints = 1 };
        }

        if (!wasDown)
        {
            this.Signal(SignalKind.Down, target, target);
        }

        if (target.ConcentratesOn is { } lost)
        {
            this.Signal(SignalKind.FocusLost, target, target, text: lost);
            this.LoseFocus(target.Id);
        }

        this.LetGo(target.Id);
        var known = this.Require(target.Id);
        target = target with { Effects = known.Effects, Holds = known.Holds, Conditions = known.Conditions, ArmorClass = known.ArmorClass };
        if (target.Side != Side.Heroes || target.CharacterId is null)
        {
            this.Say(target, $"{Called(target)} is defeated.");
            return target with { IsDead = true, ConcentratesOn = null };
        }

        var startsOver = !wasDown || target.IsStable;
        var failures = startsOver ? 0 : target.DeathSaveFailures;
        if (wasDown)
        {
            failures += isCritical ? 2 : 1;
        }

        var isDead = failures >= 3 || excess >= target.MaxHitPoints;
        if (isDead)
        {
            this.Signal(SignalKind.Death, target, target);
        }
        else if (failures > 0)
        {
            this.Signal(SignalKind.DeathSaveFailed, target, target, failures);
        }

        this.Say(target, isDead ? $"{Called(target)} dies." : $"{Called(target)} falls unconscious.");
        return target with
        {
            IsDead = isDead,
            DeathSaveFailures = failures,
            DeathSaveSuccesses = startsOver ? 0 : target.DeathSaveSuccesses,
            ConcentratesOn = null,
            Conditions = [.. target.Conditions.Union([Combatant.Unconscious, Prone])],
        };
    }

    private void KeepConcentration(Combatant target, int damage)
    {
        var bonus = target.Saves.TryGetValue(Ability.Constitution, out var known) ? known : target.Abilities.Modifier(Ability.Constitution);
        var roll = this.D20(target, bonus);
        var isKept = roll.Total >= Math.Max(10, damage / 2);
        this.Throw(target, roll, "Concentration", isKept ? "Kept" : "Lost");
        this.Signal(isKept ? SignalKind.Focus : SignalKind.FocusLost, target, target, text: target.ConcentratesOn ?? string.Empty);
        this.Say(target, $"{Called(target)} {(isKept ? "keeps" : "loses")} concentration on {target.ConcentratesOn}.", roll);
        if (!isKept)
        {
            this.LoseFocus(target.Id);
        }
    }

    private RollMode ModeFor(Combatant actor, ActionDefinition action, Combatant target, Occasion occasion)
    {
        var modes = this.Charged(Moment.Attacks, actor, occasion).Concat(this.Charged(Moment.Attacked, target, occasion)).Select(r => r.Change?.Mode ?? RollMode.Normal).Append(occasion.Mode).ToList();
        var distance = this.Board.DistanceFeet(actor, target);
        var isThreatened = action.IsRanged && this.Battle.Combatants.Any(c => Battles.Board.AreHostile(c, actor) && !c.IsHidden && ActionMenu.CanAct(c) && c.Cell is not null && this.Board.DistanceFeet(c, actor) <= 5);
        var isWorse = modes.Contains(RollMode.Disadvantage) || actor.Has("blinded") || target.Has(BasicActions.Hidden) || actor.Has("poisoned") || actor.Has(Prone) || actor.Has(Restrained) || actor.Has("frightened") ||
            target.IsDodging || target.Has("invisible") || isThreatened || (action.LongRangeFeet is not null && distance > action.RangeFeet) || (target.Has(Prone) && distance > 5);
        var isBetter = modes.Contains(RollMode.Advantage) || actor.Has(BasicActions.Hidden) || actor.HelpedById is not null || actor.Has("invisible") || actor.IsHidden || (target.Has(Prone) && distance <= 5) ||
            Exposed.Any(target.Has);
        return ModeOf(isBetter, isWorse);
    }
}
