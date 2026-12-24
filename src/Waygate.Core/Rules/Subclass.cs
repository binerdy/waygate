namespace Waygate.Core.Rules;

public sealed record Subclass
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public string Text { get; init; } = string.Empty;

    public IReadOnlyList<RuleFeature> Features { get; init; } = [];
}
