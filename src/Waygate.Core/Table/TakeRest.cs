using Waygate.Core.Rules;

namespace Waygate.Core.Table;

public sealed record TakeRest(RestKind Kind, IReadOnlyList<string> CharacterIds) : Command;
