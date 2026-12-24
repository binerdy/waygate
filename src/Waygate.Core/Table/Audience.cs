namespace Waygate.Core.Table;

internal sealed record Audience(bool IsForEveryone, IReadOnlyList<string> CharacterIds);
