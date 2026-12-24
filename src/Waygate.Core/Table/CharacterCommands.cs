using System.Globalization;
using Waygate.Core.Campaigns;
using Waygate.Core.Characters;
using Waygate.Core.Dice;
using Waygate.Core.Rules;

namespace Waygate.Core.Table;

internal static class CharacterCommands
{
    private const int MaxNameLength = 120;

    private static readonly DiceExpression AbilityRoll = DiceExpression.Parse("4d6kh3");

    public static bool TryHandle(CommandContext context, Command command)
    {
        switch (command)
        {
            case ClaimCharacter claim: Claim(context, claim); break;
            case RollAbilityScores roll: RollScores(context, roll.CharacterId); break;
            case SaveCharacter save: Save(context, save.Character); break;
            case SubmitCharacter submit: Submit(context, submit.CharacterId); break;
            case ReviewCharacter review: Review(context, review); break;
            case GrantLevel grant: Grant(context, grant.CharacterIds); break;
            case RollHitPoints roll: RollHitPoints(context, roll.CharacterId); break;
            case TrackCharacter track: Track(context, track); break;
            case TakeRest rest: Rest(context, rest); break;
            default: return false;
        }

        return true;
    }

    private static void Claim(CommandContext context, ClaimCharacter claim)
    {
        var character = context.Require<Character>(claim.CharacterId);
        if (context.Actor.IsDungeonMaster)
        {
            context.Put(character with { MemberId = claim.MemberId });
        }
        else if (character.MemberId is not null || !character.IsActive)
        {
            throw new RuleException("This character is already taken.");
        }
        else
        {
            context.Put(character with { MemberId = context.Actor.MemberId });
        }

        context.Label = $"Choose {character.Name}";
    }

    private static void RollScores(CommandContext context, string characterId)
    {
        var character = context.RequireOwnCharacter(characterId);
        RequireEditable(context, character);
        if (character.RolledScores.Count > 0 && !context.Actor.IsDungeonMaster)
        {
            throw new RuleException("The scores are already rolled. Ask your Dungeon Master for another try.");
        }

        var rolls = Enumerable.Range(0, 6).Select(_ => AbilityRoll.Roll(context.Dice)).ToList();
        foreach (var roll in rolls)
        {
            context.Throw(roll, character.Name, "Ability score", character.Id);
        }

        var scores = rolls.Select(r => r.Total).OrderDescending().ToList();
        context.Put(character with { RolledScores = scores, BaseAbilities = new AbilityScores(scores[0], scores[1], scores[2], scores[3], scores[4], scores[5]) });
        context.Log(LogKind.Character, $"{character.Name} rolled ability scores: {string.Join(", ", scores)}.", [character.Id]);
        context.Label = "Roll ability scores";
    }

    private static void Save(CommandContext context, Character edited)
    {
        var known = context.RequireOwnCharacter(edited.Id);
        context.Put(context.Actor.IsDungeonMaster ? edited : Merge(context, known, edited));
        context.Label = $"Edit {known.Name}";
    }

    // The player's copy is redacted and may be modified, so only what players may write is taken from it.
    private static Character Merge(CommandContext context, Character known, Character edited)
    {
        var view = context.ViewOfPlayer();
        if (edited.PortraitId is { } picture && picture != known.PortraitId && !view.MayUsePicture(picture))
        {
            throw new RuleException("Upload a portrait or choose a picture you were shown.");
        }

        var names = view.Restore([.. known.Inventory.Select(i => i.Name)], [.. edited.Inventory.Select(i => i.Name)]);
        var notes = view.Restore([.. known.Inventory.Select(i => i.Notes)], [.. edited.Inventory.Select(i => i.Notes)]);
        var written = known with
        {
            Inventory = [.. edited.Inventory.Select((item, i) => item with { Name = names[i], Notes = notes[i] })],
            Gold = edited.Gold,
            PortraitId = edited.PortraitId,
            Appearance = view.Restore(known.Appearance, edited.Appearance),
            Backstory = view.Restore(known.Backstory, edited.Backstory),
            Personality = view.Restore(known.Personality, edited.Personality),
            Weaknesses = view.Restore(known.Weaknesses, edited.Weaknesses),
        };
        if (known.Status is not (CharacterStatus.Draft or CharacterStatus.ChangesRequested))
        {
            return written;
        }

        return written with
        {
            Name = TableCommands.Limit(edited.Name, MaxNameLength),
            SpeciesId = edited.SpeciesId,
            ClassId = edited.ClassId,
            SubclassId = edited.SubclassId,
            BackgroundId = edited.BackgroundId,
            BaseAbilities = edited.BaseAbilities,
            FreeSpeciesBonuses = edited.FreeSpeciesBonuses,
            Improvements = edited.Improvements,
            SkillIds = edited.SkillIds,
            ExpertiseIds = edited.ExpertiseIds,
            FeatIds = edited.FeatIds,
            SpellIds = edited.SpellIds,
            PowerIds = edited.PowerIds,
            Comments = MergeReplies(view, known, edited),
        };
    }

