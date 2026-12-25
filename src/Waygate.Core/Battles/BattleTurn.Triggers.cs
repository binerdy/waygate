using System.Globalization;
using Waygate.Core.Checks;
using Waygate.Core.Dice;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.Core.Battles;

// Everything a combatant carries is a trigger with conditions; nothing here knows any of them by name.
public sealed partial class BattleTurn
{
    private const char StrikeSeparator = '/';
    private const int CounterDifficulty = 10;
    private const double LeastChance = 0.05;

    private string Now => string.Create(CultureInfo.InvariantCulture, $"{this.Battle.Round}:{this.Battle.CurrentId}");

    public static (string RuleId, string? StrikeId) Split(string choice)
    {
        ArgumentNullException.ThrowIfNull(choice);
        var at = choice.IndexOf(StrikeSeparator, StringComparison.Ordinal);
        return at < 0 ? (choice, null) : (choice[..at], choice[(at + 1)..]);
    }

    public IEnumerable<ActionDefinition> TriggersOf(Combatant combatant)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        return combatant.Actions.Where(a => a.Trigger is not null)
            .Concat(BasicActions.Triggered)
            .Concat(combatant.Effects.SelectMany(e => e.Triggers))
            .Concat(this.Conditions.Where(c => combatant.Has(c.Id)).SelectMany(c => c.Triggers));
    }

    public void Answer(string reactionId, string? actionId, int spellLevel = 0)
    {
        var pending = this.Battle.Pending.FirstOrDefault(p => p.Id == reactionId) ?? throw new RuleException("This reaction is no longer possible.");
        this.Battle = this.Battle with { Pending = [.. this.Battle.Pending.Where(p => p.Id != reactionId)] };

        // Battles saved before reactions knew their occasion have none.
        if (actionId is null || pending.About is not { } about)
        {
            this.Pass(pending);
        }
        else
        {
            var choice = pending.ActionIds.FirstOrDefault(id => id == actionId || Split(id).StrikeId == actionId) ?? throw new RuleException("This reaction does not exist.");
            this.React(pending, about, choice, spellLevel);
        }

        this.ContinueSuspendedMove();
    }

    // Meant for looking only: what is used up here stays used up in this copy of the battle.
    public Outlook Foresee(Combatant actor, ActionDefinition action, Combatant target)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(target);
        var occasion = new Occasion { SourceId = actor.Id, TargetId = target.Id, ActionId = action.Id };
        var before = this.Automatic(Moment.Attacks, actor, occasion).Concat(this.Automatic(Moment.Attacked, target, occasion)).ToList();
        var mode = this.ModeFor(actor, action, target, occasion);
        var bonuses = actor.Effects.Select(e => e.RollBonus).OfType<string>().Select(b => new RollChange { Bonus = b }).ToList();
        var chance = CheckRules.Chance(target.ArmorClass + target.ArmorClassBonusUntilTurn, action.AttackBonus ?? 0, mode, bonuses);
        return new Outlook(mode, Math.Clamp(chance, LeastChance, 1 - LeastChance), [.. before.Concat(this.Automatic(Moment.AttackHits, actor, occasion with { Mode = mode })).DistinctBy(r => r.Name)]);
    }

    private static string AskedKey(Moment moment, string combatantId, string ruleId = "") => $"{moment} {combatantId} {ruleId}".TrimEnd();

    private static bool IsUseless(ActionDefinition rule, Combatant owner) => rule is { Healing: not null, IsSelfOnly: true } && owner.HitPoints >= owner.MaxHitPoints;

    private static bool HasOutcome(ActionDefinition rule) =>
        rule.Healing is not null || rule.TemporaryHitPoints is not null || rule.Damage.Count > 0 || rule.Save is not null || rule.Conditions.Count > 0 || rule.EndsConditions.Count > 0 || rule.Effect is not null;

    private static bool IsAbout(ActionDefinition? action, IReadOnlyList<string> subjects) =>
        subjects.Count == 0 || (action is not null && subjects.Any(s => action.Conditions.Contains(s) || action.Damage.Any(d => d.Type.Equals(s, StringComparison.OrdinalIgnoreCase))));

    private static bool FitsOwner(Trigger trigger, Combatant owner) =>
        (!trigger.NeedsLowHitPoints || (owner.HitPoints > 0 && owner.HitPoints * 2 <= owner.MaxHitPoints)) &&
        (trigger.Holding is null || owner.Gear.Contains(trigger.Holding, StringComparer.OrdinalIgnoreCase));

    private static string ReactionText(Combatant owner, ActionDefinition rule) => rule.Cost == ActionCost.Reaction ? $"{Called(owner)} reacts with {rule.Name}." : rule.UsedBy(Called(owner));

    private ActionDefinition? FindAction(Combatant combatant, string? id) =>
        id is null ? null : combatant.Actions.Concat(BasicActions.Standard).FirstOrDefault(a => a.Id == id) ?? this.TriggersOf(combatant).FirstOrDefault(a => a.Id == id);

    private bool Applies(ActionDefinition rule, Moment moment, Combatant owner, Occasion occasion)
    {
        if (rule.Trigger is not { } trigger || trigger.When != moment)
        {
            return false;
        }

        var source = this.Require(occasion.SourceId);
        var target = this.Require(occasion.TargetId);
        var foe = owner.Id == source.Id ? target : source;
        var action = this.FindAction(source, occasion.ActionId);
        return FitsOwner(trigger, owner) && this.FitsTime(trigger, rule, owner) && this.FitsPlace(trigger, owner, foe, target) && this.FitsRoll(trigger, occasion, source, target, action);
    }

    private bool FitsTime(Trigger trigger, ActionDefinition rule, Combatant owner) =>
        (!trigger.IsOncePerTurn || owner.LastUsed.GetValueOrDefault(rule.Id) != this.Now) && (!trigger.IsOnOwnTurn || this.Battle.CurrentId == owner.Id);

    private bool FitsPlace(Trigger trigger, Combatant owner, Combatant foe, Combatant target) =>
        (trigger.FoeWithinFeet is not { } near || this.Board.DistanceFeet(owner, foe) <= near) &&
        (trigger.AllyWithinFeet is not { } close || this.Board.DistanceFeet(owner, target) <= close) &&
        (!trigger.NeedsAllyAtFoe || this.HasCompanyAt(owner, foe)) &&
        (!trigger.NeedsWoundedFoe || foe.HitPoints < foe.MaxHitPoints) &&
        foe.Size >= trigger.SmallestFoe &&
        (trigger.FoeHas.Count == 0 || trigger.FoeHas.Any(foe.Has));

    private bool FitsRoll(Trigger trigger, Occasion occasion, Combatant source, Combatant target, ActionDefinition? action) =>
        trigger.Fits(action) &&
        (trigger.ActionIds.Count == 0 || trigger.ActionIds.Any(id => id == occasion.ActionId || id == occasion.RuleId)) &&
        (!trigger.NeedsOpening || this.HasOpening(source, target, occasion.Roll?.Mode ?? occasion.Mode)) &&
        (!trigger.NeedsCritical || (action is not null && this.IsCritical(source, target, action, occasion))) &&
        (trigger.NaturalUpTo is not { } most || occasion.Roll?.Natural <= most) &&
        (trigger.Abilities.Count == 0 || (occasion.Ability is { } ability && trigger.Abilities.Contains(ability))) &&
        (trigger.Skills.Count == 0 || (occasion.SkillId is { } skill && trigger.Skills.Contains(skill))) &&
        (trigger.IsTrained is not { } isTrained || isTrained == (occasion.SkillId is { } known && source.TrainedSkills.Contains(known))) &&
        IsAbout(action, trigger.Against);

    private bool HasCompanyAt(Combatant owner, Combatant foe) =>
        this.Battle.Combatants.Any(c => c.Id != owner.Id && c.Cell is not null && Battles.Board.AreHostile(c, foe) && ActionMenu.CanAct(c) && this.Board.DistanceFeet(c, foe) <= 5);

    private bool HasOpening(Combatant actor, Combatant target, RollMode mode) => mode switch
    {
        RollMode.Advantage => true,
        RollMode.Disadvantage => false,
        _ => this.HasCompanyAt(actor, target),
    };

    private bool CanUse(Combatant owner, ActionDefinition rule) => rule.Cost switch
    {
        ActionCost.Reaction when !owner.HasReaction => false,
        ActionCost.BonusAction when !owner.Turn.HasBonusAction || this.Battle.CurrentId != owner.Id => false,
        _ => this.Purse.CanPay(owner, rule, this.Purse.LevelFor(owner, rule, rule.SpellLevel)),
    };

    private List<ActionDefinition> Automatic(Moment moment, Combatant owner, Occasion occasion) =>
        [.. this.TriggersOf(owner).Where(r => r.Trigger!.IsAutomatic && this.Applies(r, moment, owner, occasion) && this.CanUse(owner, r))];

    private List<ActionDefinition> Charged(Moment moment, Combatant owner, Occasion occasion)
    {
        var rules = this.Automatic(moment, owner, occasion);
        foreach (var rule in rules)
        {
            this.Charge(owner.Id, rule, rule.SpellLevel);
        }

        return rules;
    }

    private List<string> Offered(Moment moment, Combatant owner, Occasion occasion)
    {
        if (!ActionMenu.CanAct(owner) || occasion.Asked.Contains(AskedKey(moment, owner.Id)))
        {
            return [];
        }

        var foe = owner.Id == occasion.SourceId ? occasion.TargetId : occasion.SourceId;
        return
        [
            .. this.TriggersOf(owner)
                .Where(r => !r.Trigger!.IsAutomatic && !IsUseless(r, owner) && this.Applies(r, moment, owner, occasion) && this.CanUse(owner, r) && !occasion.Asked.Contains(AskedKey(moment, owner.Id, r.Id)))
                .SelectMany(r => r.Change?.Strikes == true ? this.StrikesAt(owner, foe).Select(a => $"{r.Id}{StrikeSeparator}{a.Id}") : [r.Id]),
        ];
    }

    private IEnumerable<ActionDefinition> StrikesAt(Combatant owner, string foeId) =>
        owner.Actions.Where(a => IsBlow(a) && this.Board.DistanceFeet(owner, this.Require(foeId)) <= a.RangeFeet);

    // True when somebody has to answer before it goes on.
    private bool Ask(Moment moment, Occasion occasion, IEnumerable<Combatant> owners)
    {
        foreach (var owner in owners.ToList())
        {
            if (this.Offered(moment, owner, occasion) is { Count: > 0 } offered)
            {
                this.Await(moment, owner, occasion, offered);
                return true;
            }
        }

        return false;
    }

    private void Await(Moment moment, Combatant owner, Occasion occasion, IReadOnlyList<string> offered)
    {
        var pending = new PendingReaction { Moment = moment, ReactorId = owner.Id, SourceId = owner.Id == occasion.SourceId ? occasion.TargetId : occasion.SourceId, ActionIds = offered, About = occasion };
        this.Battle = this.Battle with { Pending = [.. this.Battle.Pending, pending] };
    }

    // For moments nothing waits for: what is automatic happens, the rest is offered.
    private void Trigger(Moment moment, Occasion occasion, Combatant owner)
    {
        foreach (var rule in this.Automatic(moment, owner, occasion))
        {
            this.Charge(owner.Id, rule, rule.SpellLevel);
            this.Say(owner, $"{Called(owner)}: {rule.Name}.");
            this.Enact(rule, this.Require(owner.Id), occasion, rule.SpellLevel);
        }

        this.Ask(moment, occasion, [this.Require(owner.Id)]);
    }

    private void TriggerFor(Moment moment, Combatant owner)
    {
        if (ActionMenu.CanAct(owner))
        {
            this.Trigger(moment, new Occasion { SourceId = owner.Id, TargetId = owner.Id }, this.Require(owner.Id));
        }
    }

    private Combatant Marked(Combatant owner, ActionDefinition rule) => owner with
    {
        HasReaction = owner.HasReaction && rule.Cost != ActionCost.Reaction,
        Turn = rule.Cost == ActionCost.BonusAction ? owner.Turn with { HasBonusAction = false } : owner.Turn,
        LastUsed = rule.Trigger?.IsOncePerTurn == true ? new Dictionary<string, string>(owner.LastUsed) { [rule.Id] = this.Now } : owner.LastUsed,
        Effects = rule.EndsEffect ? [.. owner.Effects.Where(e => e.Triggers.All(t => t.Id != rule.Id))] : owner.Effects,
    };

    private void Charge(string ownerId, ActionDefinition rule, int level)
    {
        var owner = this.Require(ownerId);
        this.Purse.Pay(owner, rule, this.Purse.LevelFor(owner, rule, level));
        this.Change(this.Marked(owner, rule));
    }

    private void Pass(PendingReaction pending)
    {
        if (pending.Moment is Moment.LeavesReach or Moment.EntersReach && this.Battle.Suspended is { } move)
        {
            this.Battle = this.Battle with { Suspended = move with { PassedIds = [.. move.PassedIds, pending.ReactorId] } };
        }

        if (pending.About is { } about)
        {
            this.Resume(pending.Moment, about with { Asked = [.. about.Asked, AskedKey(pending.Moment, pending.ReactorId)] });
        }
    }

    private void React(PendingReaction pending, Occasion about, string choice, int wantedLevel)
    {
        var (ruleId, strikeId) = Split(choice);
        var owner = this.Require(pending.ReactorId);
        var rule = this.TriggersOf(owner).FirstOrDefault(r => r.Id == ruleId) ?? throw new RuleException("This reaction does not exist.");
        var level = this.Purse.LevelFor(owner, rule, Math.Max(rule.SpellLevel, wantedLevel));
        if (!this.Purse.CanPay(owner, rule, level))
        {
            throw new RuleException($"{rule.Name}: used up until the next rest.");
        }

        this.Charge(owner.Id, rule, level);
        this.Signal(SignalKind.Reaction, owner, owner, text: rule.Name);
        this.Say(owner, rule.Id == BasicActions.Opportunity ? $"{Called(owner)} takes an opportunity attack." : ReactionText(owner, rule));
        about = about with { Asked = [.. about.Asked, AskedKey(pending.Moment, owner.Id, rule.Id)] };
        if (strikeId is not null)
        {
            this.Attack(this.Require(owner.Id), this.FindAction(owner, strikeId)!, pending.SourceId, 0, rule.Id);
        }

        about = this.Alter(pending.Moment, about, rule, owner.Id, level);
        if (pending.Moment != Moment.AttackHits)
        {
            this.Enact(rule, this.Require(owner.Id), about, level);
        }

        this.Resume(pending.Moment, about);
    }

    private Occasion Alter(Moment moment, Occasion occasion, ActionDefinition rule, string ownerId, int level)
    {
        var owner = this.Require(ownerId);
        if (rule.ArmorClassBonus > 0 || rule.HalvesDamage)
        {
            this.Signal(SignalKind.Shield, owner, owner);
            this.Change(owner with { ArmorClassBonusUntilTurn = owner.ArmorClassBonusUntilTurn + rule.ArmorClassBonus });
            occasion = occasion with { IsHalved = occasion.IsHalved || rule.HalvesDamage };
        }

        if (moment == Moment.AttackHits)
        {
            return occasion with { Added = [.. occasion.Added, new AddedRule(rule.Id, level)] };
        }

        if (rule.Change is not { } change)
        {
            return occasion;
        }

        if (change.ReducesDamage is { } reduction)
        {
            occasion = occasion with { Reduced = occasion.Reduced + this.ThrowBonus(owner, rule, reduction).Total };
            this.Signal(SignalKind.Shield, owner, owner);
        }

        if (moment == Moment.FoeCasts)
        {
            return occasion with { IsCountered = change.Counters && this.Counters(owner, rule, occasion, level) };
        }

        return this.AlterRoll(occasion with { IsSure = occasion.IsSure || change.Succeeds, Mode = change.Mode == RollMode.Normal ? occasion.Mode : change.Mode }, rule, change, owner);
    }

    private Occasion AlterRoll(Occasion occasion, ActionDefinition rule, RollChange change, Combatant owner)
    {
        if (occasion.Roll is not { } roll)
        {
            return occasion with { Bonus = change.Bonus ?? occasion.Bonus };
        }

        if (change.Rerolls)
        {
            roll = DiceExpression.Parse(roll.Expression).Roll(dice, roll.Mode);
            this.Throw(owner, roll, rule.Name);
        }

        if (change.AtLeast is { } least)
        {
            roll = roll.WithNaturalAtLeast(least);
        }

        return occasion with { Roll = change.Bonus is { } bonus ? roll.Plus(this.ThrowBonus(owner, rule, bonus)) : roll };
    }

    private DiceRoll ThrowBonus(Combatant owner, ActionDefinition rule, string text)
    {
        var roll = DiceExpression.Parse(text).Roll(dice);
        if (roll.Dice.Count > 0)
        {
            this.Throw(owner, roll, rule.Name);
        }

        return roll;
    }

    private bool Counters(Combatant owner, ActionDefinition rule, Occasion occasion, int level)
    {
        if (level >= occasion.SpellLevel)
        {
            return true;
        }

        var roll = this.D20(owner, 0);
        roll = rule.Change?.Bonus is { } bonus ? roll.Plus(DiceExpression.Parse(bonus).Roll(dice)) : roll;
        var isStopped = roll.Total >= CounterDifficulty + occasion.SpellLevel;
        this.Throw(owner, roll, rule.Name, isStopped ? "Success" : "Failure");
        return isStopped;
    }

    private void Enact(ActionDefinition rule, Combatant owner, Occasion occasion, int level)
    {
        if (!HasOutcome(rule))
        {
            return;
        }

        var foeId = owner.Id == occasion.SourceId ? occasion.TargetId : occasion.SourceId;
        var target = rule.IsSelfOnly || ActionMenu.IsHelpful(rule) ? owner : this.Require(foeId);
        if (rule.IsSpell)
        {
            this.ShowUse(owner, rule, null, level);
        }

        this.Affect(owner, rule, [target], level);
        if (rule.Save is null)
        {
            this.Lay(owner, rule, [target]);
        }
    }

    private void Resume(Moment moment, Occasion occasion)
    {
        switch (moment)
        {
            case Moment.AllyAttacked: this.OpenAttack(occasion); break;
            case Moment.AttackMisses or Moment.WhenHit or Moment.AllyHit or Moment.AttackHits: this.Judge(occasion); break;
            case Moment.SavingThrow: this.RollSave(occasion); break;
            case Moment.SaveFails: this.JudgeSave(occasion); break;
            case Moment.FoeCasts: this.Cast(occasion); break;
        }
    }
}
