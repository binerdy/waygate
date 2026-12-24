namespace Waygate.Core.Table;

public sealed record GrantLevel(IReadOnlyList<string> CharacterIds) : Command;
