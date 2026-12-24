using Waygate.Core.Characters;

namespace Waygate.Core.Table;

public sealed record SaveCharacter(Character Character) : Command;
