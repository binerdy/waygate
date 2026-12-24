using System.Globalization;
using Waygate.Core.Catalog;
using Waygate.Core.Dice;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.Core.Battles;

public sealed partial class BattleTurn
{
    private const int PushedCells = 1;
    private const int MedicineDifficulty = 10;

    private static RollMode ModeOf(bool isBetter, bool isWorse) => (isBetter, isWorse) switch
    {
        (true, false) => RollMode.Advantage,
        (false, true) => RollMode.Disadvantage,
        _ => RollMode.Normal,
    };

    private static int BestAgainstGrip(Combatant combatant) => Math.Max(combatant.SkillBonus("athletics", Ability.Strength), combatant.SkillBonus("acrobatics", Ability.Dexterity));

    private DiceRoll D20(Combatant combatant, int bonus, RollMode mode = RollMode.Normal)
    {
        var expression = DiceExpression.D20(bonus);
        foreach (var extra in combatant.Effects.Select(e => e.RollBonus).OfType<string>().Select(DiceExpression.Parse))
        {
            expression = expression with { Terms = [.. expression.Terms, .. extra.Terms], Modifier = expression.Modifier + extra.Modifier };
        }

        var roll = expression.Roll(dice, mode);
        return roll.Natural == 1 && combatant.Talents.RerollsOnes ? expression.Roll(dice, mode) : roll;
    }

    // Effects that a spell or feature leaves behind.
    private void Lay(Combatant actor, ActionDefinition action, List<Combatant> targets)
    {
        if (action.Effect is not { } effect)
        {
            return;
        }

        var lasting = effect with { SourceId = actor.Id, NeedsConcentration = action.NeedsConcentration };
        foreach (var target in (targets.Count > 0 ? targets : [actor]).Select(t => this.Require(t.Id)))
        {
            // The sheet of a hero counts its armor class itself.
            var armorClass = target.CharacterId is null ? target.ArmorClass + effect.ArmorClassBonus - target.Effects.Where(e => e.Id == effect.Id).Sum(e => e.ArmorClassBonus) : target.ArmorClass;
            this.Change(target with { ArmorClass = armorClass, Effects = [.. target.Effects.Where(e => e.Id != effect.Id), lasting] });
            this.Signal(SignalKind.Shield, target, target);
        }
    }

    private void AttackAll(string actorId, ActionDefinition action, List<Combatant> targets, int level)
    {
        var count = action.AttacksByLevel is [var attacks, ..] ? attacks : targets.Count;
        for (var i = 0; i < count; i++)
        {
            // Whoever falls to the first ray leaves the others for the rest.
            var left = count > targets.Count ? targets.FindAll(t => !this.Require(t.Id).IsDead) : targets;
            if (left.Count == 0)
            {
                return;
            }

            this.Attack(this.Require(actorId), action, left[i % left.Count].Id, level);
        }
    }

    private void Fortify(Combatant actor, ActionDefinition action, List<Combatant> targets, DiceRoll roll)
    {
        this.Throw(actor, roll, action.Name);
        foreach (var target in targets.Select(t => this.Require(t.Id)).Where(t => t.TemporaryHitPoints < roll.Total))
        {
            this.Change(target with { TemporaryHitPoints = roll.Total });
            this.Signal(SignalKind.Shield, target, target, roll.Total - target.TemporaryHitPoints);
            this.Say(target, $"{Called(target)} gains {Quantity.Of(roll.Total, "temporary hit point")}.", roll);
        }
    }

    private void Relieve(Combatant target, ActionDefinition action)
    {
        var ended = target.Conditions.Intersect(action.EndsConditions).ToList();
        if (ended.Count > 0)
        {
            this.Change(ended.Aggregate(target, (t, c) => t.Without(c)));
            this.ShowConditions(target, SignalKind.ConditionEnded, ended);
            this.Say(target, $"{Called(target)} is no longer {string.Join(", ", ended)}.");
        }

        if (action.Stabilizes && target is { IsDown: true, IsDead: false, IsStable: false })
        {
            this.Change(target with { DeathSaveSuccesses = 3 });
            this.Signal(SignalKind.Stable, target, target);
            this.Say(target, $"{Called(target)} is stable.");
        }
    }

