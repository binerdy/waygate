using Waygate.App.Controls.Shaping;

namespace Waygate.App.Controls.Boards;

internal static class BurstPath
{
    // Where a grain is, measured in token sizes from the middle of the token.
    public static (double X, double Y) At(BurstPattern pattern, EffectStyle style, double angle, double pace, double share)
    {
        var way = Ease.Out(share) * pace;
        var turned = angle + (style.Swirl * share * 1.6);
        return pattern switch
        {
            BurstPattern.Rise => ((Math.Cos(angle) * 0.42) + (0.08 * Math.Sin((share * 7) + (angle * 3))), 0.35 - (way * 0.95)),
            BurstPattern.Fall => (Math.Cos(angle) * 0.5, -0.75 + (Ease.In(share) * pace * 0.6) + (share * 0.6)),
            BurstPattern.Swirl => Round(angle + (share * 4.5), 0.35 + (0.45 * pace * Math.Sin(Math.PI * share))),
            BurstPattern.Gather => Round(turned + share, 1.05 * (1 - Ease.Smooth(share)) * pace),
            BurstPattern.Dust => Round(angle, 0.3 + (way * 0.55)),
            BurstPattern.Dome => Round(angle + (0.35 * share), 0.52 + (0.08 * Math.Sin(share * Math.PI))),
            _ => Spray(turned, way, style.Weight * share * share),
        };
    }

    private static (double X, double Y) Round(double angle, double reach) => (Math.Cos(angle) * reach, Math.Sin(angle) * reach);

    private static (double X, double Y) Spray(double angle, double way, double fall)
    {
        var (x, y) = Round(angle, 0.2 + (way * 1.05));
        return (x, y + (fall * 0.6));
    }
}
