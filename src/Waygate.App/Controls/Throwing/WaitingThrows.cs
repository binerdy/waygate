using Waygate.Core.Dice;

namespace Waygate.App.Controls.Throwing;

internal sealed class WaitingThrows
{
    private const int MostSingles = 2;

    private readonly List<DiceThrow> waiting = [];

    public int Count => this.waiting.Count;

    public void Add(DiceThrow thrown) => this.waiting.Add(thrown);

    public IReadOnlyList<DiceThrow> Take()
    {
        var taken = this.waiting.Count > MostSingles ? Math.Min(this.waiting.Count, DiceCast.MostBodies) : Math.Min(1, this.waiting.Count);
        IReadOnlyList<DiceThrow> next = [.. this.waiting.Take(taken)];
        this.waiting.RemoveRange(0, taken);
        return next;
    }
}
