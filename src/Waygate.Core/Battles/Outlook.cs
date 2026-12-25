using Waygate.Core.Dice;
using Waygate.Core.Rules;

namespace Waygate.Core.Battles;

// What an attack looks like before anybody rolls. The chance is only as good as what is known about the target.
public sealed record Outlook(RollMode Mode, double Chance, IReadOnlyList<ActionDefinition> Applies);