    private void LoseFocus(string sourceId)
    {
        foreach (var held in this.Battle.Combatants.ToList())
        {
            var ended = held.Holds.Where(h => h.SourceId == sourceId && h.NeedsConcentration).ToList();
            var effects = held.Effects.Where(e => e.SourceId == sourceId && e.NeedsConcentration).ToList();
            if (ended.Count > 0 || effects.Count > 0)
            {
                this.Release(held with { ArmorClass = held.ArmorClass - (held.CharacterId is null ? effects.Sum(e => e.ArmorClassBonus) : 0), Effects = [.. held.Effects.Except(effects)] }, ended);
            }
        }

        this.Change(this.Require(sourceId) with { ConcentratesOn = null });
    }

    private void LetGo(string sourceId)
    {
        foreach (var held in this.Battle.Combatants.Where(c => c.Holds.Any(h => h.SourceId == sourceId && h.ConditionId == Grappled)).ToList())
        {
            this.Release(held, [.. held.Holds.Where(h => h.SourceId == sourceId && h.ConditionId == Grappled)]);
        }
    }

    private void Release(Combatant held, IReadOnlyList<Hold> ended)
    {
        var kept = held.Holds.Except(ended).ToList();
        var gone = ended.Select(h => h.ConditionId).Where(c => kept.TrueForAll(k => k.ConditionId != c)).Distinct().ToList();
        this.Change(held with { Holds = kept, Conditions = [.. held.Conditions.Except(gone)] });
        this.ShowConditions(held, SignalKind.ConditionEnded, gone);
        if (gone.Count > 0)
        {
            this.Say(held, $"{Called(held)} is no longer {string.Join(", ", gone)}.");
        }
    }

    private void AskForSave(Combatant source, ActionDefinition action, Combatant target, IReadOnlyList<DealtDamage> damage)
    {
        var pending = new PendingReaction
        {
            Trigger = ReactionTrigger.SavingThrow,
            ReactorId = target.Id,
            SourceId = source.Id,
            AttackActionId = action.Id,
            Damage = damage,
            SaveAbility = action.Save?.Ability,
            Question = $"{source.Name} uses {action.Name}. Resist?",
        };
        if (target.CharacterId is not null && !target.IsDown && !source.IsHidden && this.RollsOwnSaves(target))
        {
            this.Battle = this.Battle with { Pending = [.. this.Battle.Pending, pending] };
            return;
        }

        this.FinishSave(pending);
    }

    private void FinishSave(PendingReaction pending)
    {
        var source = this.Require(pending.SourceId);
        var action = source.Actions.First(a => a.Id == pending.AttackActionId);
        var target = this.Require(pending.ReactorId);
        var isSaved = this.SaveAgainst(source, action, target);
        var isHalved = action.Save!.HalvesDamage;
        var evades = isHalved && action.Save.Ability == Ability.Dexterity && target.Talents.Evades && ActionMenu.CanAct(target);
        if (pending.Damage.Count > 0 && (!isSaved || (isHalved && !evades)))
        {
            this.Signal(SignalKind.Strike, source, target, text: action.Name, look: action);
            this.Hurt(target.Id, [.. pending.Damage.Select(d => (d.Type, isSaved || evades ? d.Amount / 2 : d.Amount))], false);
        }

        if (!isSaved)
        {
            this.Afflict(target.Id, action, source);
            this.Lay(source, action, [target]);
        }
    }

