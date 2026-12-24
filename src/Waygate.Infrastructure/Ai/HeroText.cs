using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Infrastructure.Sessions;

namespace Waygate.Infrastructure.Ai;

internal static class HeroText
{
    public static IEnumerable<string> Describe(Character hero, IGameSession session)
    {
        var sheet = new CharacterSheet(hero, session.Pack);
        var origin = string.Join(' ', new[] { sheet.Species?.Name, sheet.Class?.Name, sheet.Subclass is { } subclass ? $"({subclass.Name})" : null }.OfType<string>());
        yield return $"{hero.Name} (id: {hero.Id}, {EntryKind.Hero}), level {hero.Level} {origin}".TrimEnd();
        if (hero.Appearance.Length > 0)
        {
            yield return $"Appearance: {hero.Appearance}";
        }

        // Players receive the heroes of others without values; showing the empty ones would mislead the model.
        if (!session.IsDungeonMaster && (hero.MemberId is null || hero.MemberId != session.MemberId))
        {
            yield break;
        }

        yield return $"HP {hero.HitPoints}/{sheet.MaxHitPoints}{(hero.TemporaryHitPoints > 0 ? $" +{hero.TemporaryHitPoints} temporary" : string.Empty)}, AC {sheet.ArmorClass}, gold {hero.Gold}";
        if (sheet.Slots.Count > 0)
        {
            yield return $"Spell slots left: {string.Join(", ", sheet.Slots.Select(s => $"level {s.Level}: {s.Left}/{s.Maximum}"))}";
        }

        if (sheet.Resources.Count > 0)
        {
            yield return $"Resources left: {string.Join(", ", sheet.Resources.Select(r => $"{r.Name} {r.Left}/{r.Maximum}"))}";
        }

        yield return $"Conditions: {(hero.Conditions.Count > 0 ? string.Join(", ", hero.Conditions) : "none")}";
        yield return $"Inventory: {(hero.Inventory.Count > 0 ? Inventory(hero.Inventory) : "empty")}";
        if (hero.Weaknesses.Count > 0)
        {
            yield return $"Weaknesses: {string.Join("; ", hero.Weaknesses)}";
        }

        if (hero.Personality.Length > 0)
        {
            yield return $"Personality: {hero.Personality}";
        }

        if (hero.Backstory.Length > 0)
        {
            yield return $"Backstory: {hero.Backstory}";
        }
    }

    public static string Inventory(IEnumerable<InventoryItem> items) =>
        string.Join(", ", items.Select(i => $"{(i.Quantity == 1 ? string.Empty : $"{i.Quantity} x ")}{(i.Name.Length > 0 ? i.Name : i.ItemId)}{(i.IsEquipped ? " (equipped)" : string.Empty)}"));
}
