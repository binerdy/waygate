namespace Waygate.Core.Rules;

public sealed record Background
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public string Text { get; init; } = string.Empty;

    public IReadOnlyList<string> Skills { get; init; } = [];

    public string EquipmentText { get; init; } = string.Empty;

    public IReadOnlyList<RuleFeature> Features { get; init; } = [];
}