    private bool SaveAgainst(Combatant source, ActionDefinition action, Combatant target)
    {
        var save = action.Save!;
        var bonus = target.Saves.TryGetValue(save.Ability, out var known) ? known : target.Abilities.Modifier(save.Ability);
        var isBetter = (save.Ability == Ability.Dexterity && target.IsDodging) || target.Talents.SaveAdvantages.Contains(save.Ability) ||
            (action.IsSpell && target.Talents.SpellSaveAdvantages.Contains(save.Ability)) || target.Talents.AdvantageAgainst.Any(a => action.Conditions.Contains(a) || action.Damage.Any(d => d.Type == a)) || target.Effects.Any(e => e.SaveAdvantages.Contains(save.Ability));
        var isWorse = save.Ability == Ability.Dexterity && target.Has(Restrained);
        var roll = this.D20(target, bonus, ModeOf(isBetter, isWorse));
        var isSaved = !IsAutomaticFailure(target, save.Ability) && roll.Total >= (save.Dc ?? 10);
        this.Throw(target, roll, $"{save.Ability} save", isSaved ? "Saved" : "Failed");
        var against = source.IsHidden || this.KeepsRolls(source) ? string.Empty : string.Create(CultureInfo.InvariantCulture, $" against {save.Dc ?? 10}");
        this.Signal(isSaved ? SignalKind.Saved : SignalKind.NotSaved, target, target, isSecret: source.IsHidden || this.KeepsRolls(target));
        this.Say(target, $"{Called(target)} {(isSaved ? "resists" : "fails to resist")} {action.Name} ({save.Ability} {roll.Total}{against}).", roll);
        return isSaved;
    }

    private void ShareOut(Combatant actor, ActionDefinition action, List<Combatant> targets, int level)
    {
        var roll = WithHigherLevel(action, action.HitPointPool!, level, true).Roll(dice);
        this.Throw(actor, roll, action.Name);
        this.Say(actor, $"{action.Name} takes in {roll.Total} hit points.", roll);
        var left = roll.Total;
        foreach (var target in targets.Where(t => !t.IsDown && !action.Conditions.All(t.Has) && !action.Conditions.Any(c => t.ConditionImmunities.Contains(c, StringComparer.OrdinalIgnoreCase))).OrderBy(t => t.HitPoints))
        {
            if (target.HitPoints > left)
            {
                return;
            }

            left -= target.HitPoints;
            this.Afflict(target.Id, action, actor);
        }
    }

    private List<(string Type, int Amount)> ExtraDamage(Combatant actor, ActionDefinition action, Combatant target, RollMode mode, bool isCritical)
    {
        var added = new List<(string Type, int Amount)>();
        if (action is not { IsAttack: true, IsSpell: false, Damage: [var weapon, ..] })
        {
            return added;
        }

        var talents = actor.Talents;
        if (action is { UsesStrength: true, IsRanged: false } && actor.Effects.Sum(e => e.MeleeDamage) is > 0 and var rage)
        {
            added.Add((weapon.Type, rage));
        }

        var now = string.Create(CultureInfo.InvariantCulture, $"{this.Battle.Round}:{this.Battle.CurrentId}");
        if (talents.SneakAttackDice > 0 && action.IsPrecise && actor.LastSneakAttack != now && this.IsOpenToSneakAttack(actor, target, mode))
        {
            actor = actor with { LastSneakAttack = now };
            this.Change(actor);
            var dices = string.Create(CultureInfo.InvariantCulture, $"{talents.SneakAttackDice}d6");
            added.Add((weapon.Type, this.RollDamage(actor, action with { Name = "Sneak Attack", RerollsLowDamage = false }, new DamagePart(dices, weapon.Type), 0, false, isCritical, target)));
        }

        if (talents.WeaponBonus is { } bonus && this.Battle.CurrentId == actor.Id && !actor.Turn.HasUsedWeaponBonus && (!talents.IsWeaponBonusForWounded || target.HitPoints < target.MaxHitPoints))
        {
            this.Change(actor with { Turn = actor.Turn with { HasUsedWeaponBonus = true } });
            added.Add((bonus.Type.Length > 0 ? bonus.Type : weapon.Type, this.RollDamage(actor, action, bonus, 0, false, isCritical, target)));
        }

        foreach (var mark in target.Effects.Where(e => e.SourceId == actor.Id).Select(e => e.DamageFromSource).Concat(actor.Effects.Select(e => e.WeaponDamage)).OfType<DamagePart>().Concat(talents.WeaponDamage))
        {
            added.Add((mark.Type.Length > 0 ? mark.Type : weapon.Type, this.RollDamage(actor, action, mark, 0, false, isCritical, target)));
        }

        return added;
    }

