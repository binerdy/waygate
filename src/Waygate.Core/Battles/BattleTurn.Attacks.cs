using System.Globalization;
using Waygate.Core.Catalog;
using Waygate.Core.Dice;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.Core.Battles;

public sealed partial class BattleTurn
{
    private static bool Hits(DiceRoll roll, Combatant target) => roll.Natural == 20 || (roll.Natural != 1 && roll.Total >= target.ArmorClass + target.ArmorClassBonusUntilTurn);

    private static List<(string Type, int Amount)> Lessened(List<(string Type, int Amount)> damage, Occasion occasion)
    {
        var left = occasion.Reduced;
        var result = new List<(string Type, int Amount)>();
        foreach (var (type, amount) in damage)
        {
            var taken = Math.Min(left, amount);
            left -= taken;
            result.Add((type, occasion.IsHalved ? (amount - taken) / 2 : amount - taken));
        }

        return result;
    }

    private static bool Saves(Combatant target, SaveRequirement save, DiceRoll roll) => !IsAutomaticFailure(target, save.Ability) && roll.Total >= (save.Dc ?? 10);

    private IEnumerable<Combatant> FriendsOf(Combatant combatant) => this.Battle.Combatants.Where(c => c.Id != combatant.Id && c.Side == combatant.Side);

    private IEnumerable<Combatant> FoesOf(Combatant combatant) => this.Battle.Combatants.Where(c => Battles.Board.AreHostile(c, combatant));

    private void Cast(Occasion occasion)
    {
        var actor = this.Require(occasion.SourceId);
        var action = this.FindAction(actor, occasion.ActionId)!;
        if (occasion.IsCountered)
        {
            this.Signal(SignalKind.FocusLost, actor, actor, text: action.Name);
            this.Say(actor, $"{action.Name} by {Called(actor)} fizzles out.");
            return;
        }

        if (action is { IsSpell: true, SpellLevel: > 0 } && this.Ask(Moment.FoeCasts, occasion, this.FoesOf(actor)))
        {
            return;
        }

        if (action.NeedsConcentration)
        {
            this.LoseFocus(actor.Id);
            this.Change(this.Require(actor.Id) with { ConcentratesOn = action.Name });
            this.Signal(SignalKind.Focus, actor, actor, text: action.Name);
        }

        if (action.GrantsAction)
        {
            var again = this.Require(actor.Id);
            this.Change(again with { Turn = again.Turn with { HasAction = true, AttacksLeft = 0 } });
        }

        var targets = occasion.TargetIds.Select(this.Battle.Find).OfType<Combatant>().ToList();
        if (action.HitPointPool is not null)
        {
            this.ShareOut(actor, action, targets, occasion.SpellLevel);
        }
        else if (action.IsAttack)
        {
            this.AttackAll(actor.Id, action, targets, occasion.SpellLevel);
        }
        else
        {
            this.Affect(actor, action, targets, occasion.SpellLevel);
        }

        // An attack or a saving throw has to succeed first.
        if (action is { Save: null, IsAttack: false })
        {
            this.Lay(actor, action, targets);
        }

        if (this.Require(actor.Id) is var seen && seen.Has(BasicActions.Hidden))
        {
            this.Change(seen.Without(BasicActions.Hidden));
        }
    }

    private void Attack(Combatant actor, ActionDefinition action, string targetId, int spellLevel, string? ruleId = null) =>
        this.OpenAttack(new Occasion { SourceId = actor.Id, TargetId = targetId, ActionId = action.Id, Title = action.Name, SpellLevel = spellLevel, RuleId = ruleId });

    private void OpenAttack(Occasion occasion)
    {
        var actor = this.Require(occasion.SourceId);
        var target = this.Require(occasion.TargetId);
        if (this.Ask(Moment.AllyAttacked, occasion, this.FriendsOf(target)))
        {
            return;
        }

        var action = this.FindAction(actor, occasion.ActionId)!;
        var roll = this.D20(actor, action.AttackBonus ?? 0, this.ModeFor(actor, action, target, occasion));
        var isHit = Hits(roll, target);
        this.Change(this.Require(actor.Id) with { HelpedById = null });
        this.Throw(actor, roll, $"{action.Name} → {Called(target)}", isHit ? "Hit" : "Miss", target);
        this.Say(actor, $"{Called(actor)} attacks {Called(target)} with {action.Name}: {roll.Total}, {(isHit ? "hit" : "miss")}.", roll, target);
        this.Judge(occasion with { Roll = roll, WasSuccess = isHit });
    }

