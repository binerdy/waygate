using Waygate.Core.Rules;

namespace Waygate.Core.Battles;

public sealed record ActionOption(ActionDefinition Action, bool IsAvailable, string Reason, IReadOnlyList<string> TargetIds);