    private static List<ReviewComment> MergeReplies(PlayerView view, Character known, Character edited) =>
    [
        .. known.Comments.Select(c => edited.Comments.FirstOrDefault(e => e.Id == c.Id) is { } answer ? c with { Reply = view.Restore(c.Reply, answer.Reply), IsResolved = answer.IsResolved } : c),
    ];

    private static void Submit(CommandContext context, string characterId)
    {
        var character = context.RequireOwnCharacter(characterId);
        RequireEditable(context, character);
        if (string.IsNullOrWhiteSpace(character.Name) || character.SpeciesId is null || character.ClassId is null)
        {
            throw new RuleException("Choose at least a name, an origin and a class first.");
        }

        if (character.Comments.Any(c => !c.IsResolved))
        {
            throw new RuleException("Resolve the open comments first.");
        }

        context.Put(character with { Status = CharacterStatus.Submitted });
        context.Log(LogKind.Character, $"{character.Name} is ready for review.", [character.Id]);
        context.Label = $"Submit {character.Name}";
    }

    private static void Review(CommandContext context, ReviewCharacter review)
    {
        context.RequireDungeonMaster();
        var character = context.Require<Character>(review.CharacterId);
        var comments = character.Comments.Concat(review.NewComments).ToList();
        if (!review.IsApproved)
        {
            context.Put(character with { Status = CharacterStatus.ChangesRequested, Comments = comments });
            context.Log(LogKind.Character, $"The Dungeon Master commented on {character.Name}.", [character.Id]);
            context.Label = $"Comment on {character.Name}";
            return;
        }

        var approved = character with { Status = CharacterStatus.Approved, Comments = comments };
        var maximum = context.Sheet(approved).MaxHitPoints;
        var isNew = approved.HitPoints <= 0 || approved.Level == 1;
        context.Put(approved with { HitPoints = isNew ? maximum : Math.Min(maximum, approved.HitPoints + Gained(context, approved)) });
        context.Log(LogKind.Character, $"{character.Name} is approved.", [character.Id]);
        context.Label = $"Approve {character.Name}";
    }

    private static int Gained(CommandContext context, Character character) =>
        character.Level < 2 ? 0 : context.Sheet(character).MaxHitPoints - context.Sheet(character with { Level = character.Level - 1 }).MaxHitPoints;

    private static void Grant(CommandContext context, IReadOnlyList<string> characterIds)
    {
        context.RequireDungeonMaster();
        foreach (var character in characterIds.Select(context.Require<Character>).Where(c => c.Level < 20))
        {
            context.Put(character with { Level = character.Level + 1, Status = CharacterStatus.ChangesRequested });
            context.Signal(new TableSignal { Kind = SignalKind.LevelUp, Text = character.Name, Amount = character.Level + 1, CharacterIds = [character.Id] });
            context.Log(LogKind.Character, string.Create(CultureInfo.InvariantCulture, $"{character.Name} reaches level {character.Level + 1}!"), [character.Id]);
        }

        context.Label = "Level up";
    }

