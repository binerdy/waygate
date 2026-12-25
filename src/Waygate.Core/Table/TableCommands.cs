using System.Globalization;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Dice;

namespace Waygate.Core.Table;

internal static class TableCommands
{
    private const int MaxTextLength = 50_000;

    public static bool TryHandle(CommandContext context, Command command)
    {
        switch (command)
        {
            case PutDocument put: Put(context, put); break;
            case RemoveDocument remove: Remove(context, remove.DocumentId); break;
            case EditOnDisk edit: TakeOver(context, edit); break;
            case RegisterMember register: Register(context, register); break;
            case IntroduceDungeonMaster introduce: Introduce(context, introduce); break;
            case ApproveMember approve: Approve(context, approve); break;
            case ChooseDiceSkin choose: ChooseSkin(context, choose); break;
            case SetUnlocks unlock: Unlock(context, unlock); break;
            case ShowScene show: Show(context, show); break;
            case CallCheck call: Call(context, call.Check); break;
            case RollCheck roll: Roll(context, roll); break;
            case OverrideCheck change: Override(context, change); break;
            case CloseCheck close: Close(context, close.CheckId); break;
            case RollDice free: RollFree(context, free); break;
            case TellStory tell: Tell(context, tell); break;
            case SaveNote save: Save(context, save.Note); break;
            case RemoveNote remove: RemoveNote(context, remove.NoteId); break;
            default: return false;
        }

        return true;
    }

    public static string Limit(string text, int length) => text.Length <= length ? text : text[..length];

    private static void TakeOver(CommandContext context, EditOnDisk edit)
    {
        context.RequireDungeonMaster();
        foreach (var document in edit.Changed)
        {
            context.Put(document);
        }

        foreach (var id in edit.Removed)
        {
            context.Remove(id);
        }

        context.Label = "Edit files";
    }

    private static void Put(CommandContext context, PutDocument put)
    {
        context.RequireDungeonMaster();
        if (put.Document is Member)
        {
            throw new RuleException("Members are managed through the player list.");
        }

        context.IsUndoable = !IsUpload(put.Document, context.Find<Picture>(put.Document.Id));
        context.Put(put.Document);
        context.CreatedId = put.Document.Id;
        context.Label = put.Label;
    }

    private static bool IsUpload(Document document, Picture? known) =>
        document is Picture picture && (known is null ? picture.MemberId is not null : picture.OtherMemberIds.Count > known.OtherMemberIds.Count);

    private static void Remove(CommandContext context, string id)
    {
        context.RequireDungeonMaster();
        var document = context.Require<Document>(id);
        if (document is CampaignInfo)
        {
            throw new RuleException("The campaign itself cannot be removed here.");
        }

        context.Remove(id);
        foreach (var entry in context.All<CatalogEntry>().Where(e => e.ParentId == id || e.Relations.Any(r => r.TargetId == id)).ToList())
        {
            context.Put(entry with { ParentId = entry.ParentId == id ? null : entry.ParentId, Relations = [.. entry.Relations.Where(r => r.TargetId != id)] });
        }

        if (context.Find<Scene>(Scene.FixedId) is { } scene && scene.TargetId == id)
        {
            context.Put(new Scene());
        }

        context.Label = "Remove";
    }

    private static void Register(CommandContext context, RegisterMember register)
    {
        context.RequireDungeonMaster();
        var known = context.Find<Member>(register.MemberId);
        var member = known ?? new Member { Id = register.MemberId, SecretHash = register.SecretHash };
        context.Put(member with { Name = Limit(register.Name, 60), DiceSkinId = DiceSkin.Find(register.DiceSkinId).Id });
        context.Label = $"{register.Name} joins";
        context.IsUndoable = false;
    }

