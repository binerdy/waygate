namespace Waygate.Core.Battles;

public sealed record Hold(string ConditionId, string SourceId, int Difficulty, bool NeedsConcentration);
