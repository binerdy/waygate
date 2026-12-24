namespace Waygate.App.Controls.Throwing;

internal readonly record struct Arena(double HalfWidth, double HalfDepth)
{
    public static Arena For(int dice)
    {
        var depth = Math.Max(2.7, 1.42 * Math.Sqrt(dice));
        return new Arena(depth * 1.62, depth);
    }
}