    private static void Introduce(CommandContext context, IntroduceDungeonMaster introduce)
    {
        context.RequireDungeonMaster();
        var info = context.Require<CampaignInfo>(CampaignInfo.FixedId);
        var name = Limit(introduce.Name.Trim(), 60);
        if (info.DungeonMaster != name)
        {
            context.Put(info with { DungeonMaster = name });
        }

        context.IsUndoable = false;
    }

    private static void Approve(CommandContext context, ApproveMember approve)
    {
        context.RequireDungeonMaster();
        var member = context.Require<Member>(approve.MemberId);
        context.Put(member with { IsApproved = approve.IsApproved });
        context.Label = approve.IsApproved ? $"Approve {member.Name}" : $"Lock out {member.Name}";
    }

    private static void ChooseSkin(CommandContext context, ChooseDiceSkin choose)
    {
        var member = context.Require<Member>(context.Actor.MemberId);
        context.Put(member with { DiceSkinId = DiceSkin.Find(choose.SkinId).Id });
        context.Label = "Choose dice";
        context.IsUndoable = false;
    }

    private static void Unlock(CommandContext context, SetUnlocks unlock)
    {
        context.RequireDungeonMaster();
        var entry = context.Require<CatalogEntry>(unlock.EntryId);
        var wanted = unlock.PartIds.SelectMany(p => unlock.CharacterIds.Select(c => new Unlock(p, c))).ToList();
        var added = wanted.Except(entry.Unlocks).ToList();
        var changed = entry with { Unlocks = unlock.IsUnlocked ? [.. entry.Unlocks, .. added] : [.. entry.Unlocks.Except(wanted)] };
        context.Put(changed);
        context.Label = unlock.IsUnlocked ? $"Unlock {entry.Name}" : $"Lock {entry.Name}";
        if (!unlock.IsUnlocked)
        {
            return;
        }

        // Whoever learns the name together with the texts reads about it once.
        var named = added.Where(u => u.PartId == Catalog.Unlock.Name).Select(u => u.CharacterId).ToHashSet();
        foreach (var part in added.Where(u => u.PartId == Catalog.Unlock.Name || !named.Contains(u.CharacterId)).GroupBy(u => u.PartId))
        {
            var snippet = entry.Snippets.FirstOrDefault(s => s.Id == part.Key);
            context.Log(LogKind.Discovery, DiscoveryText(entry, part.Key, snippet), [.. part.Select(u => u.CharacterId)], entryId: entry.Id, snippetId: snippet?.Id);
        }
    }

    // Only the reference, never the locked text: the player's copy resolves it against what that player knows.
    private static string DiscoveryText(CatalogEntry entry, string partId, Snippet? snippet)
    {
        var name = ReferenceText.Write(entry.Name, entry.Id);
        if (snippet is not null)
        {
            return snippet.Title.Length > 0 ? $"{snippet.Title} ({name})" : $"Something new about {name}";
        }

        if (partId == Catalog.Unlock.Name)
        {
            return $"You now know {name}.";
        }

        return entry.PictureIds.Contains(partId) ? $"A picture of {name}" : $"A connection of {name}";
    }

    private static void Show(CommandContext context, ShowScene show)
    {
        context.RequireDungeonMaster();
        context.Put(new Scene { Kind = show.Kind, TargetId = show.TargetId, Caption = Limit(show.Caption, 300), CharacterIds = show.CharacterIds });
        context.Label = show.Kind == SceneKind.Nothing ? "Clear the table" : "Show it";
        var map = show.Kind == SceneKind.Map ? context.Find<GameMap>(show.TargetId) : null;
        var picture = map is null ? show.TargetId : map.PictureId;
        if (show.Kind is SceneKind.Picture or SceneKind.Map && picture is not null && map is not { HasFog: true })
        {
            context.Log(LogKind.Story, show.Caption.Length > 0 ? $"Shown: {show.Caption}" : "A picture was shown.", show.CharacterIds, show.CharacterIds.Count == 0, pictureId: picture);
        }
    }