    private void Judge(Occasion occasion)
    {
        var actor = this.Require(occasion.SourceId);
        var target = this.Require(occasion.TargetId);
        var action = this.FindAction(actor, occasion.ActionId)!;
        var isHit = occasion.IsSure || Hits(occasion.Roll!, target);
        if (isHit != occasion.WasSuccess)
        {
            this.Say(target, isHit ? $"The attack hits {Called(target)} after all." : $"The attack misses {Called(target)} after all.");
            occasion = occasion with { WasSuccess = isHit };
        }

        if (!isHit)
        {
            if (!this.Ask(Moment.AttackMisses, occasion, [actor]))
            {
                this.Signal(SignalKind.Miss, actor, target, text: action.Name, look: action);
                this.Trigger(Moment.WhenMissed, occasion, target);
            }

            return;
        }

        if (!this.Ask(Moment.WhenHit, occasion, [target]) && !this.Ask(Moment.AllyHit, occasion, this.FriendsOf(target)) && !this.Ask(Moment.AttackHits, occasion, [actor]))
        {
            this.Land(occasion, actor, target, action);
        }
    }

    private bool IsCritical(Combatant actor, Combatant target, ActionDefinition action, Occasion occasion)
    {
        var isHelpless = (target.Has("paralyzed") || target.Has(Combatant.Unconscious)) && this.Board.DistanceFeet(actor, target) <= 5;
        return occasion.Roll?.Natural == 20 || isHelpless || (action.Is(AttackKind.Weapon) && occasion.Roll?.Natural >= actor.CriticalFrom);
    }

    private void Land(Occasion occasion, Combatant actor, Combatant target, ActionDefinition action)
    {
        var isCritical = this.IsCritical(actor, target, action, occasion);
        this.Signal(SignalKind.Strike, actor, target, text: action.Name, look: action, isCritical: isCritical && !this.KeepsRolls(actor));
        if (isCritical)
        {
            this.Say(actor, $"A critical hit by {Called(actor)}!", other: target);
        }

        var automatic = this.Charged(Moment.AttackHits, actor, occasion);
        var rules = automatic.Select(r => (Rule: r, Level: r.SpellLevel)).Concat(occasion.Added.Select(a => (Rule: this.TriggersOf(actor).First(r => r.Id == a.Id), Level: a.SpellLevel))).ToList();
        var weaponDice = rules.Sum(r => r.Rule.Change?.WeaponDice ?? 0);
        var damage = action.Damage.Select((part, i) => (part.Type, Amount: this.RollDamage(actor, action, part, occasion.SpellLevel, i == 0, isCritical, target, weaponDice))).ToList();
        damage.AddRange(this.ExtraDamage(actor, action, target, rules, isCritical));
        this.HurtBy(occasion, Lessened(damage, occasion), isCritical);
        this.Follow(actor, action, target.Id);
        foreach (var (rule, _) in rules)
        {
            this.Follow(actor, rule, target.Id, rule.Save is null ? [] : [.. rule.Damage.Select(d => new DealtDamage(d.Type, this.RollDamage(actor, rule, d, 0, true, false, target)))]);
            this.HoldBack(rule, target.Id);
        }
    }

    private void HoldBack(ActionDefinition rule, string targetId)
    {
        if (rule.Change?.StopsMovement == true)
        {
            var target = this.Require(targetId);
            this.Change(target with { Turn = target.Turn with { FeetLeft = 0 } });
            this.Battle = this.Battle.Suspended?.CombatantId == targetId ? this.Battle with { Suspended = null } : this.Battle;
            this.Say(target, $"{Called(target)} cannot get any further.");
        }
    }

    private void Follow(Combatant actor, ActionDefinition action, string targetId, IReadOnlyList<DealtDamage>? damage = null)
    {
        if (action.Save is not null)
        {
            this.AskForSave(actor, action, this.Require(targetId), damage ?? []);
            return;
        }

        this.Afflict(targetId, action, actor);
        this.Lay(actor, action, [this.Require(targetId)]);
    }

