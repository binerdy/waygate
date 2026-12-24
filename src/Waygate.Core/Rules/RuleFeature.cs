namespace Waygate.Core.Rules;

public sealed record RuleFeature
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public int Level { get; init; } = 1;

    public string Text { get; init; } = string.Empty;

    public ActionDefinition? Action { get; init; }

    public FeatureChoice? Choice { get; init; }

    public FeatureEffect? Effect { get; init; }

    public ResourceDefinition? Resource { get; init; }
}