    private static void Call(CommandContext context, Check check)
    {
        context.RequireDungeonMaster();
        if (check.CharacterIds.Count == 0)
        {
            throw new RuleException("Choose who has to roll.");
        }

        var title = check.Title.Length > 0 ? check.Title : NameOf(context, check);
        context.Put(check with { Title = title, Results = [], IsOpen = true, At = context.Now });
        context.CreatedId = check.Id;
        context.Label = $"Call {title}";
    }

    private static string NameOf(CommandContext context, Check check) => check.Kind switch
    {
        CheckKind.Skill => context.Pack.FindSkill(check.SkillId)?.Name ?? $"{check.Ability} check",
        CheckKind.Save => $"{check.Ability} save",
        _ => $"{check.Ability} check",
    };

    private static void Roll(CommandContext context, RollCheck command)
    {
        var character = context.RequireOwnCharacter(command.CharacterId);
        var check = context.Require<Check>(command.CheckId);
        if (!check.IsOpen || !check.CharacterIds.Contains(character.Id))
        {
            throw new RuleException("This roll is not open for you.");
        }

        if (check.ResultOf(character.Id) is not null)
        {
            throw new RuleException("You already rolled.");
        }

        var sheet = context.Sheet(character);
        var bonus = check.Kind switch
        {
            CheckKind.Save => sheet.SaveBonus(check.Ability),
            CheckKind.Skill => sheet.CheckBonus(check.Ability, check.SkillId),
            _ => sheet.CheckBonus(check.Ability, null),
        };
        var roll = command.PhysicalRoll is { } natural ? Physical(context, natural, bonus) : DiceExpression.D20(bonus).Roll(context.Dice, check.Mode);
        bool? isSuccess = check.TargetNumber is { } target ? roll.Total >= target : null;
        var changed = check with { Results = [.. check.Results, new CheckResult(character.Id, roll, isSuccess, command.PhysicalRoll is not null)] };
        context.Put(changed with { IsOpen = changed.Results.Count < changed.CharacterIds.Count });
        context.Throw(roll, character.Name, check.Title, character.Id, OutcomeText(isSuccess), hidesOutcome: !check.ShowsTargetNumber);
        var outcome = isSuccess is null ? string.Empty : $" – {OutcomeText(isSuccess)}";
        var source = command.PhysicalRoll is null ? string.Empty : " (physical die)";
        context.Log(LogKind.Check, string.Create(CultureInfo.InvariantCulture, $"{character.Name}: {check.Title} {roll.Total}{outcome}{source}"), [character.Id], roll: roll);
        if (changed.Results.Count == changed.CharacterIds.Count)
        {
            Conclude(context, changed);
        }

        context.Label = $"{character.Name} rolls {check.Title}";
    }

    private static string? OutcomeText(bool? isSuccess) => isSuccess switch
    {
        true => "Success",
        false => "Failure",
        _ => null,
    };

    private static DiceRoll Physical(CommandContext context, int natural, int bonus)
    {
        if (context.Find<CampaignInfo>(CampaignInfo.FixedId)?.AllowsPhysicalDice == false && !context.Actor.IsDungeonMaster)
        {
            throw new RuleException("Physical dice are not allowed in this campaign.");
        }

        if (natural is < 1 or > 20)
        {
            throw new RuleException("A d20 shows 1 to 20.");
        }

        return new DiceRoll(DiceExpression.D20(bonus).ToString(), [new DieResult(20, natural)], bonus, natural + bonus);
    }

    private static void Override(CommandContext context, OverrideCheck change)
    {
        context.RequireDungeonMaster();
        var check = context.Require<Check>(change.CheckId);
        context.Put(check with { Results = [.. check.Results.Select(r => r.CharacterId == change.CharacterId ? r with { IsSuccess = change.IsSuccess, IsOverridden = true } : r)] });
        var name = context.Find<Character>(change.CharacterId)?.Name;
        var verdict = change.IsSuccess ? "success" : "failure";
        context.Log(LogKind.Check, $"{name}: {check.Title} counts as {verdict}.", [change.CharacterId]);
        context.Label = "Decide a check";
    }