    private List<(string Type, int Amount)> ExtraDamage(Combatant actor, ActionDefinition action, Combatant target, List<(ActionDefinition Rule, int Level)> rules, bool isCritical)
    {
        var added = new List<(string Type, int Amount)>();
        var ownType = action.Damage is [var weapon, ..] ? weapon.Type : string.Empty;
        foreach (var (rule, level) in rules.Where(r => r.Rule.Save is null))
        {
            added.AddRange(rule.Damage.Select((part, i) => (part.Type.Length > 0 ? part.Type : ownType, this.RollDamage(actor, rule, part with { Type = part.Type.Length > 0 ? part.Type : ownType }, level, i == 0, isCritical, target))));
        }

        if (action.Is(AttackKind.Weapon))
        {
            foreach (var mark in target.Effects.Where(e => e.SourceId == actor.Id).Select(e => e.DamageFromSource).OfType<DamagePart>())
            {
                added.Add((mark.Type.Length > 0 ? mark.Type : ownType, this.RollDamage(actor, action, mark, 0, false, isCritical, target)));
            }
        }

        return added;
    }

    private void HurtBy(Occasion occasion, List<(string Type, int Amount)> parts, bool isCritical)
    {
        var before = this.Require(occasion.TargetId);
        this.Hurt(occasion.TargetId, parts, isCritical);
        var after = this.Require(occasion.TargetId);
        var actor = this.Require(occasion.SourceId);
        if (before.IsDead || before.IsDown)
        {
            return;
        }

        if (after.IsDown || after.IsDead)
        {
            this.Trigger(Moment.FoeFalls, occasion, actor);
            foreach (var friend in this.FriendsOf(after).ToList())
            {
                this.Trigger(Moment.AllyFalls, occasion, friend);
            }
        }
        else if (after.HitPoints + after.TemporaryHitPoints < before.HitPoints + before.TemporaryHitPoints)
        {
            this.Trigger(Moment.WhenDamaged, occasion, after);
        }
    }

    private void AskForSave(Combatant source, ActionDefinition action, Combatant target, IReadOnlyList<DealtDamage> damage)
    {
        var occasion = new Occasion { SourceId = source.Id, TargetId = target.Id, ActionId = action.Id, Title = action.Name, Damage = damage, Ability = action.Save!.Ability };
        if (target.CharacterId is not null && !target.IsDown && !source.IsHidden && this.RollsOwnSaves(target))
        {
            this.Await(Moment.SavingThrow, target, occasion, this.Offered(Moment.SavingThrow, target, occasion));
            return;
        }

        this.RollSave(occasion);
    }

    private void RollSave(Occasion occasion)
    {
        var source = this.Require(occasion.SourceId);
        var action = this.FindAction(source, occasion.ActionId)!;
        var target = this.Require(occasion.TargetId);
        var save = action.Save!;
        var changes = this.Charged(Moment.SavingThrow, target, occasion).Select(r => r.Change).OfType<RollChange>().ToList();
        var modes = changes.Select(c => c.Mode).Append(occasion.Mode).ToList();
        var bonus = target.Saves.TryGetValue(save.Ability, out var known) ? known : target.Abilities.Modifier(save.Ability);
        var isBetter = modes.Contains(RollMode.Advantage) || (save.Ability == Ability.Dexterity && target.IsDodging);
        var isWorse = modes.Contains(RollMode.Disadvantage) || (save.Ability == Ability.Dexterity && target.Has(Restrained));
        var roll = this.D20(target, bonus, ModeOf(isBetter, isWorse));
        roll = changes.Select(c => c.AtLeast).OfType<int>().Aggregate(roll, (r, least) => r.WithNaturalAtLeast(least));
        roll = changes.Select(c => c.Bonus).Append(occasion.Bonus).OfType<string>().Aggregate(roll, (r, added) => r.Plus(DiceExpression.Parse(added).Roll(dice)));

        var isSaved = occasion.IsSure || Saves(target, save, roll);
        this.Throw(target, roll, $"{save.Ability} save", isSaved ? "Saved" : "Failed");
        var against = source.IsHidden || this.KeepsRolls(source) ? string.Empty : string.Create(CultureInfo.InvariantCulture, $" against {save.Dc ?? 10}");
        this.Say(target, $"{Called(target)} {(isSaved ? "resists" : "fails to resist")} {action.Name} ({save.Ability} {roll.Total}{against}).", roll);
        this.JudgeSave(occasion with { Roll = roll, WasSuccess = isSaved });
    }

