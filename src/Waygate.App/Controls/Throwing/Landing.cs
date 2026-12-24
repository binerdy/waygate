using Waygate.App.Controls.Shaping;

namespace Waygate.App.Controls.Throwing;

internal readonly record struct Landing(Vec Center, double Width, double Depth)
{
    public static Landing Around(IReadOnlyList<(Vec Position, double Radius)> dice, bool hasTags)
    {
        if (dice.Count == 0)
        {
            return new Landing(Vec.Zero, 6, 5);
        }

        var left = dice.Min(d => d.Position.X - d.Radius);
        var right = dice.Max(d => d.Position.X + d.Radius);
        var near = dice.Min(d => d.Position.Y - d.Radius) - (hasTags ? 0.7 : 0);
        var far = dice.Max(d => d.Position.Y + d.Radius);
        return new Landing(new Vec((left + right) / 2, (near + far) / 2, 0), right - left + 1.2, far - near + 0.9);
    }
}