    private static void Close(CommandContext context, string checkId)
    {
        context.RequireDungeonMaster();
        var check = context.Require<Check>(checkId);
        context.Put(check with { IsOpen = false });
        if (check.IsOpen)
        {
            Conclude(context, check);
        }

        context.Label = "Close a check";
    }

    // Everybody saw the dice; whether it was enough stays with those involved.
    private static void Conclude(CommandContext context, Check check)
    {
        if (check.Results.Count > 0)
        {
            var results = check.Results.Select(r => string.Create(CultureInfo.InvariantCulture, $"{context.Find<Character>(r.CharacterId)?.Name} {r.Roll.Total}"));
            context.Log(LogKind.Check, $"{check.Title}: {string.Join(", ", results)}", [], true);
        }
    }

    private static void RollFree(CommandContext context, RollDice command)
    {
        var character = command.CharacterId is null ? null : context.RequireOwnCharacter(command.CharacterId);
        if (character is null && !context.Actor.IsDungeonMaster)
        {
            throw new RuleException("Choose a character first.");
        }

        var isSecret = command.IsSecret && context.Actor.IsDungeonMaster;
        var roll = DiceExpression.Parse(command.Expression).Roll(context.Dice, command.Mode);
        var name = character?.Name ?? "Dungeon Master";
        var label = command.Label.Length > 0 ? Limit(command.Label, 80) : roll.Expression;
        context.Throw(roll, name, label, character?.Id, isSecret: isSecret);
        context.Log(LogKind.Roll, string.Create(CultureInfo.InvariantCulture, $"{name}: {label} = {roll.Total}"), character is null || isSecret ? [] : [character.Id], !isSecret, roll);
        context.Label = $"{name} rolls {roll.Expression}";
    }

    private static void Tell(CommandContext context, TellStory tell)
    {
        context.RequireDungeonMaster();
        context.Log(LogKind.Story, Limit(tell.Text, 4000), tell.CharacterIds, tell.CharacterIds.Count == 0);
        context.Label = "Tell the story";
    }

    private static void Save(CommandContext context, Note note)
    {
        var known = context.Find<Document>(note.Id);
        if (known is not null and not Note)
        {
            throw new RuleException("This note cannot be saved.");
        }

        RequireNoteOwner(context, note);
        if (known is Note before)
        {
            RequireNoteOwner(context, before);
        }

        if (!context.Actor.IsDungeonMaster)
        {
            PlayerInput.RequireId(note.Id);
            var view = context.ViewOfPlayer();
            note = known is Note written ? note with { Title = view.Restore(written.Title, note.Title), Text = view.Restore(written.Text, note.Text) } : note;
            context.IsUndoable = false;
        }

        context.Put(note with { Title = Limit(note.Title, 200), Text = Limit(note.Text, MaxTextLength), UpdatedAt = context.Now });
        context.CreatedId = note.Id;
        context.Label = "Save a note";
    }

    private static void RemoveNote(CommandContext context, string noteId)
    {
        var removed = context.Require<Note>(noteId);
        RequireNoteOwner(context, removed);
        context.Remove(noteId);
        foreach (var other in context.All<Note>().Where(n => n.CharacterId == removed.CharacterId && ReferenceText.TargetsIn(n.Text).Contains(noteId)).ToList())
        {
            context.Put(other with { Text = ReferenceText.Replace(other.Text, (id, shown) => id == noteId ? shown : ReferenceText.Write(shown, id)) });
        }

        context.Label = "Remove a note";
        context.IsUndoable = context.Actor.IsDungeonMaster;
    }

    private static void RequireNoteOwner(CommandContext context, Note note)
    {
        if (note.CharacterId is null)
        {
            context.RequireDungeonMaster();
            return;
        }

        context.RequireOwnCharacter(note.CharacterId);
    }
}
