using System.Text.Json.Serialization;

namespace Waygate.Core.Table;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
[JsonDerivedType(typeof(PutDocument), "put")]
[JsonDerivedType(typeof(RemoveDocument), "remove")]
[JsonDerivedType(typeof(UndoLast), "undo")]
[JsonDerivedType(typeof(RegisterMember), "register-member")]
[JsonDerivedType(typeof(ApproveMember), "approve-member")]
[JsonDerivedType(typeof(ChooseDiceSkin), "choose-dice")]
[JsonDerivedType(typeof(SetUnlocks), "unlock")]
[JsonDerivedType(typeof(ShowScene), "show-scene")]
[JsonDerivedType(typeof(ClaimCharacter), "claim-character")]
[JsonDerivedType(typeof(RollAbilityScores), "roll-abilities")]
[JsonDerivedType(typeof(SaveCharacter), "save-character")]
[JsonDerivedType(typeof(SubmitCharacter), "submit-character")]
[JsonDerivedType(typeof(ReviewCharacter), "review-character")]
[JsonDerivedType(typeof(GrantLevel), "grant-level")]
[JsonDerivedType(typeof(RollHitPoints), "roll-hit-points")]
[JsonDerivedType(typeof(TrackCharacter), "track-character")]
[JsonDerivedType(typeof(TakeRest), "rest")]
[JsonDerivedType(typeof(CallCheck), "call-check")]
[JsonDerivedType(typeof(RollCheck), "roll-check")]
[JsonDerivedType(typeof(OverrideCheck), "override-check")]
[JsonDerivedType(typeof(CloseCheck), "close-check")]
[JsonDerivedType(typeof(RollDice), "roll-dice")]
[JsonDerivedType(typeof(TellStory), "tell-story")]
[JsonDerivedType(typeof(SaveNote), "save-note")]
[JsonDerivedType(typeof(RemoveNote), "remove-note")]
[JsonDerivedType(typeof(StartBattle), "start-battle")]
[JsonDerivedType(typeof(RollInitiative), "roll-initiative")]
[JsonDerivedType(typeof(BeginRounds), "begin-rounds")]
[JsonDerivedType(typeof(MoveCombatant), "move-combatant")]
[JsonDerivedType(typeof(UseAction), "use-action")]
[JsonDerivedType(typeof(AnswerReaction), "answer-reaction")]
[JsonDerivedType(typeof(RollDeathSave), "roll-death-save")]
[JsonDerivedType(typeof(EndTurn), "end-turn")]
[JsonDerivedType(typeof(ChangeCombatant), "change-combatant")]
[JsonDerivedType(typeof(EndBattle), "end-battle")]
public abstract record Command
{
    public string CommandId { get; init; } = Ids.New();
}
