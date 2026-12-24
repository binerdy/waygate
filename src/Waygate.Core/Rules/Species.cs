namespace Waygate.Core.Rules;

public sealed record Species
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public string Text { get; init; } = string.Empty;

    public string Size { get; init; } = "Medium";

    public int Speed { get; init; } = 30;

    public IReadOnlyDictionary<Ability, int> AbilityBonuses { get; init; } = new Dictionary<Ability, int>();

    public int FreeBonusCount { get; init; }

    public int FreeBonusAmount { get; init; } = 1;

    public IReadOnlyList<RuleFeature> Features { get; init; } = [];
}
