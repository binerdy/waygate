namespace Waygate.Core.Table;

// No characters means everyone.
public sealed record TellStory(string Text, IReadOnlyList<string> CharacterIds) : Command;
