namespace Waygate.App.Controls.Shaping;

internal sealed class Chance(long seed)
{
    private ulong state = unchecked((ulong)seed * 0x9E3779B97F4A7C15UL) ^ 0xD1B54A32D192ED03UL;

    public static long SeedOf(string text)
    {
        var hash = 14695981039346656037UL;
        foreach (var letter in text)
        {
            hash = unchecked((hash ^ letter) * 1099511628211UL);
        }

        return unchecked((long)hash);
    }

    public double Next()
    {
        this.state = unchecked(this.state + 0x9E3779B97F4A7C15UL);
        var mixed = this.state;
        mixed = unchecked((mixed ^ (mixed >> 30)) * 0xBF58476D1CE4E5B9UL);
        mixed = unchecked((mixed ^ (mixed >> 27)) * 0x94D049BB133111EBUL);
        return ((mixed ^ (mixed >> 31)) >> 11) * (1.0 / (1UL << 53));
    }

    public double Between(double low, double high) => low + ((high - low) * this.Next());

    public int Below(int limit) => Math.Min(limit - 1, (int)(this.Next() * limit));

    public Vec Direction()
    {
        while (true)
        {
            var v = new Vec(this.Between(-1, 1), this.Between(-1, 1), this.Between(-1, 1));
            if (v.LengthSquared is > 0.01 and <= 1)
            {
                return v.Unit;
            }
        }
    }

    public Turn Orientation()
    {
        while (true)
        {
            var turn = new Turn(this.Between(-1, 1), this.Between(-1, 1), this.Between(-1, 1), this.Between(-1, 1));
            var size = (turn.W * turn.W) + (turn.X * turn.X) + (turn.Y * turn.Y) + (turn.Z * turn.Z);
            if (size is > 0.01 and <= 1)
            {
                return turn.Normalized();
            }
        }
    }
}