    private bool IsOpenToSneakAttack(Combatant actor, Combatant target, RollMode mode) => mode switch
    {
        RollMode.Advantage => true,
        RollMode.Disadvantage => false,
        _ => this.Battle.Combatants.Any(c => c.Id != actor.Id && c.Cell is not null && Battles.Board.AreHostile(c, target) && ActionMenu.CanAct(c) && this.Board.DistanceFeet(c, target) <= 5),
    };

    private void UseBasic(Combatant actor, ActionDefinition action, IReadOnlyList<string> targetIds, bool ignoresRules)
    {
        var id = action.Id.Replace(BasicActions.BonusSuffix, string.Empty, StringComparison.Ordinal);
        if (id == BasicActions.StandUp)
        {
            this.StandUp(actor, action, ignoresRules);
            return;
        }

        var target = action.IsSelfOnly ? null : this.TargetsFor(actor, action, targetIds, null, ignoresRules).FirstOrDefault() ?? throw new RuleException("Choose a target first.");
        this.Spend(actor, action);
        var spent = this.Require(actor.Id);
        this.Signal(SignalKind.Maneuver, actor, actor, text: action.Name, style: id);
        switch (id)
        {
            case BasicActions.Hide: this.HideAway(spent); return;
            case BasicActions.Stabilize: this.Stabilize(spent, target!); return;
            case BasicActions.BreakFree: this.BreakFree(spent); return;
            case BasicActions.Grapple or BasicActions.Trip or BasicActions.Push: this.Contest(spent, target!, id); return;
            case BasicActions.Help:
                this.Change(target! with { HelpedById = actor.Id });
                this.Say(actor, $"{Called(actor)} helps {Called(target)}: advantage on the next attack.", other: target);
                return;
            case BasicActions.Dash:
                this.Change(spent with { Turn = spent.Turn with { FeetLeft = spent.Turn.FeetLeft + (Battles.Board.CanMove(spent) ? spent.Speed : 0) } });
                break;
            case BasicActions.Disengage:
                this.Change(spent with { Turn = spent.Turn with { IsDisengaged = true } });
                break;
            case BasicActions.Dodge:
                this.Change(spent with { IsDodging = true });
                break;
        }

        this.Say(actor, id switch
        {
            BasicActions.Dash => $"{Called(actor)} runs and gets further this turn.",
            BasicActions.Disengage => $"{Called(actor)} backs away carefully.",
            BasicActions.Dodge => $"{Called(actor)} is on guard.",
            BasicActions.Ready => $"{Called(actor)} waits for the right moment.",
            BasicActions.UseObject => $"{Called(actor)} uses an object.",
            _ => $"{Called(actor)} tries something else. The Dungeon Master decides what happens.",
        });
    }

    private void StandUp(Combatant actor, ActionDefinition action, bool ignoresRules)
    {
        var cost = actor.Speed / 2;
        if (actor.Turn.FeetLeft < cost && !ignoresRules)
        {
            throw new RuleException("Not enough movement left to stand up.");
        }

        this.Change(actor.Without(Prone) with { Turn = actor.Turn with { FeetLeft = Math.Max(0, actor.Turn.FeetLeft - cost) } });
        this.Signal(SignalKind.Maneuver, actor, actor, text: action.Name, style: BasicActions.StandUp);
        this.Say(actor, $"{Called(actor)} stands up.");
    }

    private void HideAway(Combatant actor)
    {
        var roll = this.D20(actor, actor.SkillBonus("stealth", Ability.Dexterity));
        var noticed = this.Battle.Combatants.Where(c => Battles.Board.AreHostile(c, actor) && ActionMenu.CanAct(c) && !c.IsHidden).Select(c => c.PassivePerception).DefaultIfEmpty(0).Max();
        var isHidden = roll.Total >= noticed;
        this.Throw(actor, roll, "Stealth");
        this.Say(actor, isHidden ? $"{Called(actor)} hides." : $"{Called(actor)} tries to hide but is noticed.", roll);
        if (isHidden && !actor.Has(BasicActions.Hidden))
        {
            this.Change(actor with { Conditions = [.. actor.Conditions, BasicActions.Hidden] });
            this.Signal(SignalKind.Condition, actor, actor, text: BasicActions.Hidden);
        }
    }

