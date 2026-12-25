using System.Globalization;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Characters;
using Waygate.Core.Rules;

namespace Waygate.Core.Table;

// What heroes do between battles.
internal static class AdventureCommands
{
    private const int HighestRecoveredSlot = 5;

    public static bool TryHandle(CommandContext context, Command command)
    {
        switch (command)
        {
            case TakeRest rest: Rest(context, rest); break;
            case UseAbility use: Use(context, use); break;
            case HandOver give: Give(context, give); break;
            case LeaveCharacter leave: Leave(context, leave.CharacterId); break;
            default: return false;
        }

        return true;
    }

    public static void Lay(CommandContext context, Character user, ActionDefinition action, IReadOnlyList<Character> targets)
    {
        var source = CombatantFactory.IdOf(user);
        if (action.NeedsConcentration)
        {
            foreach (var held in context.All<Character>().Where(c => c.Effects.Any(e => e.SourceId == source && e.NeedsConcentration)).ToList())
            {
                context.Put(held with { Effects = [.. held.Effects.Where(e => e.SourceId != source || !e.NeedsConcentration)] });
            }
        }

        if (action.Effect is not { } effect)
        {
            return;
        }

        foreach (var target in targets.Select(t => context.Require<Character>(t.Id)))
        {
            context.Put(target with { Effects = [.. target.Effects.Where(e => e.Id != effect.Id), effect with { SourceId = source, NeedsConcentration = action.NeedsConcentration }] });
        }
    }

    private static void Leave(CommandContext context, string characterId)
    {
        var character = context.RequireOwnCharacter(characterId);
        if (character.Status != CharacterStatus.Draft && !context.Actor.IsDungeonMaster)
        {
            throw new RuleException("Only your Dungeon Master can free this character now.");
        }

        context.Put(character with { MemberId = null });
        HeroChangeCommands.Forget(context, character.Id);
        context.Label = $"Leave {character.Name}";
    }

    private static void Give(CommandContext context, HandOver give)
    {
        var receiver = context.Require<Character>(give.ToId);
        if (!receiver.IsActive || receiver.Id == give.FromId)
        {
            throw new RuleException("Choose another hero.");
        }

        var item = give.Item with { Id = Ids.New(), IsEquipped = false, Quantity = Math.Clamp(give.Item.Quantity, 1, 999) };
        if (give.FromId is null)
        {
            context.RequireDungeonMaster();
        }
        else
        {
            var giver = context.RequireOwnCharacter(give.FromId);
            var owned = giver.Inventory.FirstOrDefault(i => i.Id == give.Item.Id) ?? throw new RuleException("This no longer exists.");
            var quantity = Math.Min(item.Quantity, owned.Quantity);
            item = owned with { Id = item.Id, IsEquipped = false, Quantity = quantity };
            context.Put(giver with { Inventory = [.. giver.Inventory.Select(i => i.Id == owned.Id ? i with { Quantity = i.Quantity - quantity } : i).Where(i => i.Id != owned.Id || i.Quantity > 0)] });
        }

        var known = receiver.Inventory.FirstOrDefault(i => i.ItemId == item.ItemId && i.Name == item.Name && i.Notes == item.Notes && i.Powers.Count == 0 && item.Powers.Count == 0);
        context.Put(receiver with
        {
            Inventory = known is null ? [.. receiver.Inventory, item] : [.. receiver.Inventory.Select(i => i.Id == known.Id ? i with { Quantity = i.Quantity + item.Quantity } : i)],
        });
        var things = item.Quantity == 1 ? BaggageChange.NameOf(item, context.Pack) : string.Create(CultureInfo.InvariantCulture, $"{item.Quantity} × {BaggageChange.NameOf(item, context.Pack)}");
        if (context.Find<Character>(give.FromId) is { } from)
        {
            context.Log(LogKind.Character, $"{from.Name} gives {receiver.Name}: {things}.", [from.Id, receiver.Id]);
        }
        else
        {
            context.Log(LogKind.Character, $"{receiver.Name} receives: {things}.", [receiver.Id]);
        }

        context.Label = $"Hand over {BaggageChange.NameOf(item, context.Pack)}";
    }

