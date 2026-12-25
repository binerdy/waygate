using Waygate.App.Toolkit;
using Waygate.Core;
using Waygate.Core.Dice;
using Waygate.Core.Rules;
using Moment = Waygate.Core.Rules.Moment;

namespace Waygate.App.Views;

// One block of the rules: when it comes into play, what it costs and what it does.
internal sealed partial class ActionForm : UserControl
{
    private static readonly Moment[] AlwaysAutomatic = [Moment.AnyRoll, Moment.Attacks, Moment.Attacked, Moment.WhenFalling];
    private static readonly Moment[] Strikes = [Moment.Attacks, Moment.Attacked, Moment.AttackHits, Moment.AttackMisses, Moment.WhenHit, Moment.WhenMissed, Moment.AllyAttacked, Moment.AllyHit];
    private static readonly Moment[] Nearby = [Moment.WhenHit, Moment.WhenMissed, Moment.WhenDamaged, Moment.FoeCasts];
    private static readonly Moment[] Rolls = [Moment.AnyRoll, Moment.Check, Moment.CheckFails, Moment.SavingThrow, Moment.SaveFails, Moment.Attacks, Moment.Attacked, Moment.AttackMisses, Moment.AllyAttacked, Moment.WhenHit, Moment.AllyHit];
    private static readonly Moment[] OnlyRolls = [Moment.AnyRoll, Moment.Check, Moment.CheckFails, Moment.SavingThrow, Moment.SaveFails, Moment.Attacks, Moment.Attacked];

    private readonly bool isForHero;
    private readonly ContentControl body = new() { IsTabStop = false, HorizontalContentAlignment = HorizontalAlignment.Stretch };
    private ActionDefinition action;
    private DamagePart damage;

    public ActionForm(ActionDefinition action, bool isForHero)
    {
        this.action = action;
        this.isForHero = isForHero;
        this.damage = action.Damage.Count > 0 ? action.Damage[0] : new DamagePart(string.Empty, string.Empty);
        this.IsTabStop = false;
        List<Moment> moments = [.. Enum.GetValues<Moment>()];
        this.Content = Ui.Column(
            12,
            Ui.Input(action.Name, t => this.action = this.action with { Name = t }, Tr("Rusty cutlass"), header: Tr("Name")),
            Ui.Choice(moments, action.Trigger?.When ?? Moment.None, m => MomentNames.Of(m), this.SetMoment, Tr("When")).At(width: 300),
            this.body,
            Ui.Input(action.Text, t => this.action = this.action with { Text = t }, isMultiline: true, header: Tr("Description")));
        this.Render();
    }

    private Moment When => this.action.Trigger?.When ?? Moment.None;

    private RollChange Changes => this.action.Change ?? new RollChange();

    public ActionDefinition Finish()
    {
        Require(this.damage.Dice);
        Require(this.action.Healing);
        Require(this.Changes.Bonus);
        Require(this.Changes.ReducesDamage);
        var change = this.Changes == new RollChange() ? null : this.action.Change;
        var isPlain = this.damage.Dice.Length == 0 && change is null && this.action is { Healing: null, Conditions.Count: 0, ArmorClassBonus: 0, HalvesDamage: false };
        return this.action with
        {
            Name = this.action.Name.Trim().Length > 0 ? this.action.Name.Trim() : Tr("Action"),
            Damage = this.damage.Dice.Length > 0 ? [this.damage, .. this.action.Damage.Skip(1)] : [],
            Change = change,
            Automation = isPlain ? Automation.Text : Automation.Full,
        };
    }

    private static string? Trimmed(string text) => text.Trim().Length > 0 ? text.Trim() : null;

    private static string KindName(AttackKind? kind) => kind switch
    {
        AttackKind.Melee => Tr("Melee only"),
        AttackKind.Ranged => Tr("Ranged only"),
        AttackKind.Weapon => Tr("Weapons only"),
        AttackKind.Spell => Tr("Spells only"),
        _ => Tr("Any attack"),
    };

    private static CheckBox Tick(string text, bool isOn, Action<bool> changed)
    {
        var box = Ui.Tick(text, isOn, changed);
        box.Margin = new Thickness(0, 22, 0, 0);
        return box;
    }

    private static int? NullIfZero(int number) => number == 0 ? null : number;

    private static string AgainName(Moment moment) => moment == Moment.AnyRoll ? Tr("Rolls a 1 again") : Tr("Roll again");

    // Words such as level or proficiency are filled in from the hero later.
    private static bool IsRoll(string text) => DiceExpression.TryParse(text, out _) || text.Contains("level", StringComparison.Ordinal) || text.Contains("proficiency", StringComparison.Ordinal) || text.Contains("modifier", StringComparison.Ordinal);