    private void Stabilize(Combatant actor, Combatant target)
    {
        var roll = this.D20(actor, actor.SkillBonus("medicine", Ability.Wisdom));
        var isStable = roll.Total >= MedicineDifficulty;
        this.Throw(actor, roll, "Medicine", isStable ? "Success" : "Failure");
        this.Say(actor, isStable ? $"{Called(actor)} stops the bleeding: {Called(target)} is stable." : $"{Called(actor)} cannot help {Called(target)} yet.", roll, target);
        if (isStable)
        {
            this.Change(target with { DeathSaveSuccesses = 3 });
            this.Signal(SignalKind.Stable, target, target);
        }
    }

    private void BreakFree(Combatant actor)
    {
        var hold = actor.Holds.Where(h => h.ConditionId is Grappled or Restrained).OrderByDescending(h => h.Difficulty).FirstOrDefault();
        var roll = this.D20(actor, BestAgainstGrip(actor));
        var isFree = roll.Total >= (hold?.Difficulty ?? MedicineDifficulty);
        this.Throw(actor, roll, "Break free", isFree ? "Success" : "Failure");
        if (!isFree)
        {
            this.Say(actor, $"{Called(actor)} cannot break free.", roll);
            return;
        }

        var free = actor.Without(Grappled).Without(Restrained);
        this.Change(free with { Turn = free.Turn with { FeetLeft = Math.Max(free.Turn.FeetLeft, free.Speed) } });
        this.ShowConditions(actor, SignalKind.ConditionEnded, actor.Conditions.Except(free.Conditions));
        this.Say(actor, $"{Called(actor)} breaks free.", roll);
    }

    private void Contest(Combatant actor, Combatant target, string id)
    {
        var mine = this.D20(actor, actor.SkillBonus("athletics", Ability.Strength));
        var theirs = this.D20(target, BestAgainstGrip(target));
        var isWon = mine.Total > theirs.Total || !ActionMenu.CanAct(target);
        this.Throw(actor, mine, $"Athletics → {Called(target)}", isWon ? "Success" : "Failure", target);
        this.Throw(target, theirs, "Resists", null, actor);
        if (!isWon)
        {
            this.Say(actor, $"{Called(target)} withstands {Called(actor)}.", mine, target);
            return;
        }

        switch (id)
        {
            case BasicActions.Grapple:
                this.Hold(target, Grappled, actor, 8 + actor.SkillBonus("athletics", Ability.Strength));
                this.Say(actor, $"{Called(actor)} holds {Called(target)}.", mine, target);
                break;
            case BasicActions.Trip:
                this.Hold(target, Prone, actor, 0);
                this.Say(actor, $"{Called(actor)} knocks {Called(target)} down.", mine, target);
                break;
            default:
                this.Say(actor, $"{Called(actor)} pushes {Called(target)} away.", mine, target);
                this.PushAway(actor, target);
                break;
        }
    }

    private void Hold(Combatant target, string conditionId, Combatant source, int difficulty)
    {
        if (!target.Has(conditionId) && !target.ConditionImmunities.Contains(conditionId, StringComparer.OrdinalIgnoreCase))
        {
            this.Change(target with { Conditions = [.. target.Conditions, conditionId], Holds = [.. target.Holds, new Hold(conditionId, source.Id, difficulty, false)] });
            this.Signal(SignalKind.Condition, target, target, text: conditionId);
        }
    }

    private void PushAway(Combatant actor, Combatant target)
    {
        if (actor.Cell is not { } from || target.Cell is not { } at)
        {
            return;
        }

        var next = new Cell(at.X + (Math.Sign(at.X - from.X) * PushedCells), at.Y + (Math.Sign(at.Y - from.Y) * PushedCells));
        if (this.Board.IsFree(target, next))
        {
            this.Change(target.Without(Grappled) with { Cell = next });
            this.Signal(SignalKind.Move, target, target, path: [at, next]);
        }
    }
}
