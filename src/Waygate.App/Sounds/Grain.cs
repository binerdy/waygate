namespace Waygate.App.Sounds;

internal sealed class Grain(int seed)
{
    private uint state = unchecked((uint)(seed * 7919) + 1);

    // From -1 to 1, the same series for the same seed.
    public double Next()
    {
        this.state = unchecked((this.state * 1664525) + 1013904223);
        return (this.state / (double)uint.MaxValue * 2) - 1;
    }
}
