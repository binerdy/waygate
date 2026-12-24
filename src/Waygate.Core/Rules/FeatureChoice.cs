namespace Waygate.Core.Rules;

// Something a player decides, such as a fighting style. Features with the same options never offer one twice.
public sealed record FeatureChoice(IReadOnlyList<RuleFeature> Options, int Count = 1)
{
    // For choices that grow with the hero, such as invocations.
    public IReadOnlyList<int> CountByLevel { get; init; } = [];
}
