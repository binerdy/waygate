using Waygate.Core.Dice;

namespace Waygate.App.Controls;

public sealed class DiceSettledEventArgs(DiceThrow diceThrow) : EventArgs
{
    public DiceThrow Throw { get; } = diceThrow;
}
