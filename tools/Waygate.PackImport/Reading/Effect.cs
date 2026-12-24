using Waygate.Core.Rules;

namespace Waygate.PackImport.Reading;

internal sealed record Effect
{
    public bool IsAttack { get; init; }

    public int? AttackBonus { get; init; }

    public bool IsRanged { get; init; }

    public int? ReachFeet { get; init; }

    public int? RangeFeet { get; init; }

    public int? LongRangeFeet { get; init; }

    public SaveRequirement? Save { get; init; }

    public IReadOnlyList<DamagePart> Damage { get; init; } = [];

    public string? Healing { get; init; }

    public ActionArea? Area { get; init; }

    public bool IsAroundSelf { get; init; }

    public int MaxTargets { get; init; } = 1;

    public IReadOnlyList<string> Conditions { get; init; } = [];

    public int ArmorClassBonus { get; init; }

    public bool HalvesDamage { get; init; }

    public string? HigherLevelDice { get; init; }

    // Something in the text goes beyond the rolls and conditions captured here.
    public bool HasMore { get; init; }

    public Automation Automation => (this.HasRolls, this.HasMore) switch
    {
        (true, false) => Automation.Full,
        (true, true) => Automation.Assisted,
        _ => Automation.Text,
    };

    private bool HasRolls => this.IsAttack || this.Save is not null || this.Healing is not null || this.Damage.Count > 0 || this.ArmorClassBonus > 0 || this.HalvesDamage;

    public ActionDefinition ToAction(string id, string name, string text, ActionCost cost)
    {
        var isAnswer = cost == ActionCost.Reaction && (this.ArmorClassBonus > 0 || this.HalvesDamage);
        return new ActionDefinition
        {
            Id = id,
            Name = name,
            Text = text,
            Cost = cost,
            Automation = this.Automation,
            IsAttack = this.IsAttack,
            AttackBonus = this.AttackBonus,
            IsRanged = this.IsRanged,
            RangeFeet = (this.IsRanged ? this.RangeFeet : this.ReachFeet ?? this.RangeFeet) ?? (this.IsAroundSelf ? this.Area?.Feet : null) ?? 5,
            LongRangeFeet = this.IsRanged ? this.LongRangeFeet : null,
            Save = this.Save,
            Damage = this.Damage,
            Healing = this.Healing,
            Area = this.Area,
            IsSelfOnly = isAnswer || this.IsAroundSelf,
            MaxTargets = this.MaxTargets,
            Conditions = this.Conditions,
            Trigger = isAnswer ? ReactionTrigger.WhenHit : ReactionTrigger.None,
            ArmorClassBonus = this.ArmorClassBonus,
            HalvesDamage = this.HalvesDamage,
            HigherLevelDice = this.HigherLevelDice,
        };
    }
}
