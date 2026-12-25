namespace Waygate.Core.Table;

public sealed record AnswerReaction(string BattleId, string ReactionId, string? ActionId, int SpellLevel = 0) : Command;
