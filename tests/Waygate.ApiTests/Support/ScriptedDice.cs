using Waygate.Core.Dice;

namespace Waygate.ApiTests.Support;

public sealed class ScriptedDice(params int[] values) : IDiceSource
{
    private readonly Queue<int> next = new(values);

    // Animation seeds are drawn from the same source; they must not use up scripted results.
    public int Roll(int sides) => sides < 1000 && this.next.TryDequeue(out var value) ? Math.Min(value, sides) : Math.Max(1, sides / 2);

    public void Then(params int[] more)
    {
        foreach (var value in more)
        {
            this.next.Enqueue(value);
        }
    }
}