    private static void Require(string? dice)
    {
        if (dice is { Length: > 0 } && !IsRoll(dice))
        {
            throw new RuleException(Tr($"\"{dice}\" is not a dice roll. Write it like 2d6+3."));
        }
    }

    private void Alter(Func<Trigger, Trigger> change) => this.action = this.action with { Trigger = change(this.action.Trigger!) };

    private void Turn(Func<RollChange, RollChange> change) => this.action = this.action with { Change = change(this.Changes) };

    private void SetMoment(Moment moment)
    {
        var isAnswer = moment is Moment.WhenHit or Moment.WhenMissed or Moment.WhenDamaged or Moment.AllyAttacked or Moment.AllyHit or Moment.AllyFalls or Moment.LeavesReach or Moment.EntersReach or Moment.FoeCasts;
        if (this.action.Trigger is null || OnlyRolls.Contains(moment))
        {
            this.damage = new DamagePart(string.Empty, string.Empty);
        }

        var cost = isAnswer ? ActionCost.Reaction : ActionCost.Free;
        this.action = moment == Moment.None
            ? this.action with { Trigger = null, Change = null, Cost = ActionCost.Action, ArmorClassBonus = 0, HalvesDamage = false }
            : this.action with { Trigger = new Trigger(moment) { IsAutomatic = AlwaysAutomatic.Contains(moment) }, Change = null, Cost = cost, AttackBonus = null, IsAttack = false, ArmorClassBonus = 0, HalvesDamage = false };
        this.Render();
    }

    private void Render()
    {
        var harm = OnlyRolls.Contains(this.When) ? null : this.Harm();
        this.body.Content = Ui.Column(12, this.action.Trigger is { } trigger ? [this.Conditions(trigger), this.Effects(), harm, this.Limits()] : [this.OwnTurn(), harm, this.Save(), this.Limits()]);
    }

    private FlowPanel OwnTurn() => Ui.Flow(
        10,
        this.Cost(),
        Ui.Number(this.action.AttackBonus, n => this.action = this.action with { AttackBonus = (int?)n, IsAttack = n is not null }, Tr("Attack bonus"), 110),
        Ui.Number(this.action.RangeFeet, n => this.action = this.action with { RangeFeet = Math.Max(5, (int)(n ?? 5)), IsRanged = n > 10 }, Tr("Range (ft)"), 100),
        Ui.Number(this.action.MaxTargets, n => this.action = this.action with { MaxTargets = Math.Max(1, (int)(n ?? 1)) }, Tr("Targets")));

    private ComboBox Cost() => Ui.Choice(Enum.GetValues<ActionCost>(), this.action.Cost, c => c == ActionCost.BonusAction ? Tr("Bonus action") : Tr(c), c => this.action = this.action with { Cost = c }, Tr("Costs"));

    private FlowPanel Conditions(Trigger trigger)
    {
        AttackKind?[] kinds = [null, AttackKind.Melee, AttackKind.Ranged, AttackKind.Weapon, AttackKind.Spell];
        AttackKind? chosen = trigger.Kinds.Count > 0 ? trigger.Kinds[0] : null;
        return Ui.Flow(
            10,
            this.Cost(),
            Strikes.Contains(this.When) ? Ui.Choice(kinds, chosen, KindName, k => this.Alter(t => t with { Kinds = k is { } kind ? [kind] : [] }), Tr("With")) : null,
            Nearby.Contains(this.When) ? Ui.Number(trigger.FoeWithinFeet, n => this.Alter(t => t with { FoeWithinFeet = (int?)n }), Tr("Foe within (ft)"), 120) : null,
            this.When is Moment.AllyAttacked or Moment.AllyHit or Moment.AllyFalls ? Ui.Number(trigger.AllyWithinFeet, n => this.Alter(t => t with { AllyWithinFeet = (int?)n }), Tr("Friend within (ft)"), 120) : null,
            AlwaysAutomatic.Contains(this.When) ? null : Tick(Tr("Happens by itself"), trigger.IsAutomatic, on => this.Alter(t => t with { IsAutomatic = on })).Tip(Tr("Otherwise the player is asked every time.")),
            Tick(Tr("Once per turn at most"), trigger.IsOncePerTurn, on => this.Alter(t => t with { IsOncePerTurn = on })),
            this.When == Moment.AttackHits ? Tick(Tr("Critical hits only"), trigger.NeedsCritical, on => this.Alter(t => t with { NeedsCritical = on })) : null);
    }

