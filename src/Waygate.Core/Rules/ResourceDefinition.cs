namespace Waygate.Core.Rules;

public sealed record ResourceDefinition(string Id, string Name, IReadOnlyList<int> AmountByLevel, RestKind Recovery = RestKind.LongRest, Ability? AddsAbility = null);
