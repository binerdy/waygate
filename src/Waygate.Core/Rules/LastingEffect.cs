namespace Waygate.Core.Rules;

// Something that goes on after the action, such as a spell of protection or a rage.
public sealed record LastingEffect
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public int? UnarmoredArmorClass { get; init; }

    public int ArmorClassBonus { get; init; }

    // Added to attack rolls and saving throws, for example 1d4 or -1d4.
    public string? RollBonus { get; init; }

    public int MeleeDamage { get; init; }

    public IReadOnlyList<int> MeleeDamageByLevel { get; init; } = [];

    // Added to every weapon hit.
    public DamagePart? WeaponDamage { get; init; }

    public IReadOnlyList<string> Resistances { get; init; } = [];

    public IReadOnlyList<Ability> SaveAdvantages { get; init; } = [];

    public bool HasMeleeAdvantage { get; init; }

    public bool IsExposed { get; init; }

    // Extra damage the one who caused it deals to the one who has it.
    public DamagePart? DamageFromSource { get; init; }

    public string? SourceId { get; init; }

    public bool NeedsConcentration { get; init; }

    public bool EndsNextTurn { get; init; }

    // Longer ones last until the next long rest.
    public bool EndsWithBattle { get; init; }
}
