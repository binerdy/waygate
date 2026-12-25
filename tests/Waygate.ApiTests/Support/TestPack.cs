using Waygate.Core.Rules;

namespace Waygate.ApiTests.Support;

public static class TestPack
{
    public static RulePack Create() => new()
    {
        Id = "test",
        Name = "Test",
        Skills = [new Skill("athletics", "Athletics", Ability.Strength), new Skill("perception", "Perception", Ability.Wisdom)],
        Species = [new Species { Id = "human", Name = "Human", AbilityBonuses = new Dictionary<Ability, int> { [Ability.Strength] = 1 } }],
        Classes =
        [
            new ClassDefinition
            {
                Id = "fighter",
                Name = "Fighter",
                HitDie = 10,
                SaveProficiencies = [Ability.Strength, Ability.Constitution],
                Features = [new RuleFeature { Id = "asi", Name = "Ability Score Improvement", Level = 4 }, new RuleFeature { Id = "extra", Name = "Extra Attack", Level = 5 }],
                Resources = [new ResourceDefinition("surge", "Action Surge", [.. Enumerable.Repeat(1, 20)], RestKind.ShortRest)],
            },
            new ClassDefinition
            {
                Id = "mage",
                Name = "Mage",
                HitDie = 6,
                SpellAbility = Ability.Intelligence,
                SpellSlots = [.. Enumerable.Repeat<IReadOnlyList<int>>([2, 1], 20)],
            },
        ],
        Spells =
        [
            new Spell { Id = "burst", Name = "Burst", Level = 1, Action = new ActionDefinition { Id = "burst", Name = "Burst", Automation = Automation.Full, RangeFeet = 60, Save = new SaveRequirement(Ability.Dexterity, HalvesDamage: true), Damage = [new DamagePart("2d6", "fire")], HigherLevelDice = "1d6", Area = new ActionArea(AreaShape.Sphere, 10) } },
            new Spell { Id = "shield", Name = "Shield", Level = 1, Action = new ActionDefinition { Id = "shield", Name = "Shield", Cost = ActionCost.Reaction, Trigger = new Trigger(Moment.WhenHit), ArmorClassBonus = 5, IsSelfOnly = true, Automation = Automation.Full } },
        ],
        Items =
        [
            new Item { Id = "sword", Name = "Sword", Weapon = new WeaponProfile { Damage = "1d8", DamageType = "slashing" } },
            new Item { Id = "bow", Name = "Bow", Weapon = new WeaponProfile { Damage = "1d8", DamageType = "piercing", IsRanged = true, RangeFeet = 80, LongRangeFeet = 320 } },
            new Item { Id = "chain", Name = "Chain mail", Armor = new ArmorProfile(16, 0) },
            new Item { Id = "buckler", Name = "Buckler", Armor = new ArmorProfile(2, IsShield: true) },
        ],
        Creatures =
        [
            new Creature
            {
                Id = "goblin",
                Name = "Goblin",
                ArmorClass = 13,
                HitPoints = 7,
                HitDice = "2d6",
                Challenge = 0.25,
                Experience = 50,
                Actions = [new ActionDefinition { Id = "scimitar", Name = "Scimitar", Automation = Automation.Full, IsAttack = true, AttackBonus = 4, Damage = [new DamagePart("1d6+2", "slashing")] }],
            },
        ],
    };
}