    private static void Use(CommandContext context, UseAbility use)
    {
        var user = context.RequireOwnCharacter(use.CharacterId);
        var action = context.Sheet(user).Actions.FirstOrDefault(a => a.Id == use.ActionId) ?? throw new RuleException("This action does not exist.");
        RequireReady(context, user, action);
        var level = Expenses.LevelFor(context, user.Id, action, use.SpellLevel);
        Expenses.Require(context, user.Id, action, level);
        var targets = TargetsFor(context, user, action, use.TargetIds);
        if (action.Healing is not null && targets.TrueForAll(t => t.HitPoints >= context.Sheet(t).MaxHitPoints))
        {
            throw new RuleException("Nobody here needs healing.");
        }

        Expenses.Spend(context, user.Id, action, level);
        var audience = targets.Select(t => t.Id).Append(user.Id).Distinct().ToList();
        context.Log(LogKind.Character, action.UsedBy(user.Name), audience);
        Heal(context, user, action, targets, level);
        Fortify(context, user, action, targets, level);
        Relieve(context, action, targets);
        Lay(context, user, action, targets);
        context.Label = $"{user.Name}: {action.Name}";
    }

    private static void RequireReady(CommandContext context, Character user, ActionDefinition action)
    {
        if (!context.Actor.IsDungeonMaster && user.Status != CharacterStatus.Approved)
        {
            throw new RuleException("Your Dungeon Master has to approve this character first.");
        }

        if (user.HitPoints <= 0)
        {
            throw new RuleException($"{user.Name} cannot act right now.");
        }

        if (context.All<Battle>().Any(b => b.Status is BattleStatus.Initiative or BattleStatus.Running && b.Combatants.Any(c => c.CharacterId == user.Id)))
        {
            throw new RuleException("A battle is going on. Use it there.");
        }

        if (action.IsForRests)
        {
            throw new RuleException($"{action.Name} works by itself during a short rest.");
        }

        if (action is { IsAttack: true, IsSpell: false } or { GrantsAction: true } or { Trigger: not null } || (action.Healing is null && action.Effect is { EndsWithBattle: true }))
        {
            throw new RuleException($"{action.Name} only helps in a battle.");
        }
    }

    private static List<Character> TargetsFor(CommandContext context, Character user, ActionDefinition action, IReadOnlyList<string> targetIds)
    {
        var limit = action.Area is null ? Math.Max(1, action.MaxTargets) : int.MaxValue;
        return action.IsSelfOnly || targetIds.Count == 0
            ? [user]
            : [.. targetIds.Distinct().Take(limit).Select(context.Require<Character>).Where(c => c.IsActive)];
    }

    private static void Heal(CommandContext context, Character user, ActionDefinition action, IReadOnlyList<Character> targets, int level)
    {
        if (action.Healing is not { } healing)
        {
            return;
        }

        var roll = BattleTurn.WithHigherLevel(action, healing, level, true).Roll(context.Dice);
        context.Throw(roll, user.Name, action.Name, user.Id);
        foreach (var target in targets.Select(t => context.Require<Character>(t.Id)))
        {
            var healed = target.WithHitPoints(Math.Min(context.Sheet(target).MaxHitPoints, target.HitPoints + Math.Max(0, roll.Total)));
            context.Put(healed);
            context.Log(LogKind.Character, $"{target.Name} regains {Quantity.Of(healed.HitPoints - target.HitPoints, "hit point")}.", [target.Id, user.Id], roll: roll);
        }
    }