    private void JudgeSave(Occasion occasion)
    {
        var source = this.Require(occasion.SourceId);
        var action = this.FindAction(source, occasion.ActionId)!;
        var target = this.Require(occasion.TargetId);
        var isSaved = occasion.IsSure || Saves(target, action.Save!, occasion.Roll!);
        if (isSaved != occasion.WasSuccess)
        {
            this.Say(target, isSaved ? $"{Called(target)} resists {action.Name} after all." : $"{Called(target)} fails to resist {action.Name} after all.");
            occasion = occasion with { WasSuccess = isSaved };
        }

        if (!isSaved && this.Ask(Moment.SaveFails, occasion, [target]))
        {
            return;
        }

        this.Signal(isSaved ? SignalKind.Saved : SignalKind.NotSaved, target, target, isSecret: source.IsHidden || this.KeepsRolls(target));
        this.FinishSave(occasion, source, action, target, isSaved);
    }

    private void FinishSave(Occasion occasion, Combatant source, ActionDefinition action, Combatant target, bool isSaved)
    {
        var isHalved = action.Save!.HalvesDamage;
        var evades = isHalved && ActionMenu.CanAct(target) && this.Automatic(Moment.SavingThrow, target, occasion).Exists(r => r.Change?.AvoidsDamage == true);
        if (occasion.Damage.Count > 0 && (!isSaved || (isHalved && !evades)))
        {
            this.Signal(SignalKind.Strike, source, target, text: action.Name, look: action);
            this.HurtBy(occasion, [.. occasion.Damage.Select(d => (d.Type, isSaved || evades ? d.Amount / 2 : d.Amount))], false);
        }

        if (!isSaved)
        {
            this.Afflict(target.Id, action, source);
            this.Lay(source, action, [target]);
        }
    }

    private void Walk(string combatantId, IReadOnlyList<Cell> path, IReadOnlyList<string> passedIds)
    {
        var mover = this.Require(combatantId);
        var walked = new List<Cell>();
        if (mover.Cell is { } start)
        {
            walked.Add(start);
        }

        for (var i = 0; i < path.Count; i++)
        {
            var here = this.Require(combatantId);
            if (!here.Turn.IsDisengaged && this.Interrupt(Moment.LeavesReach, here, here.Cell, path[i], passedIds))
            {
                this.Suspend(combatantId, path.Skip(i), passedIds);
                break;
            }

            this.Change(here with { Cell = path[i], Turn = here.Turn with { FeetLeft = Math.Max(0, here.Turn.FeetLeft - this.Board.StepFeet(here, path[i])) } });
            walked.Add(path[i]);
            if (this.Interrupt(Moment.EntersReach, this.Require(combatantId), path[i], here.Cell, passedIds))
            {
                this.Suspend(combatantId, path.Skip(i + 1), passedIds);
                break;
            }
        }

        if (walked.Count > 1)
        {
            this.Signal(SignalKind.Move, mover, mover, path: walked);
        }
    }

    private void Suspend(string combatantId, IEnumerable<Cell> path, IReadOnlyList<string> passedIds) =>
        this.Battle = this.Battle with { Suspended = new SuspendedMove(combatantId, [.. path]) { PassedIds = passedIds } };

    // Offers a blow to everybody who reaches one of the places but not the other.
    private bool Interrupt(Moment moment, Combatant mover, Cell? within, Cell? beyond, IReadOnlyList<string> passedIds)
    {
        if (within is not { } near || beyond is not { } far)
        {
            return false;
        }

        var board = this.Board;
        var asked = false;
        foreach (var reactor in this.FoesOf(mover).Where(c => c.Cell is not null && !passedIds.Contains(c.Id)).ToList())
        {
            var occasion = new Occasion { SourceId = mover.Id, TargetId = reactor.Id };
            var crossing = reactor.Actions.Where(a => IsBlow(a) && board.DistanceFeet(reactor.Cell!.Value, reactor.Size, near, mover.Size) <= a.RangeFeet && board.DistanceFeet(reactor.Cell.Value, reactor.Size, far, mover.Size) > a.RangeFeet).ToList();
            if (crossing.Count > 0 && this.Offered(moment, reactor, occasion) is { Count: > 0 } offered)
            {
                this.Await(moment, reactor, occasion, offered);
                asked = true;
            }
        }

        return asked;
    }
}
