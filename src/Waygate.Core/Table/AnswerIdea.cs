using Waygate.Core.Campaigns;

namespace Waygate.Core.Table;

// Accepted without a way it simply works.
public sealed record AnswerIdea(string CheckId, string IdeaId, bool IsAccepted, CheckWay? Way = null) : Command;
