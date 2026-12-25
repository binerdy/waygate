using System.Globalization;
using Waygate.Core.Catalog;
using Waygate.Core.Rules;

namespace Waygate.Core.Characters;

internal static class WeaponActions
{
    public static IEnumerable<ActionDefinition> For(CharacterSheet sheet)
    {
        var armed = sheet.Character.Inventory
            .Select(carried => (Carried: carried, Item: sheet.Pack.FindItem(carried.ItemId)))
            .Where(c => c.Item?.Weapon is not null)
            .Select(c => (c.Carried, Item: c.Item!, Weapon: c.Item!.Weapon!))
            .ToList();
        var hasShield = sheet.Character.Inventory.Any(i => i.IsEquipped && sheet.Pack.FindItem(i.ItemId)?.Armor?.IsShield == true);
        var lightWeapons = armed.Where(a => a is { Carried.IsEquipped: true, Weapon: { IsLight: true, IsRanged: false } }).ToList();
        foreach (var (carried, item, weapon) in armed)
        {
            foreach (var action in Attacks(sheet, carried, item, weapon, hasShield))
            {
                yield return action;
            }
        }

        if (lightWeapons.Sum(a => a.Carried.Quantity) > 1)
        {
            var (carried, item, weapon) = lightWeapons[^1];
            yield return OffHand(sheet, Melee(sheet, carried, item, weapon), weapon);
        }

        yield return Unarmed(sheet);
    }

    public static ActionDefinition Unarmed(CharacterSheet sheet)
    {
        var strength = sheet.Abilities.Modifier(Ability.Strength);
        var dexterity = sheet.Abilities.Modifier(Ability.Dexterity);
        var trained = sheet.FeatureEffects.LastOrDefault(e => e.UnarmedDiceByLevel.Count > 0)?.UnarmedDiceByLevel;
        var modifier = trained is null ? strength : Math.Max(strength, dexterity);
        return new ActionDefinition
        {
            Id = "weapon-unarmed",
            Name = "Unarmed strike",
            Automation = Automation.Full,
            IsAttack = true,
            IsUnarmedStrike = true,
            UsesStrength = modifier == strength,
            AttackBonus = modifier + sheet.Proficiency,
            Damage = [new DamagePart(trained is null ? Math.Max(0, 1 + strength).ToString(CultureInfo.InvariantCulture) : CharacterSheet.Damage(trained[Math.Clamp(sheet.Character.Level, 1, trained.Count) - 1], modifier), "bludgeoning")],
        };
    }

    private static IEnumerable<ActionDefinition> Attacks(CharacterSheet sheet, InventoryItem carried, Item item, WeaponProfile weapon, bool hasShield)
    {
        if (weapon.IsRanged)
        {
            yield return Ranged(sheet, Melee(sheet, carried, item, weapon), weapon);
            yield break;
        }

        var melee = Melee(sheet, carried, item, weapon);
        var bonus = weapon.IsTwoHanded ? 0 : sheet.FeatureEffects.Sum(e => e.OneHandedDamage);
        yield return melee with
        {
            Damage = [new DamagePart(CharacterSheet.Damage(weapon.Damage, Modifier(sheet, weapon) + bonus), weapon.DamageType)],
            RerollsLowDamage = weapon.IsTwoHanded && sheet.FeatureEffects.Any(e => e.RerollsLowDamage),
        };
        if (weapon.TwoHandedDamage is { } dice && !hasShield)
        {
            yield return melee with
            {
                Id = $"{melee.Id}-two-hands",
                Name = $"{melee.Name} (two hands)",
                Damage = [new DamagePart(CharacterSheet.Damage(dice, Modifier(sheet, weapon)), weapon.DamageType)],
                RerollsLowDamage = sheet.FeatureEffects.Any(e => e.RerollsLowDamage),
            };
        }

        if (weapon.RangeFeet > 0)
        {
            yield return Ranged(sheet, melee with { Id = $"{melee.Id}-thrown", Name = $"{melee.Name} (thrown)" }, weapon) with { AttackBonus = melee.AttackBonus };
        }
    }

    private static ActionDefinition Melee(CharacterSheet sheet, InventoryItem carried, Item item, WeaponProfile weapon) => new()
    {
        Id = $"weapon-{carried.Id}",
        Name = carried.Name.Length > 0 ? carried.Name : item.Name,
        Text = item.Text,
        Automation = Automation.Full,
        IsAttack = true,
        AttackBonus = Modifier(sheet, weapon) + sheet.Proficiency,
        RangeFeet = Math.Max(weapon.ReachFeet, 5),
        IsPrecise = weapon.IsFinesse || weapon.IsRanged,
        UsesStrength = UsesStrength(sheet, weapon),
        Damage = [new DamagePart(CharacterSheet.Damage(weapon.Damage, Modifier(sheet, weapon)), weapon.DamageType)],
    };

    private static ActionDefinition Ranged(CharacterSheet sheet, ActionDefinition weaponAction, WeaponProfile weapon) => weaponAction with
    {
        IsRanged = true,
        AttackBonus = weaponAction.AttackBonus + sheet.FeatureEffects.Sum(e => e.RangedAttack),
        RangeFeet = weapon.RangeFeet,
        LongRangeFeet = weapon.LongRangeFeet > weapon.RangeFeet ? weapon.LongRangeFeet : null,
    };

    private static ActionDefinition OffHand(CharacterSheet sheet, ActionDefinition melee, WeaponProfile weapon)
    {
        var modifier = Modifier(sheet, weapon);
        var added = sheet.FeatureEffects.Any(e => e.StrengthensOffHand) ? modifier : Math.Min(0, modifier);
        return melee with
        {
            Id = $"{melee.Id}-off-hand",
            Name = $"{melee.Name} (off hand)",
            Cost = ActionCost.BonusAction,
            IsOffHand = true,
            Damage = [new DamagePart(CharacterSheet.Damage(weapon.Damage, added + weapon.Bonus), weapon.DamageType)],
        };
    }

    private static int Modifier(CharacterSheet sheet, WeaponProfile weapon) =>
        sheet.Abilities.Modifier(UsesStrength(sheet, weapon) ? Ability.Strength : Ability.Dexterity) + weapon.Bonus;

    private static bool UsesStrength(CharacterSheet sheet, WeaponProfile weapon) =>
        !weapon.IsRanged && !(weapon.IsFinesse && sheet.Abilities.Modifier(Ability.Dexterity) > sheet.Abilities.Modifier(Ability.Strength));
}
