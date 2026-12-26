using Waygate.Core.Catalog;

namespace Waygate.Core.Characters;

// Takes over only what differs between two versions, so whatever happened to the hero meanwhile stays.
public static class HeroMerge
{
    // "Written" is the edited version with its references put back; it differs from "after" only in texts.
    public static Character Apply(Character current, Character before, Character after, Character? written = null)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        var texts = written ?? after;
        return current with
        {
            Name = before.Name == after.Name ? current.Name : after.Name,
            SpeciesId = before.SpeciesId == after.SpeciesId ? current.SpeciesId : after.SpeciesId,
            ClassId = before.ClassId == after.ClassId ? current.ClassId : after.ClassId,
            SubclassId = before.SubclassId == after.SubclassId ? current.SubclassId : after.SubclassId,
            BackgroundId = before.BackgroundId == after.BackgroundId ? current.BackgroundId : after.BackgroundId,
            BaseAbilities = before.BaseAbilities == after.BaseAbilities ? current.BaseAbilities : after.BaseAbilities,
            FreeSpeciesBonuses = Lists(current.FreeSpeciesBonuses, before.FreeSpeciesBonuses, after.FreeSpeciesBonuses),
            Improvements = Lists(current.Improvements, before.Improvements, after.Improvements),
            SkillIds = Lists(current.SkillIds, before.SkillIds, after.SkillIds),
            ChoiceIds = Lists(current.ChoiceIds, before.ChoiceIds, after.ChoiceIds),
            ExpertiseIds = Lists(current.ExpertiseIds, before.ExpertiseIds, after.ExpertiseIds),
            FeatIds = Lists(current.FeatIds, before.FeatIds, after.FeatIds),
            SpellIds = Lists(current.SpellIds, before.SpellIds, after.SpellIds),
            PowerIds = Lists(current.PowerIds, before.PowerIds, after.PowerIds),
            Inventory = Belongings(current.Inventory, before.Inventory, after.Inventory, texts.Inventory),
            Gold = Math.Max(0, current.Gold + after.Gold - before.Gold),
            HitPoints = before.HitPoints == after.HitPoints ? current.HitPoints : after.HitPoints,
            TemporaryHitPoints = before.TemporaryHitPoints == after.TemporaryHitPoints ? current.TemporaryHitPoints : after.TemporaryHitPoints,
            HitDiceUsed = before.HitDiceUsed == after.HitDiceUsed ? current.HitDiceUsed : after.HitDiceUsed,
            SlotsUsed = before.SlotsUsed.SequenceEqual(after.SlotsUsed) ? current.SlotsUsed : after.SlotsUsed,
            ResourcesUsed = Uses(current.ResourcesUsed, before.ResourcesUsed, after.ResourcesUsed),
            Conditions = Lists(current.Conditions, before.Conditions, after.Conditions),
            PortraitId = before.PortraitId == after.PortraitId ? current.PortraitId : after.PortraitId,
            Appearance = before.Appearance == after.Appearance ? current.Appearance : texts.Appearance,
            Backstory = before.Backstory == after.Backstory ? current.Backstory : texts.Backstory,
            Personality = before.Personality == after.Personality ? current.Personality : texts.Personality,
            Weaknesses = before.Weaknesses.SequenceEqual(after.Weaknesses) ? current.Weaknesses : texts.Weaknesses,
        };
    }

    // An entry may occur twice, such as an ability that was improved by two.
    private static IReadOnlyList<T> Lists<T>(IReadOnlyList<T> current, IReadOnlyList<T> before, IReadOnlyList<T> after)
    {
        if (before.SequenceEqual(after))
        {
            return current;
        }

        var merged = current.ToList();
        foreach (var gone in Without(before, after))
        {
            merged.Remove(gone);
        }

        foreach (var added in Without(after, before).Where(a => merged.Count(m => Equals(m, a)) < after.Count(x => Equals(x, a))).ToList())
        {
            merged.Add(added);
        }

        return merged;
    }

    private static IReadOnlyDictionary<string, int> Uses(IReadOnlyDictionary<string, int> current, IReadOnlyDictionary<string, int> before, IReadOnlyDictionary<string, int> after)
    {
        var changed = before.Keys.Union(after.Keys).Where(id => before.GetValueOrDefault(id) != after.GetValueOrDefault(id)).ToList();
        return changed.Count == 0 ? current : new Dictionary<string, int>(current.Where(u => !changed.Contains(u.Key)).Concat(changed.Select(id => KeyValuePair.Create(id, after.GetValueOrDefault(id)))));
    }

    private static List<T> Without<T>(IReadOnlyList<T> all, IReadOnlyList<T> others)
    {
        var rest = all.ToList();
        foreach (var other in others)
        {
            rest.Remove(other);
        }

        return rest;
    }

    private static List<InventoryItem> Belongings(IReadOnlyList<InventoryItem> current, IReadOnlyList<InventoryItem> before, IReadOnlyList<InventoryItem> after, IReadOnlyList<InventoryItem> written)
    {
        InventoryItem? Before(string id) => before.FirstOrDefault(i => i.Id == id);
        var kept = current.Where(i => Before(i.Id) is null || after.Any(a => a.Id == i.Id)).Select(item =>
            Before(item.Id) is { } old && after.FirstOrDefault(a => a.Id == item.Id) is { } edited ? Item(item, old, edited, written.First(w => w.Id == item.Id)) : item);
        var added = written.Where(w => Before(w.Id) is null && current.All(c => c.Id != w.Id)).DistinctBy(w => w.Id).Select(w => w with { Powers = [] });
        return [.. kept, .. added];
    }

    private static InventoryItem Item(InventoryItem current, InventoryItem before, InventoryItem after, InventoryItem written) => current with
    {
        ItemId = before.ItemId == after.ItemId ? current.ItemId : after.ItemId,
        Name = before.Name == after.Name ? current.Name : written.Name,
        Notes = before.Notes == after.Notes ? current.Notes : written.Notes,
        Quantity = Math.Max(0, current.Quantity + after.Quantity - before.Quantity),
        IsEquipped = before.IsEquipped == after.IsEquipped ? current.IsEquipped : after.IsEquipped,
    };
}
