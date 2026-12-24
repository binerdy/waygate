namespace Waygate.App.Controls.Shaping;

internal readonly record struct Pose(Vec Position, Turn Turn)
{
    public static Pose Blend(Pose from, Pose to, double share) => new(Vec.Lerp(from.Position, to.Position, share), Turn.Blend(from.Turn, to.Turn, share));

    public Vec Apply(Vec point) => this.Position + this.Turn.Apply(point);
}
