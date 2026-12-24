using System.Text.RegularExpressions;
using Waygate.Core.Rules;

namespace Waygate.Core.Characters;

public sealed partial class CharacterSheet
{
    public const string ImprovementFeature = "Ability Score Improvement";
    private const int MaxScore = 20;

    public CharacterSheet(Character character, RulePack pack)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(pack);
        this.Character = character;
        this.Pack = pack;
        this.Species = pack.FindSpecies(character.SpeciesId);
        this.Class = pack.FindClass(character.ClassId);
        this.Subclass = this.Class?.Subclasses.FirstOrDefault(s => s.Id == character.SubclassId);
        this.Background = pack.FindBackground(character.BackgroundId);
        this.Proficiency = 2 + ((Math.Max(1, character.Level) - 1) / 4);
        this.Abilities = this.DeriveAbilities();
        this.Features = this.CollectFeatures();
    }

    public Character Character { get; }

    public RulePack Pack { get; }

    public Species? Species { get; }

    public ClassDefinition? Class { get; }

    public Subclass? Subclass { get; }

    public Background? Background { get; }

    public int Proficiency { get; }

    public AbilityScores Abilities { get; }

    public IReadOnlyList<RuleFeature> Features { get; }

    public int Initiative => this.Abilities.Modifier(Ability.Dexterity);

    public int Speed => this.Species?.Speed ?? 30;

    public int SpellAttack => this.Proficiency + (this.Class?.SpellAbility is { } ability ? this.Abilities.Modifier(ability) : 0);

    public int SpellSaveDc => 8 + this.SpellAttack;

    public int ImprovementPoints => 2 * (this.Features.Count(f => f.Name.Contains(ImprovementFeature, StringComparison.OrdinalIgnoreCase)) - this.Character.FeatIds.Count);

    public int PassivePerception => 10 + (this.Skills.FirstOrDefault(s => s.Id == "perception")?.Bonus ?? this.Abilities.Modifier(Ability.Wisdom));

    public int AttacksPerAction
    {
        get
        {
            var extra = this.Features.Where(f => f.Name.StartsWith("Extra Attack", StringComparison.OrdinalIgnoreCase)).ToList();
            var numbered = extra.Select(f => FirstNumber().Match(f.Name)).Where(m => m.Success).Select(m => int.Parse(m.Value, System.Globalization.CultureInfo.InvariantCulture)).DefaultIfEmpty(1).Max();
            return extra.Count == 0 ? 1 : 1 + Math.Max(numbered, extra.Count);
        }
    }

    public int MaxHitPoints
    {
        get
        {
            if (this.Character.MaxHitPointsOverride is { } fixedValue)
            {
                return fixedValue;
            }

            var hitDie = this.Class?.HitDie ?? 8;
            var perLevel = this.Abilities.Modifier(Ability.Constitution);
            var total = hitDie + perLevel;
            for (var level = 2; level <= this.Character.Level; level++)
            {
                var rolled = this.Character.HitPointRolls.Count > level - 2 ? this.Character.HitPointRolls[level - 2] : (hitDie / 2) + 1;
                total += Math.Max(1, rolled + perLevel);
            }

            return Math.Max(1, total);
        }
    }

    public int ArmorClass
    {
        get
        {
            if (this.Character.ArmorClassOverride is { } fixedValue)
            {
                return fixedValue;
            }

            var dexterity = this.Abilities.Modifier(Ability.Dexterity);
            var worn = this.Character.Inventory.Where(i => i.IsEquipped).Select(i => this.Pack.FindItem(i.ItemId)?.Armor).OfType<ArmorProfile>().ToList();
            var shield = worn.Where(a => a.IsShield).Select(a => a.BaseArmorClass).DefaultIfEmpty(0).Max();
            var body = worn.Where(a => !a.IsShield).Select(a => a.BaseArmorClass + Math.Min(dexterity, a.DexterityCap ?? int.MaxValue)).DefaultIfEmpty(0).Max();
            return Math.Max(body, 10 + dexterity + this.UnarmoredBonus(body > 0)) + shield;
        }
    }

    public IReadOnlyList<SkillLine> Skills => [.. this.Pack.Skills.Select(this.LineFor)];

    public IReadOnlyList<SlotLine> Slots =>
    [
        .. this.SlotRow
            .Select((count, i) => new SlotLine(i + 1, count, this.Character.SlotsUsed.Count > i ? this.Character.SlotsUsed[i] : 0))
            .Where(s => s.Maximum > 0),
    ];

    public IReadOnlyList<ResourceLine> Resources =>
    [
        .. (this.Class?.Resources ?? [])
            .Select(r => new ResourceLine(r.Id, r.Name, r.AmountByLevel.Count >= this.Character.Level ? r.AmountByLevel[this.Character.Level - 1] : 0, this.Character.ResourcesUsed.GetValueOrDefault(r.Id), r.Recovery))
            .Where(r => r.Maximum > 0),
    ];

    public IReadOnlyList<ActionDefinition> Actions => [.. this.WeaponActions(), .. this.SpellActions(), .. this.Features.Select(f => f.Action).OfType<ActionDefinition>().Select(this.Fill), .. this.Character.ExtraActions];

    private IReadOnlyList<int> SlotRow => this.Class is { } chosen && this.Character.Level <= chosen.SpellSlots.Count ? chosen.SpellSlots[this.Character.Level - 1] : [];

    public int SaveBonus(Ability ability) =>
        this.Abilities.Modifier(ability) + (this.Class?.SaveProficiencies.Contains(ability) == true ? this.Proficiency : 0);

    public int CheckBonus(Ability ability, string? skillId) =>
        this.Skills.FirstOrDefault(s => s.Id == skillId)?.Bonus ?? this.Abilities.Modifier(ability);

    [GeneratedRegex(@"\d+")]
    private static partial Regex FirstNumber();

    private static string Damage(string dice, int modifier) => DiceText(Dice.DiceExpression.TryParse(dice, out var parsed) ? parsed.Plus(modifier).ToString() : dice);

    private static string DiceText(string dice) => dice.Length == 0 ? "0" : dice;

    private SkillLine LineFor(Skill skill)
    {
        var isProficient = this.Character.SkillIds.Contains(skill.Id) || (this.Background?.Skills.Contains(skill.Id) ?? false);
        var isExpert = isProficient && this.Character.ExpertiseIds.Contains(skill.Id);
        var bonus = this.Abilities.Modifier(skill.Ability) + (isProficient ? this.Proficiency : 0) + (isExpert ? this.Proficiency : 0);
        return new SkillLine(skill.Id, skill.Name, skill.Ability, bonus, isProficient, isExpert);
    }

    private int UnarmoredBonus(bool isArmored)
    {
        var defense = this.Features.FirstOrDefault(f => f.Name.Contains("Unarmored Defense", StringComparison.OrdinalIgnoreCase));
        if (isArmored || defense is null)
        {
            return 0;
        }

        return new[] { Ability.Constitution, Ability.Wisdom, Ability.Charisma }
            .Where(a => defense.Text.Contains($"{a} modifier", StringComparison.OrdinalIgnoreCase))
            .Select(this.Abilities.Modifier)
            .DefaultIfEmpty(0)
            .Max();
    }

    private AbilityScores DeriveAbilities()
    {
        var scores = this.Character.BaseAbilities;
        foreach (var (ability, amount) in this.Species?.AbilityBonuses ?? new Dictionary<Ability, int>())
        {
            scores = scores.Add(ability, amount);
        }

        foreach (var ability in this.Character.FreeSpeciesBonuses.Take(this.Species?.FreeBonusCount ?? 0))
        {
            scores = scores.Add(ability, this.Species!.FreeBonusAmount);
        }

        foreach (var ability in this.Character.Improvements)
        {
            scores = scores.With(ability, Math.Max(scores[ability], Math.Min(MaxScore, scores[ability] + 1)));
        }

        return scores;
    }

    private List<RuleFeature> CollectFeatures()
    {
        var level = this.Character.Level;
        return
        [
            .. this.Species?.Features ?? [],
            .. (this.Class?.Features ?? []).Where(f => f.Level <= level).OrderBy(f => f.Level),
            .. (this.Subclass?.Features ?? []).Where(f => f.Level <= level).OrderBy(f => f.Level),
            .. this.Background?.Features ?? [],
            .. this.Pack.Feats.Where(f => this.Character.FeatIds.Contains(f.Id)).Select(f => new RuleFeature { Id = f.Id, Name = f.Name, Text = f.Text }),
            .. this.Pack.Powers.Where(p => this.Character.PowerIds.Contains(p.Id)).Select(p => new RuleFeature { Id = p.Id, Name = p.Name, Text = p.Text }),
        ];
    }

    private IEnumerable<ActionDefinition> WeaponActions()
    {
        var strength = this.Abilities.Modifier(Ability.Strength);
        var dexterity = this.Abilities.Modifier(Ability.Dexterity);
        foreach (var carried in this.Character.Inventory)
        {
            if (this.Pack.FindItem(carried.ItemId) is not { Weapon: { } weapon } item)
            {
                continue;
            }

            var usesBest = weapon.IsFinesse ? Math.Max(strength, dexterity) : strength;
            var modifier = (weapon.IsRanged ? dexterity : usesBest) + weapon.Bonus;
            yield return new ActionDefinition
            {
                Id = $"weapon-{carried.Id}",
                Name = carried.Name.Length > 0 ? carried.Name : item.Name,
                Text = item.Text,
                Automation = Automation.Full,
                IsAttack = true,
                IsRanged = weapon.IsRanged,
                AttackBonus = modifier + this.Proficiency,
                RangeFeet = weapon.IsRanged ? weapon.RangeFeet : Math.Max(weapon.ReachFeet, 5),
                LongRangeFeet = weapon.IsRanged && weapon.LongRangeFeet > weapon.RangeFeet ? weapon.LongRangeFeet : null,
                Damage = [new DamagePart(Damage(weapon.Damage, modifier), weapon.DamageType)],
            };
            if (!weapon.IsRanged && weapon.RangeFeet > 0)
            {
                yield return new ActionDefinition
                {
                    Id = $"weapon-{carried.Id}-thrown",
                    Name = $"{(carried.Name.Length > 0 ? carried.Name : item.Name)} (thrown)",
                    Text = item.Text,
                    Automation = Automation.Full,
                    IsAttack = true,
                    IsRanged = true,
                    AttackBonus = modifier + this.Proficiency,
                    RangeFeet = weapon.RangeFeet,
                    LongRangeFeet = weapon.LongRangeFeet > weapon.RangeFeet ? weapon.LongRangeFeet : null,
                    Damage = [new DamagePart(Damage(weapon.Damage, modifier), weapon.DamageType)],
                };
            }
        }

        yield return new ActionDefinition
        {
            Id = "weapon-unarmed",
            Name = "Unarmed strike",
            Automation = Automation.Full,
            IsAttack = true,
            AttackBonus = strength + this.Proficiency,
            Damage = [new DamagePart(Math.Max(0, 1 + strength).ToString(System.Globalization.CultureInfo.InvariantCulture), "bludgeoning")],
        };
    }

    private IEnumerable<ActionDefinition> SpellActions() => this.Character.SpellIds
        .Select(this.Pack.FindSpell)
        .OfType<Spell>()
        .OrderBy(s => s.Level)
        .ThenBy(s => s.Name, StringComparer.Ordinal)
        .Select(this.SpellAction);

    private ActionDefinition SpellAction(Spell spell)
    {
        var action = this.Fill(spell.Action with { Id = $"spell-{spell.Id}", Name = spell.Name, Text = spell.Text, SpellLevel = spell.Level, IsSpell = true, NeedsConcentration = spell.NeedsConcentration });
        if (spell.Level == 0)
        {
            return action with { Damage = [.. action.Damage.Select(d => d with { Dice = this.GrowCantrip(d.Dice) })] };
        }

        var modifier = this.SpellAttack - this.Proficiency;
        return action.Healing is { } healing && healing.Contains('d', StringComparison.OrdinalIgnoreCase) ? action with { Healing = Damage(healing, modifier) } : action;
    }

    private string GrowCantrip(string dice)
    {
        var factor = 1 + (this.Character.Level >= 5 ? 1 : 0) + (this.Character.Level >= 11 ? 1 : 0) + (this.Character.Level >= 17 ? 1 : 0);
        return Dice.DiceExpression.TryParse(dice, out var parsed) ? (parsed with { Terms = [.. parsed.Terms.Select(t => t with { Count = t.Count * factor })] }).ToString() : dice;
    }

    private ActionDefinition Fill(ActionDefinition action) => action with
    {
        AttackBonus = action.IsAttack ? action.AttackBonus ?? this.SpellAttack : action.AttackBonus,
        Save = action.Save is { Dc: null } save ? save with { Dc = this.SpellSaveDc } : action.Save,
    };
}