    private FlowPanel Effects() => Ui.Flow(
        10,
        Rolls.Contains(this.When) && this.When != Moment.AnyRoll ? Ui.Input(this.Changes.Bonus ?? string.Empty, s => this.Turn(c => c with { Bonus = Trimmed(s) }), "1d4", header: Tr("Changes the roll by")).At(width: 150) : null,
        this.When is Moment.Check or Moment.SavingThrow or Moment.Attacks or Moment.Attacked or Moment.AllyAttacked ? Ui.Choice(Enum.GetValues<RollMode>(), this.Changes.Mode, m => Tr(m), m => this.Turn(c => c with { Mode = m }), Tr("How")) : null,
        this.When is Moment.WhenHit or Moment.AllyHit ? Ui.Input(this.Changes.ReducesDamage ?? string.Empty, s => this.Turn(c => c with { ReducesDamage = Trimmed(s) }), "1d10", header: Tr("Less damage")).At(width: 120) : null,
        this.When == Moment.WhenHit ? Ui.Number(NullIfZero(this.action.ArmorClassBonus), n => this.action = this.action with { ArmorClassBonus = (int)(n ?? 0) }, Tr("Added to AC"), 110) : null,
        this.When == Moment.WhenHit ? Tick(Tr("Half the damage"), this.action.HalvesDamage, on => this.action = this.action with { HalvesDamage = on }) : null,
        this.When is Moment.AnyRoll or Moment.CheckFails or Moment.SaveFails or Moment.AttackMisses ? Tick(AgainName(this.When), this.Changes.Rerolls, on => this.Turn(c => c with { Rerolls = on })) : null,
        this.When is Moment.CheckFails or Moment.SaveFails or Moment.AttackMisses ? Tick(Tr("Counts as a success"), this.Changes.Succeeds, on => this.Turn(c => c with { Succeeds = on })) : null,
        this.When == Moment.WhenFalling ? Tick(Tr("Stays at 1 hit point"), this.Changes.StaysUp, on => this.Turn(c => c with { StaysUp = on })) : null,
        this.When is Moment.LeavesReach or Moment.EntersReach or Moment.WhenMissed or Moment.WhenDamaged or Moment.AllyHit ? Tick(Tr("Strike with a weapon"), this.Changes.Strikes, on => this.Turn(c => c with { Strikes = on })) : null,
        this.When is Moment.LeavesReach or Moment.EntersReach ? Tick(Tr("Stops the foe"), this.Changes.StopsMovement, on => this.Turn(c => c with { StopsMovement = on })) : null,
        this.When == Moment.FoeCasts ? Tick(Tr("The spell fails"), this.Changes.Counters, on => this.Turn(c => c with { Counters = on })) : null);

    private FlowPanel Harm() => Ui.Flow(
        10,
        Ui.Input(this.damage.Dice, t => this.damage = this.damage with { Dice = t.Trim() }, "2d6+3", header: Tr("Damage")).At(width: 130),
        Ui.Input(this.damage.Type, t => this.damage = this.damage with { Type = t.Trim() }, "fire", header: Tr("Type")).At(width: 130),
        Ui.Input(this.action.Healing ?? string.Empty, t => this.action = this.action with { Healing = Trimmed(t), IsSelfOnly = this.action.Trigger is not null && Trimmed(t) is not null }, "1d8+3", header: Tr("Heals")).At(width: 110));

    private FlowPanel Save()
    {
        Ability?[] abilities = [null, .. Enum.GetValues<Ability>().Select(a => (Ability?)a)];
        return Ui.Flow(
            10,
            Ui.Choice(abilities, this.action.Save?.Ability, a => a is { } known ? Tr(known) : Tr("No save"), a => this.action = this.action with { Save = a is { } ability ? (this.action.Save ?? new SaveRequirement(ability, 12, true)) with { Ability = ability } : null }, Tr("Saving throw")),
            Ui.Number(this.action.Save?.Dc ?? 12, n => this.action = this.action with { Save = this.action.Save is { } save ? save with { Dc = (int?)n } : null }, Tr("Difficulty")));
    }

    private FlowPanel? Limits()
    {
        if (!this.isForHero)
        {
            return null;
        }

        var limit = this.action.Limit;
        void Set(int? uses, RestKind rest) => this.action = this.action with { Limit = uses > 0 ? new ResourceDefinition(this.action.Id, this.action.Name, [uses.Value], rest) : null };
        return Ui.Flow(
            10,
            Ui.Number(limit?.AmountByLevel[0], n => Set((int?)n, this.action.Limit?.Recovery ?? RestKind.LongRest), Tr("How often"), 100),
            Ui.Choice(Enum.GetValues<RestKind>(), limit?.Recovery ?? RestKind.LongRest, r => r == RestKind.ShortRest ? Tr("after a short rest") : Tr("after a long rest"), r => Set(this.action.Limit?.AmountByLevel[0], r), Tr("Available again")));
    }
}
