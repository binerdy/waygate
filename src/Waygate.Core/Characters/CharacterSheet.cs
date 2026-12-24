using System.Globalization;
using System.Text.RegularExpressions;
using Waygate.Core.Battles;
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
        this.FeatureEffects = [.. this.Features.Select(f => f.Effect).OfType<FeatureEffect>()];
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

    public IReadOnlyList<FeatureEffect> FeatureEffects { get; }

    public IReadOnlyList<string> GrantedSkills => [.. (this.Background?.Skills ?? []).Concat(this.FeatureEffects.SelectMany(e => e.Skills)).Distinct()];

    public int SkillChoices => (this.Class?.SkillChoiceCount ?? 0) + this.FeatureEffects.Sum(e => e.SkillChoices);

    public int ExpertiseChoices => this.FeatureEffects.Sum(e => e.ExpertiseChoices);

    public IReadOnlyList<ChoiceLine> Choices =>
    [
        .. this.Features.Where(f => f.Choice is not null).GroupBy(f => string.Join(' ', f.Choice!.Options.Select(o => o.Id))).Select(same =>
        {
            var options = same.First().Choice!.Options;
            return new ChoiceLine(same.First().Name, same.First().Text, options, same.Sum(f => f.Choice!.Count), [.. this.Character.ChoiceIds.Where(id => options.Any(o => o.Id == id))]);
        }),
    ];

    public IReadOnlyList<string> Resistances => [.. this.FeatureEffects.SelectMany(e => e.Resistances).Distinct()];

    public Talents Talents => new()
    {
        CriticalFrom = this.FeatureEffects.Select(e => e.CriticalFrom).DefaultIfEmpty(20).Min(),
        ExtraCriticalDice = this.FeatureEffects.Sum(e => e.ExtraCriticalDice),
        SneakAttackDice = this.FeatureEffects.Select(e => this.ByLevel(e.SneakAttackDiceByLevel)).DefaultIfEmpty(0).Max(),
        WeaponBonus = this.FeatureEffects.LastOrDefault(e => e.WeaponBonus is not null)?.WeaponBonus,
        IsWeaponBonusForWounded = this.FeatureEffects.LastOrDefault(e => e.WeaponBonus is not null)?.IsWeaponBonusForWounded == true,
        RerollsOnes = this.FeatureEffects.Any(e => e.RerollsOnes),
        Evades = this.FeatureEffects.Any(e => e.Evades),
        StaysUpWith = this.FeatureEffects.Select(e => e.StaysUpWith).FirstOrDefault(id => this.Resources.Any(r => r.Id == id && r.Left > 0)),
        SaveAdvantages = [.. this.FeatureEffects.SelectMany(e => e.SaveAdvantages).Distinct()],
        SpellSaveAdvantages = [.. this.FeatureEffects.SelectMany(e => e.SpellSaveAdvantages).Distinct()],
        AdvantageAgainst = [.. this.FeatureEffects.SelectMany(e => e.AdvantageAgainst).Distinct()],
    };

    public int Initiative => this.Abilities.Modifier(Ability.Dexterity);

    public int Speed => (this.Species?.Speed ?? 30) + this.FeatureEffects.Sum(e => e.Speed);

    public int SpellAttack => this.Proficiency + (this.Class?.SpellAbility is { } ability ? this.Abilities.Modifier(ability) : 0);

    public int SpellSaveDc => 8 + this.SpellAttack;

    public int ImprovementPoints => 2 * (this.Features.Count(f => f.Name.Contains(ImprovementFeature, StringComparison.OrdinalIgnoreCase)) - this.Character.FeatIds.Count);

    public int PassivePerception => 10 + (this.Skills.FirstOrDefault(s => s.Id == "perception")?.Bonus ?? this.Abilities.Modifier(Ability.Wisdom));

    public int AttacksPerAction
    {
        get
        {
            var extra = this.Features.Where(f => f.Name.StartsWith("Extra Attack", StringComparison.OrdinalIgnoreCase)).ToList();
            var numbered = extra.Select(f => FirstNumber().Match(f.Name)).Where(m => m.Success).Select(m => int.Parse(m.Value, CultureInfo.InvariantCulture)).DefaultIfEmpty(1).Max();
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

            return Math.Max(1, total + (this.Character.Level * this.FeatureEffects.Sum(e => e.HitPointsPerLevel)));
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
            var unarmored = 10 + this.UnarmoredBonus(body > 0);
            var protectedBy = body > 0 ? unarmored : this.Character.Effects.Select(e => e.UnarmoredArmorClass ?? 0).Append(unarmored).Max();
            var armored = body > 0 ? body + this.FeatureEffects.Sum(e => e.ArmoredArmorClass) : 0;
            return Math.Max(armored, protectedBy + dexterity) + shield + this.Character.Effects.Sum(e => e.ArmorClassBonus);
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
        .. (this.Class?.Resources ?? []).Concat(this.Features.Select(f => f.Resource).OfType<ResourceDefinition>())
            .Select(r => new ResourceLine(r.Id, r.Name, this.ByLevel(r.AmountByLevel), this.Character.ResourcesUsed.GetValueOrDefault(r.Id), r.Recovery))
            .Where(r => r.Maximum > 0),
    ];

    public IReadOnlyList<ActionDefinition> Actions => [.. WeaponActions.For(this), .. this.SpellActions(), .. this.Features.Select(f => f.Action).OfType<ActionDefinition>().Select(this.Fill), .. this.Character.ExtraActions];

    private IReadOnlyList<int> SlotRow => this.Class is { } chosen && this.Character.Level <= chosen.SpellSlots.Count ? chosen.SpellSlots[this.Character.Level - 1] : [];

    public int SaveBonus(Ability ability) =>
        this.Abilities.Modifier(ability) + (this.Class?.SaveProficiencies.Contains(ability) == true || this.FeatureEffects.Any(e => e.Saves.Contains(ability)) ? this.Proficiency : 0);

    public int CheckBonus(Ability ability, string? skillId) =>
        this.Skills.FirstOrDefault(s => s.Id == skillId)?.Bonus ?? this.Abilities.Modifier(ability);

    internal static string Damage(string dice, int modifier) => DiceText(Dice.DiceExpression.TryParse(dice, out var parsed) ? parsed.Plus(modifier).ToString() : dice);

    [GeneratedRegex(@"\d+")]
    private static partial Regex FirstNumber();

    private static string DiceText(string dice) => dice.Length == 0 ? "0" : dice;

    // The last amount counts for every higher level.
    private int ByLevel(IReadOnlyList<int> amounts) => amounts.Count == 0 ? 0 : amounts[Math.Clamp(this.Character.Level, 1, amounts.Count) - 1];

    private SkillLine LineFor(Skill skill)
    {
        var isProficient = this.Character.SkillIds.Contains(skill.Id) || this.GrantedSkills.Contains(skill.Id);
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
        List<RuleFeature> features =
        [
            .. this.Species?.Features ?? [],
            .. (this.Class?.Features ?? []).Where(f => f.Level <= level).OrderBy(f => f.Level),
            .. (this.Subclass?.Features ?? []).Where(f => f.Level <= level).OrderBy(f => f.Level),
            .. this.Background?.Features ?? [],
            .. this.Pack.Feats.Where(f => this.Character.FeatIds.Contains(f.Id)).Select(f => new RuleFeature { Id = f.Id, Name = f.Name, Text = f.Text }),
            .. this.Pack.Powers.Where(p => this.Character.PowerIds.Contains(p.Id)).Select(p => new RuleFeature { Id = p.Id, Name = p.Name, Text = p.Text }),
        ];
        return [.. features.SelectMany(f => (f.Choice?.Options ?? []).Where(o => this.Character.ChoiceIds.Contains(o.Id)).Prepend(f)).DistinctBy(f => f.Id)];
    }

    private IEnumerable<ActionDefinition> SpellActions() => this.Character.SpellIds.Concat(this.FeatureEffects.SelectMany(e => e.Spells)).Distinct()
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

        if (action.Healing is not { } healing || !healing.Contains('d', StringComparison.OrdinalIgnoreCase))
        {
            return action;
        }

        var modifier = this.SpellAttack - this.Proficiency;
        var added = this.FeatureEffects.Sum(e => e.SpellHealing);
        return added == 0
            ? action with { Healing = Damage(healing, modifier) }
            : action with { Healing = Damage(healing, modifier + added + spell.Level), HigherLevelDice = action.HigherLevelDice?.Insert(0, "1+") };
    }

    private string GrowCantrip(string dice)
    {
        var factor = 1 + (this.Character.Level >= 5 ? 1 : 0) + (this.Character.Level >= 11 ? 1 : 0) + (this.Character.Level >= 17 ? 1 : 0);
        return Dice.DiceExpression.TryParse(dice, out var parsed) ? (parsed with { Terms = [.. parsed.Terms.Select(t => t with { Count = t.Count * factor })] }).ToString() : dice;
    }

    private int DifficultyOf(SaveRequirement save) => save.DcFrom is { } ability ? 8 + this.Proficiency + this.Abilities.Modifier(ability) : this.SpellSaveDc;

    private ActionDefinition Fill(ActionDefinition action) => action with
    {
        AttackBonus = action.IsAttack ? action.AttackBonus ?? this.SpellAttack : action.AttackBonus,
        Save = action.Save is { Dc: null } save ? save with { Dc = this.DifficultyOf(save) } : action.Save,
        Damage = action.DamageByLevel.Count == 0 ? action.Damage : [.. action.Damage.Select((d, n) => n == 0 ? d with { Dice = action.DamageByLevel[Math.Clamp(this.Character.Level, 1, action.DamageByLevel.Count) - 1] } : d)],
        Healing = action.Healing?.Replace("level", this.Character.Level.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal),
        Effect = action.Effect is { MeleeDamageByLevel.Count: > 0 } effect ? effect with { MeleeDamage = this.ByLevel(effect.MeleeDamageByLevel), MeleeDamageByLevel = [] } : action.Effect,
    };
}
