using Waygate.Core.Characters;
using Waygate.Core.Rules;

namespace Waygate.Core.Table;

// Spell slots and limited uses. Creatures have none to count.
internal static class Expenses
{
    private const int HighestLevel = 9;

    public static int LevelFor(CommandContext context, string? characterId, ActionDefinition action, int wanted)
    {
        if (action is not { IsSpell: true, SpellLevel: > 0 })
        {
            return action.SpellLevel;
        }

        var least = Math.Clamp(wanted, action.SpellLevel, HighestLevel);
        if (context.Find<Character>(characterId) is not { } character)
        {
            return least;
        }

        // Pact magic has slots of one level only.
        var levels = context.Sheet(character).Slots.Select(s => s.Level).ToList();
        return levels.Where(l => l >= least).DefaultIfEmpty(levels.Where(l => l >= action.SpellLevel).DefaultIfEmpty(action.SpellLevel).Max()).Min();
    }

    public static void Require(CommandContext context, string? characterId, ActionDefinition action, int level)
    {
        if (Lack(context, characterId, action, level) is { } lack)
        {
            throw new RuleException(lack);
        }
    }

    // What is missing to pay for it, or nothing.
    public static string? Lack(CommandContext context, string? characterId, ActionDefinition action, int level)
    {
        if (context.Find<Character>(characterId) is not { } character)
        {
            return null;
        }

        var sheet = context.Sheet(character);
        if (action is { IsSpell: true, SpellLevel: > 0 } && sheet.Slots.FirstOrDefault(s => s.Level == level) is not { Left: > 0 })
        {
            return "No spell slot of that level is left.";
        }

        if (action is { UsesUpItem: true, ItemId: { } itemId } && character.Inventory.All(i => !i.Is(itemId) || i.Quantity <= 0))
        {
            return $"{action.Name}: nothing left of it.";
        }

        return action.ResourceId is { } id && sheet.Resources.FirstOrDefault(r => r.Id == id) is { } resource && resource.Left < action.ResourceCost
            ? $"{resource.Name}: used up until the next rest."
            : null;
    }

    public static void Spend(CommandContext context, string? characterId, ActionDefinition action, int level)
    {
        if (context.Find<Character>(characterId) is not { } character)
        {
            return;
        }

        if (action is { IsSpell: true, SpellLevel: > 0 })
        {
            var used = Enumerable.Range(0, Math.Max(level, character.SlotsUsed.Count)).Select(i => (character.SlotsUsed.Count > i ? character.SlotsUsed[i] : 0) + (i == level - 1 ? 1 : 0));
            character = character with { SlotsUsed = [.. used] };
        }

        if (action is { UsesUpItem: true, ItemId: { } itemId } && character.Inventory.FirstOrDefault(i => i.Is(itemId) && i.Quantity > 0) is { } carried)
        {
            character = character with { Inventory = [.. character.Inventory.Select(i => i.Id == carried.Id ? i with { Quantity = i.Quantity - 1 } : i).Where(i => i.Quantity > 0)] };
        }

        context.Put(action.ResourceId is { } id ? character.WithUsed(id, action.ResourceCost) : character);
    }
}