    private static void RollHitPoints(CommandContext context, string characterId)
    {
        var character = context.RequireOwnCharacter(characterId);
        RequireEditable(context, character);
        if (character.HitPointRolls.Count >= character.Level - 1)
        {
            throw new RuleException("All hit points for this level are rolled.");
        }

        var roll = new DiceExpression([new DiceTerm(1, context.Pack.FindClass(character.ClassId)?.HitDie ?? 8, 0, false)], 0).Roll(context.Dice);
        context.Throw(roll, character.Name, "Hit points", character.Id);
        context.Put(character with { HitPointRolls = [.. character.HitPointRolls, roll.Total] });
        context.Log(LogKind.Character, string.Create(CultureInfo.InvariantCulture, $"{character.Name} rolled {roll.Total} for hit points."), [character.Id], roll: roll);
        context.Label = "Roll hit points";
    }

    private static void Track(CommandContext context, TrackCharacter track)
    {
        var character = context.RequireOwnCharacter(track.CharacterId);
        var maximum = context.Sheet(character).MaxHitPoints;
        var healed = character.WithHitPoints(Math.Clamp(track.HitPoints ?? character.HitPoints, 0, Math.Max(maximum, character.HitPoints)));
        var changed = healed with
        {
            TemporaryHitPoints = Math.Clamp(track.TemporaryHitPoints ?? character.TemporaryHitPoints, 0, 999),
            SlotsUsed = track.SlotsUsed is { } slots ? [.. slots.Take(9).Select(s => Math.Clamp(s, 0, 20))] : character.SlotsUsed,
            ResourcesUsed = track.ResourcesUsed is { } used ? ResourcesWithin(context, character, used) : character.ResourcesUsed,
            Conditions = track.Conditions ?? healed.Conditions,
            HitDiceUsed = Math.Clamp(track.HitDiceUsed ?? character.HitDiceUsed, 0, character.Level),
        };
        context.Put(changed);
        if (changed.HitPoints != character.HitPoints)
        {
            context.Log(LogKind.Character, string.Create(CultureInfo.InvariantCulture, $"{character.Name}: hit points {character.HitPoints} → {changed.HitPoints}"), [character.Id]);
        }

        context.Label = $"Track {character.Name}";
    }

    private static IReadOnlyDictionary<string, int> ResourcesWithin(CommandContext context, Character character, IReadOnlyDictionary<string, int> used) =>
        context.Actor.IsDungeonMaster
            ? used
            : context.Sheet(character).Resources.Where(r => used.ContainsKey(r.Id)).ToDictionary(r => r.Id, r => Math.Clamp(used[r.Id], 0, r.Maximum));

    private static void Rest(CommandContext context, TakeRest rest)
    {
        context.RequireDungeonMaster();
        foreach (var character in rest.CharacterIds.Select(context.Require<Character>).ToList())
        {
            var sheet = context.Sheet(character);
            var isLong = rest.Kind == RestKind.LongRest;
            var kept = character.ResourcesUsed.Where(u => !isLong && sheet.Resources.Any(r => r.Id == u.Key && r.Recovery == RestKind.LongRest)).ToDictionary(u => u.Key, u => u.Value);
            var rested = character with { ResourcesUsed = kept };
            if (isLong)
            {
                rested = rested.WithHitPoints(sheet.MaxHitPoints) with { TemporaryHitPoints = 0, SlotsUsed = [], HitDiceUsed = Math.Max(0, character.HitDiceUsed - Math.Max(1, character.Level / 2)) };
            }

            context.Put(rested);
            context.Log(LogKind.Character, $"{character.Name} finishes a {(isLong ? "long" : "short")} rest.", [character.Id]);
        }

        context.Signal(new TableSignal { Kind = SignalKind.Rest, Amount = rest.Kind == RestKind.LongRest ? 1 : 0, CharacterIds = rest.CharacterIds });
        context.Label = "Rest";
    }

    private static void RequireEditable(CommandContext context, Character character)
    {
        if (!context.Actor.IsDungeonMaster && character.Status is CharacterStatus.Submitted or CharacterStatus.Approved)
        {
            throw new RuleException(character.Status == CharacterStatus.Submitted ? "The Dungeon Master is reviewing this character." : "This character is already approved.");
        }
    }
}
