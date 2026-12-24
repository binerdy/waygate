namespace Waygate.Core.Rules;

// Something a player decides, such as a fighting style. Features with the same options never offer one twice.
public sealed record FeatureChoice(IReadOnlyList<RuleFeature> Options, int Count = 1);
