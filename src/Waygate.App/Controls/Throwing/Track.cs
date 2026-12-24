using Waygate.App.Controls.Shaping;

namespace Waygate.App.Controls.Throwing;

internal sealed class Track(IReadOnlyList<Pose> poses, double restAt)
{
    public const double Step = 1.0 / 120;

    public double RestAt { get; } = restAt;

    public Pose At(double time)
    {
        var at = Math.Clamp(time / Step, 0, poses.Count - 1.0);
        var index = Math.Min((int)at, poses.Count - 2);
        return Pose.Blend(poses[index], poses[index + 1], at - index);
    }
}
