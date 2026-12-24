namespace Waygate.Core.Dice;

public sealed record DieResult(int Sides, int Value, bool IsDropped = false);
