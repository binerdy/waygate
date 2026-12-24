using SkiaSharp;

namespace Waygate.App.Controls.Shaping;

internal sealed class Lens
{
    private readonly Vec right;
    private readonly Vec up;
    private readonly Vec forward;
    private readonly double focal;
    private readonly SKPoint middle;

    public Lens(Vec target, double tilt, double distance, double roll, double focal, SKPoint middle)
    {
        this.forward = new Vec(0, Math.Sin(tilt), -Math.Cos(tilt));
        var level = new Vec(0, Math.Cos(tilt), Math.Sin(tilt));
        this.right = (Vec.AxisX * Math.Cos(roll)) + (level * Math.Sin(roll));
        this.up = (level * Math.Cos(roll)) - (Vec.AxisX * Math.Sin(roll));
        this.Eye = target - (this.forward * distance);
        this.focal = focal;
        this.middle = middle;
    }

    public Vec Eye { get; }

    public Vec Towards => -this.forward;

    public SKPoint Project(Vec point)
    {
        var seen = this.See(point);
        var depth = Math.Max(0.05, seen.Z);
        return new SKPoint((float)(this.middle.X + (this.focal * seen.X / depth)), (float)(this.middle.Y - (this.focal * seen.Y / depth)));
    }

    public double Depth(Vec point) => this.See(point).Z;

    public double PixelsPerUnit(Vec point) => this.focal / Math.Max(0.05, this.See(point).Z);

    // Maps plane coordinates (along u and v from the origin) to the screen, perspective included.
    public SKMatrix Plane(Vec origin, Vec u, Vec v)
    {
        var o = this.See(origin);
        var a = this.SeeDirection(u);
        var b = this.SeeDirection(v);
        return new SKMatrix(
            this.Across(a),
            this.Across(b),
            this.Across(o),
            this.Down(a),
            this.Down(b),
            this.Down(o),
            (float)a.Z,
            (float)b.Z,
            (float)o.Z);
    }

    private float Across(Vec seen) => (float)((this.focal * seen.X) + (this.middle.X * seen.Z));

    private float Down(Vec seen) => (float)((-this.focal * seen.Y) + (this.middle.Y * seen.Z));

    private Vec See(Vec point) => this.SeeDirection(point - this.Eye);

    private Vec SeeDirection(Vec direction) => new(direction.Dot(this.right), direction.Dot(this.up), direction.Dot(this.forward));
}
