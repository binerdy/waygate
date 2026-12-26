using Waygate.Core.Campaigns;
using Waygate.Core.Characters;

namespace Waygate.Core.Table;

internal static class HeroChangeCommands
{
    public static bool TryHandle(CommandContext context, Command command)
    {
        switch (command)
        {
            case SaveHeroChange save: Save(context, save.Change); break;
            case DropHeroChange drop: Drop(context, drop.CharacterId); break;
            case ReviewHeroChange review: Review(context, review); break;
            default: return false;
        }

        return true;
    }

    // A change belongs to the player who made it, not to whoever plays the hero next.
    public static void Forget(CommandContext context, string characterId)
    {
        if (context.Find<HeroChange>(HeroChange.IdOf(characterId)) is { } change)
        {
            context.Remove(change.Id);
        }

        ForgetSeen(context, characterId);
    }

    public static void ForgetSeen(CommandContext context, string characterId)
    {
        if (context.Find<SeenHero>(SeenHero.IdOf(characterId)) is { } seen)
        {
            context.Remove(seen.Id);
        }
    }

    private static HeroChange Require(CommandContext context, string characterId) =>
        context.Find<HeroChange>(HeroChange.IdOf(characterId)) ?? throw new RuleException("There are no changes to this character any more.");

    // The change is moved onto the hero as it is now, so later edits are compared with what the player sees.
    private static void Save(CommandContext context, HeroChange sent)
    {
        var hero = context.RequireOwnCharacter(sent.CharacterId);
        if (context.Actor.IsDungeonMaster)
        {
            throw new RuleException("You can edit the character itself.");
        }

        if (!HeroChange.IsFor(hero))
        {
            throw new RuleException("This character is not in play yet. Edit it directly.");
        }

        var known = context.Find<HeroChange>(HeroChange.IdOf(hero.Id));
        var written = CharacterCommands.Written(context, known?.Edited ?? hero, hero, sent.Edited);
        var edited = HeroMerge.Apply(hero, sent.Base, sent.Edited, written) with { Comments = known is null ? [] : CharacterCommands.MergeReplies(context.ViewOfPlayer(), known.Edited, sent.Edited) };
        edited = CharacterCommands.WithinLimits(context, hero, edited) with { Name = TableCommands.Limit(edited.Name, CharacterCommands.MaxNameLength) };
        var isSent = sent.Status == CharacterStatus.Submitted;
        if (isSent && HeroComparison.Between(hero, edited, context.Pack, true).Count == 0)
        {
            throw new RuleException("Nothing is different from the character in play.");
        }

        context.Put(new HeroChange
        {
            Id = HeroChange.IdOf(hero.Id),
            CharacterId = hero.Id,
            Status = isSent ? CharacterStatus.Submitted : CharacterStatus.Draft,
            Version = (known?.Version ?? 0) + 1,
            Base = hero,
            Edited = edited,
        });
        if (isSent && known is not { IsWaiting: true })
        {
            context.Log(LogKind.Character, $"{hero.Name}: changes are waiting for the Dungeon Master.", [hero.Id]);
        }

        context.Label = $"Changes to {hero.Name}";
        context.IsUndoable = false;
    }

    private static void Drop(CommandContext context, string characterId)
    {
        var hero = context.RequireOwnCharacter(characterId);
        context.Remove(Require(context, hero.Id).Id);
        if (context.Actor.IsDungeonMaster)
        {
            context.Log(LogKind.Character, $"{hero.Name}: the Dungeon Master declined the changes.", [hero.Id]);
        }

        context.Label = $"Drop the changes to {hero.Name}";
    }

    private static void Review(CommandContext context, ReviewHeroChange review)
    {
        context.RequireDungeonMaster();
        var hero = context.Require<Character>(review.CharacterId);
        var change = Require(context, hero.Id);
        if (change.Version != review.Version || !change.IsWaiting)
        {
            throw new RuleException("The player has just changed something. Have another look.");
        }

        if (!review.IsApproved)
        {
            context.Put(change with { Status = CharacterStatus.ChangesRequested, Edited = change.Edited with { Comments = [.. change.Edited.Comments, .. review.NewComments] } });
            context.Log(LogKind.Character, $"The Dungeon Master commented on the changes to {hero.Name}.", [hero.Id]);
            context.Label = $"Comment on the changes to {hero.Name}";
            return;
        }

        var changed = CharacterCommands.Grow(context, hero, change.ApplyTo(hero));
        context.Put(changed with { HitPoints = Math.Min(changed.HitPoints, context.Sheet(changed).MaxHitPoints) });
        context.Remove(change.Id);
        context.Log(LogKind.Character, $"{changed.Name}: the changes are approved.", [hero.Id]);
        context.Label = $"Approve the changes to {hero.Name}";
    }
}
