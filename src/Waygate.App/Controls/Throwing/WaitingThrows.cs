using Waygate.Core.Dice;

namespace Waygate.App.Controls.Throwing;

internal sealed class WaitingThrows
{
    private const int MostSingles = 2;

    private readonly List<(DiceThrow Throw, bool IsOwn)> waiting = [];

    public int Count => this.waiting.Count;

    public bool IsOwnNext => this.waiting is [{ IsOwn: true }, ..];

    public void Add(DiceThrow thrown, bool isOwn) => this.waiting.Add((thrown, isOwn));

    public IReadOnlyList<DiceThrow> Take()
    {
        var isOwn = this.IsOwnNext;
        var alike = this.waiting.TakeWhile(w => w.IsOwn == isOwn).Count();
        var taken = alike > MostSingles ? Math.Min(alike, DiceCast.MostBodies) : Math.Min(1, alike);
        IReadOnlyList<DiceThrow> next = [.. this.waiting.Take(taken).Select(w => w.Throw)];
        this.waiting.RemoveRange(0, taken);
        return next;
    }
}
