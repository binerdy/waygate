namespace Waygate.Core.Rules;

public sealed record Item
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public string Category { get; init; } = string.Empty;

    public string Cost { get; init; } = string.Empty;

    public double Weight { get; init; }

    public string Text { get; init; } = string.Empty;

    public WeaponProfile? Weapon { get; init; }

    public ArmorProfile? Armor { get; init; }
}