    private static void Fortify(CommandContext context, Character user, ActionDefinition action, IReadOnlyList<Character> targets, int level)
    {
        if (action.TemporaryHitPoints is not { } extra)
        {
            return;
        }

        var roll = BattleTurn.WithHigherLevel(action, extra, level, true).Roll(context.Dice);
        foreach (var target in targets.Select(t => context.Require<Character>(t.Id)))
        {
            context.Put(target with { TemporaryHitPoints = Math.Max(target.TemporaryHitPoints, roll.Total) });
            context.Log(LogKind.Character, $"{target.Name} gains {Quantity.Of(roll.Total, "temporary hit point")}.", [target.Id, user.Id], roll: roll);
        }
    }

    private static void Relieve(CommandContext context, ActionDefinition action, IReadOnlyList<Character> targets)
    {
        foreach (var target in targets.Select(t => context.Require<Character>(t.Id)).Where(t => t.Conditions.Intersect(action.EndsConditions).Any()))
        {
            var ended = target.Conditions.Intersect(action.EndsConditions).ToList();
            context.Put(target with { Conditions = [.. target.Conditions.Except(ended)] });
            context.Log(LogKind.Character, $"{target.Name} is no longer {string.Join(", ", ended)}.", [target.Id]);
        }
    }

    private static void Rest(CommandContext context, TakeRest rest)
    {
        context.RequireDungeonMaster();
        var isLong = rest.Kind == RestKind.LongRest;
        foreach (var character in rest.CharacterIds.Select(context.Require<Character>).ToList())
        {
            var sheet = context.Sheet(character);
            var kept = character.ResourcesUsed.Where(u => !isLong && sheet.Resources.Any(r => r.Id == u.Key && r.Recovery == RestKind.LongRest)).ToDictionary(u => u.Key, u => u.Value);
            var rested = character with { ResourcesUsed = kept };
            if (isLong)
            {
                rested = rested.WithHitPoints(sheet.MaxHitPoints) with
                {
                    TemporaryHitPoints = 0,
                    SlotsUsed = [],
                    HitDiceUsed = Math.Max(0, character.HitDiceUsed - Math.Max(1, character.Level / 2)),
                    Conditions = PassingConditions.AfterLongRest(character.Conditions),
                    Effects = [],
                };
            }
            else if (sheet.Class?.RecoversSlotsOnShortRest == true)
            {
                rested = rested with { SlotsUsed = [] };
            }

            context.Log(LogKind.Character, $"{character.Name} finishes a {(isLong ? "long" : "short")} rest.", [character.Id]);
            context.Put(isLong ? rested : RecoverSlots(context, rested, sheet));
        }

        context.Signal(new TableSignal { Kind = SignalKind.Rest, Amount = isLong ? 1 : 0, CharacterIds = rest.CharacterIds });
        context.Label = "Rest";
    }

    private static Character RecoverSlots(CommandContext context, Character character, CharacterSheet sheet)
    {
        var resource = sheet.FeatureEffects.Select(e => e.RecoversSlotsWith).OfType<string>().Select(id => sheet.Resources.FirstOrDefault(r => r.Id == id)).FirstOrDefault(r => r is { Left: > 0 });
        if (resource is null)
        {
            return character;
        }

        var budget = (character.Level + 1) / 2;
        var used = character.SlotsUsed.ToList();
        var recovered = new List<int>();
        for (var level = Math.Min(HighestRecoveredSlot, used.Count); level > 0; level--)
        {
            while (used[level - 1] > 0 && level <= budget)
            {
                used[level - 1]--;
                budget -= level;
                recovered.Add(level);
            }
        }

        if (recovered.Count == 0)
        {
            return character;
        }

        context.Log(LogKind.Character, $"{character.Name} recovers spell slots of level {string.Join(", ", recovered.Select(l => l.ToString(CultureInfo.InvariantCulture)))}.", [character.Id]);
        return character.WithUsed(resource.Id, 1) with { SlotsUsed = used };
    }
}
