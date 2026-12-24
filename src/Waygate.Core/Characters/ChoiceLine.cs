using Waygate.Core.Rules;

namespace Waygate.Core.Characters;

public sealed record ChoiceLine(string Name, string Text, IReadOnlyList<RuleFeature> Options, int Count, IReadOnlyList<string> ChosenIds);
