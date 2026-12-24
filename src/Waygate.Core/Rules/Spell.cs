namespace Waygate.Core.Rules;

public sealed record Spell
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public int Level { get; init; }

    public string School { get; init; } = string.Empty;

    public string CastingTime { get; init; } = string.Empty;

    public string Range { get; init; } = string.Empty;

    public string Duration { get; init; } = string.Empty;

    public string Components { get; init; } = string.Empty;

    public bool NeedsConcentration { get; init; }

    public bool IsRitual { get; init; }

    public string Text { get; init; } = string.Empty;

    // Class ids; empty means every spellcaster.
    public IReadOnlyList<string> Classes { get; init; } = [];

    public required ActionDefinition Action { get; init; }
}
