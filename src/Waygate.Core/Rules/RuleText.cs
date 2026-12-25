namespace Waygate.Core.Rules;

// Anything a pack only describes: conditions, powers, rule chapters, tables.
public sealed record RuleText
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public string Category { get; init; } = string.Empty;

    public string Text { get; init; } = string.Empty;

    public ActionDefinition? Action { get; init; }

    public IReadOnlyList<ActionDefinition> Triggers { get; init; } = [];

    public FeatureEffect? Effect { get; init; }

    public ResourceDefinition? Resource { get; init; }
}
