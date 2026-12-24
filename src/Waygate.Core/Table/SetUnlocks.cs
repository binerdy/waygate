namespace Waygate.Core.Table;

public sealed record SetUnlocks(string EntryId, IReadOnlyList<string> PartIds, IReadOnlyList<string> CharacterIds, bool IsUnlocked = true) : Command;
