using Waygate.Core;
using Waygate.Core.Campaigns;
using Waygate.Core.Characters;
using Waygate.Core.Dice;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.Infrastructure.Sessions;

// What a player can change without the hub. A hero in play only gets suggestions, so the Dungeon Master still decides.
internal static class OfflineEdits
{
    private const string NotConnected = "You are not connected to the campaign right now.";

    public static string? TargetOf(Command command, string memberId) => command switch
    {
        SaveNote save => save.Note.Id,
        RemoveNote remove => remove.NoteId,
        SaveCharacter save => save.Character.Id,
        SubmitCharacter submit => submit.CharacterId,
        RollHitPoints roll => roll.CharacterId,
        SaveHeroChange save => save.Change.Id,
        DropHeroChange drop => HeroChange.IdOf(drop.CharacterId),
        ChooseAvatar or ChooseDiceSkin => memberId,
        _ => null,
    };

    public static bool IsRemoval(Command command) => command is RemoveNote or DropHeroChange;

    // The hub has never seen it, so there is nothing to remove there.
    public static bool IsUnsent(Document? document) => document is Note { UpdatedAt.Ticks: 0 } or HeroChange { Version: 0 };

    public static bool IsWithoutEffect(Command command) => command is SaveHeroChange { Change: { Version: 0, Status: CharacterStatus.Draft } };

    // A character is handed in only after everything that was written for it.
    public static List<Command> Queue(IReadOnlyList<Command> waiting, Command command, string memberId)
    {
        var id = TargetOf(command, memberId);
        var kept = waiting.Where(c => TargetOf(c, memberId) != id || !IsReplaced(c, command)).Append(command).ToList();
        return command is SaveCharacter ? [.. kept.OrderBy(c => c is SubmitCharacter submit && submit.CharacterId == id)] : kept;
    }

    public static OfflineEdit Of(CampaignState state, RulePack pack, string memberId, Command command) => command switch
    {
        SaveNote save => new OfflineEdit(save, save.Note.Id, save.Note),
        RemoveNote remove when state.Get<Note>(remove.NoteId) is { } note && IsOwn(state, note.CharacterId, memberId) => new OfflineEdit(remove, note.Id, null),
        SaveCharacter { Character: var edited } save when state.Get<Character>(edited.Id) is { } hero => Save(state, pack, hero, save),
        SubmitCharacter submit => Execute(state, pack, memberId, submit, submit.CharacterId),
        RollHitPoints { TakesAverage: true } average => Execute(state, pack, memberId, average, average.CharacterId),
        TrackCharacter track when state.Get<Character>(track.CharacterId) is { } hero && HeroChange.IsFor(hero) => Track(state, pack, memberId, hero, track),
        SaveHeroChange { Change: var change } when state.Get<Character>(change.CharacterId) is { } hero && HeroChange.IsFor(hero) => Suggest(pack, hero, change),
        DropHeroChange drop when state.Get<HeroChange>(HeroChange.IdOf(drop.CharacterId)) is { } change => new OfflineEdit(drop, change.Id, null),
        ChooseAvatar choose when state.Get<Member>(memberId) is { } member => new OfflineEdit(choose, memberId, member with { PictureId = choose.PictureId }),
        ChooseDiceSkin choose when state.Get<Member>(memberId) is { } member => new OfflineEdit(choose, memberId, member with { DiceSkinId = DiceSkin.Find(choose.SkinId).Id }),
        _ => throw new RuleException(NotConnected),
    };

    private static bool IsReplaced(Command old, Command command) =>
        IsRemoval(command) || (old.GetType() == command.GetType() && command is not RollHitPoints);

    private static bool IsOwn(CampaignState state, string? characterId, string memberId) => state.Get<Character>(characterId)?.MemberId == memberId;

    private static OfflineEdit Save(CampaignState state, RulePack pack, Character hero, SaveCharacter save)
    {
        if (!HeroChange.IsFor(hero) || hero.Status == CharacterStatus.ChangesRequested)
        {
            return new OfflineEdit(save, hero.Id, save.Character);
        }

        var known = ChangeOf(state, hero);
        return Suggest(pack, hero, known with { Base = hero, Edited = HeroMerge.Apply(known.ApplyTo(hero), hero, save.Character) with { Comments = known.Edited.Comments } });
    }

    private static OfflineEdit Track(CampaignState state, RulePack pack, string memberId, Character hero, TrackCharacter track)
    {
        var known = ChangeOf(state, hero);
        var shown = new CampaignState(state.Documents.SetItem(hero.Id, known.ApplyTo(hero)), state.Revision);
        var tracked = (Character)Execute(shown, pack, memberId, track, hero.Id).Document!;
        return Suggest(pack, hero, known with { Base = hero, Edited = tracked with { Comments = known.Edited.Comments } });
    }

    private static OfflineEdit Suggest(RulePack pack, Character hero, HeroChange change)
    {
        var isDifferent = HeroComparison.Between(hero, change.ApplyTo(hero), pack, true).Count > 0;
        var suggested = change with { Status = isDifferent ? CharacterStatus.Submitted : CharacterStatus.Draft };
        return new OfflineEdit(new SaveHeroChange(suggested), suggested.Id, suggested);
    }

    // The same rules as at the hub, applied to the player's copy.
    private static OfflineEdit Execute(CampaignState state, RulePack pack, string memberId, Command command, string id)
    {
        var engine = new CampaignEngine(state, pack, new CryptoDiceSource(), TimeProvider.System);
        return engine.Execute(Actor.Player(memberId), command).Error is { } error ? throw new RuleException(error) : new OfflineEdit(command, id, engine.State.Documents[id]);
    }

    private static HeroChange ChangeOf(CampaignState state, Character hero) => state.Get<HeroChange>(HeroChange.IdOf(hero.Id)) ?? HeroChange.Of(hero);
}
