using System.Globalization;
using Waygate.Core.Campaigns;
using Waygate.Core.Characters;
using Waygate.Core.Dice;
using Waygate.Core.Rules;

namespace Waygate.Core.Table;

internal static class CharacterCommands
{
    public const int MaxNameLength = 120;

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
            case RollHitPoints roll: RollHitPoints(context, roll); break;
            case TrackCharacter track: Track(context, track); break;
            default: return false;
        }

        return true;
    }

    // Everything a player may always write, with the references their copy could not show put back.
    public static Character Written(CommandContext context, Character original, Character known, Character edited)
    {
        var view = context.ViewOfPlayer();
        if (edited.PortraitId is { } picture && picture != known.PortraitId && picture != original.PortraitId && !view.MayUsePicture(picture))
        {
            throw new RuleException("Upload a portrait or choose a picture you were shown.");
        }

        var names = view.Restore([.. original.Inventory.Select(i => i.Name)], [.. edited.Inventory.Select(i => i.Name)]);
        var notes = view.Restore([.. original.Inventory.Select(i => i.Notes)], [.. edited.Inventory.Select(i => i.Notes)]);
        return known with
        {
            Inventory = [.. edited.Inventory.Select((item, i) => item with { Name = names[i], Notes = notes[i], Powers = known.Inventory.FirstOrDefault(k => k.Id == item.Id)?.Powers ?? [] })],
            Gold = edited.Gold,
            PortraitId = edited.PortraitId,
            Appearance = view.Restore(original.Appearance, edited.Appearance),
            Backstory = view.Restore(original.Backstory, edited.Backstory),
            Personality = view.Restore(original.Personality, edited.Personality),
            Weaknesses = view.Restore(original.Weaknesses, edited.Weaknesses),
        };
    }

    public static List<ReviewComment> MergeReplies(PlayerView view, Character known, Character edited) =>
    [
        .. known.Comments.Select(c => edited.Comments.FirstOrDefault(e => e.Id == c.Id) is { } answer ? c with { Reply = view.Restore(c.Reply, answer.Reply), IsResolved = answer.IsResolved } : c),
    ];

    // More hit points at most are more hit points now, except for whoever lies on the ground.
    public static Character Grow(CommandContext context, Character before, Character after)
    {
        var gained = context.Sheet(after).MaxHitPoints - context.Sheet(before).MaxHitPoints;
        return before is { IsSettled: true, HitPoints: > 0 } && after.HitPoints > 0 ? after with { HitPoints = Math.Max(1, after.HitPoints + gained) } : after;
    }

    public static Character WithinLimits(CommandContext context, Character known, Character tracked)
    {
        var sheet = context.Sheet(tracked);
        return tracked with
        {
            HitPoints = Math.Clamp(tracked.HitPoints, 0, Math.Max(sheet.MaxHitPoints, known.HitPoints)),
            TemporaryHitPoints = Math.Clamp(tracked.TemporaryHitPoints, 0, 999),
            SlotsUsed = [.. tracked.SlotsUsed.Take(9).Select(s => Math.Clamp(s, 0, 20))],
            ResourcesUsed = context.Actor.IsDungeonMaster ? tracked.ResourcesUsed : ResourcesWithin(sheet, known, tracked.ResourcesUsed),
            HitDiceUsed = Math.Clamp(tracked.HitDiceUsed, 0, tracked.Level),
        };
    }

    private static void Claim(CommandContext context, ClaimCharacter claim)
    {
        var character = context.Require<Character>(claim.CharacterId);
        if (context.Actor.IsDungeonMaster)
        {
            context.Put(character with { MemberId = claim.MemberId });
            if (character.MemberId != claim.MemberId)
            {
                HeroChangeCommands.Forget(context, character.Id);
            }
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
        var saved = context.Actor.IsDungeonMaster ? edited : Grow(context, known, Merge(context, known, edited));
        context.Put(saved);
        if (context.Actor.IsDungeonMaster && saved.Status == CharacterStatus.ChangesRequested && known.Status is CharacterStatus.Submitted or CharacterStatus.Approved)
        {
            context.Put(SeenHero.Of(saved));
        }

        if (!context.Actor.IsDungeonMaster && known.IsSettled && BaggageChange.Between(known, saved, context.Pack) is { Length: > 0 } change)
        {
            context.Log(LogKind.Character, $"{known.Name}, belongings: {change}.", [known.Id]);
        }

        context.Label = $"Edit {known.Name}";
    }

    // The player's copy is redacted and may be modified, so only what players may write is taken from it.
    private static Character Merge(CommandContext context, Character known, Character edited)
    {
        var written = Written(context, known, known, edited);
        if (known.Status is not (CharacterStatus.Draft or CharacterStatus.ChangesRequested))
        {
            return written;
        }

        var chosen = known.IsSettled
            ? written with { SubclassId = known.SubclassId ?? edited.SubclassId }
            : written with
            {
                SpeciesId = edited.SpeciesId,
                ClassId = edited.ClassId,
                SubclassId = edited.SubclassId,
                BackgroundId = edited.BackgroundId,
                BaseAbilities = edited.BaseAbilities,
                FreeSpeciesBonuses = edited.FreeSpeciesBonuses,
            };
        return chosen with
        {
            Name = TableCommands.Limit(edited.Name, MaxNameLength),
            Improvements = edited.Improvements,
            SkillIds = edited.SkillIds,
            ChoiceIds = edited.ChoiceIds,
            ExpertiseIds = edited.ExpertiseIds,
            FeatIds = edited.FeatIds,
            SpellIds = edited.SpellIds,
            PowerIds = edited.PowerIds,
            Comments = MergeReplies(context.ViewOfPlayer(), known, edited),
        };
    }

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
            context.Put(SeenHero.Of(character));
            context.Log(LogKind.Character, $"The Dungeon Master commented on {character.Name}.", [character.Id]);
            context.Label = $"Comment on {character.Name}";
            return;
        }

        var approved = character with { Status = CharacterStatus.Approved, Comments = comments, IsSettled = true };
        var maximum = context.Sheet(approved).MaxHitPoints;
        var isNew = !character.IsSettled && (approved.HitPoints <= 0 || approved.Level == 1);
        context.Put(approved with { HitPoints = isNew ? maximum : Math.Min(maximum, approved.HitPoints) });
        HeroChangeCommands.ForgetSeen(context, character.Id);
        context.Log(LogKind.Character, $"{character.Name} is approved.", [character.Id]);
        context.Label = $"Approve {character.Name}";
    }

    private static void Grant(CommandContext context, IReadOnlyList<string> characterIds)
    {
        context.RequireDungeonMaster();
        foreach (var character in characterIds.Select(context.Require<Character>).Where(c => c.Level < 20))
        {
            var known = character with { IsSettled = character.IsSettled || character.Status == CharacterStatus.Approved };
            if (known.IsSettled && context.Find<SeenHero>(SeenHero.IdOf(character.Id)) is null)
            {
                context.Put(SeenHero.Of(character));
            }

            context.Put(Grow(context, known, known with { Level = known.Level + 1, Status = CharacterStatus.ChangesRequested }));
            context.Signal(new TableSignal { Kind = SignalKind.LevelUp, Text = character.Name, Amount = character.Level + 1, CharacterIds = [character.Id] });
            context.Log(LogKind.Character, string.Create(CultureInfo.InvariantCulture, $"{character.Name} reaches level {character.Level + 1}!"), [character.Id]);
        }

        context.Label = "Level up";
    }

    private static void RollHitPoints(CommandContext context, RollHitPoints command)
    {
        var character = context.RequireOwnCharacter(command.CharacterId);
        RequireEditable(context, character);
        if (character.HitPointRolls.Count >= character.Level - 1)
        {
            throw new RuleException("All hit points for this level are rolled.");
        }

        var die = context.Pack.FindClass(character.ClassId)?.HitDie ?? 8;
        context.Label = "Hit points of a level";
        if (command.TakesAverage)
        {
            context.Put(character with { HitPointRolls = [.. character.HitPointRolls, (die / 2) + 1] });
            return;
        }

        var roll = new DiceExpression([new DiceTerm(1, die, 0, false)], 0).Roll(context.Dice);
        context.Throw(roll, character.Name, "Hit points", character.Id);
        context.Put(Grow(context, character, character with { HitPointRolls = [.. character.HitPointRolls, roll.Total] }));
        context.Log(LogKind.Character, string.Create(CultureInfo.InvariantCulture, $"{character.Name} rolled {roll.Total} for hit points."), [character.Id], roll: roll);
    }

    private static void Track(CommandContext context, TrackCharacter track)
    {
        var character = context.RequireOwnCharacter(track.CharacterId);
        var healed = character.WithHitPoints(track.HitPoints ?? character.HitPoints);
        var changed = WithinLimits(context, character, healed with
        {
            TemporaryHitPoints = track.TemporaryHitPoints ?? character.TemporaryHitPoints,
            SlotsUsed = track.SlotsUsed ?? character.SlotsUsed,
            ResourcesUsed = track.ResourcesUsed ?? character.ResourcesUsed,
            Conditions = track.Conditions ?? healed.Conditions,
            HitDiceUsed = track.HitDiceUsed ?? character.HitDiceUsed,
        });
        context.Put(changed);
        if (changed.HitPoints != character.HitPoints)
        {
            context.Log(LogKind.Character, string.Create(CultureInfo.InvariantCulture, $"{character.Name}: hit points {character.HitPoints} → {changed.HitPoints}"), [character.Id]);
        }

        context.Label = $"Track {character.Name}";
    }

    private static Dictionary<string, int> ResourcesWithin(CharacterSheet sheet, Character known, IReadOnlyDictionary<string, int> used)
    {
        var limits = sheet.Resources.ToDictionary(r => r.Id, r => r.Maximum);
        bool IsUntouched(string id, int amount) => known.ResourcesUsed.TryGetValue(id, out var before) && before == amount;
        return used.Where(u => limits.ContainsKey(u.Key) || IsUntouched(u.Key, u.Value)).ToDictionary(u => u.Key, u => IsUntouched(u.Key, u.Value) ? u.Value : Math.Clamp(u.Value, 0, limits[u.Key]));
    }

    private static void RequireEditable(CommandContext context, Character character)
    {
        if (!context.Actor.IsDungeonMaster && character.Status is CharacterStatus.Submitted or CharacterStatus.Approved)
        {
            throw new RuleException(character.Status == CharacterStatus.Submitted ? "The Dungeon Master is reviewing this character." : "This character is already approved.");
        }
    }
}
