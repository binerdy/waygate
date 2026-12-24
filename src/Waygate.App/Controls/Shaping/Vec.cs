namespace Waygate.App.Controls.Shaping;

internal readonly record struct Vec(double X, double Y, double Z)
{
    public static Vec Zero => default;

    public static Vec AxisX => new(1, 0, 0);

    public static Vec AxisY => new(0, 1, 0);

    public static Vec AxisZ => new(0, 0, 1);

    public double LengthSquared => this.Dot(this);

    public double Length => Math.Sqrt(this.LengthSquared);

    public Vec Unit => this.LengthSquared > 1e-18 ? this * (1 / this.Length) : AxisZ;

    public static Vec operator +(Vec a, Vec b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

    public static Vec operator -(Vec a, Vec b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

    public static Vec operator -(Vec a) => new(-a.X, -a.Y, -a.Z);

    public static Vec operator *(Vec a, double factor) => new(a.X * factor, a.Y * factor, a.Z * factor);

    public static Vec Add(Vec a, Vec b) => a + b;

    public static Vec Subtract(Vec a, Vec b) => a - b;

    public static Vec Negate(Vec a) => -a;

    public static Vec Multiply(Vec a, double factor) => a * factor;

    public static Vec Lerp(Vec a, Vec b, double share) => a + ((b - a) * share);

    public static Vec Average(IReadOnlyCollection<Vec> points) => points.Aggregate(Zero, (sum, p) => sum + p) * (1.0 / points.Count);

    public double Dot(Vec other) => (this.X * other.X) + (this.Y * other.Y) + (this.Z * other.Z);

    public Vec Cross(Vec other) => new(
        (this.Y * other.Z) - (this.Z * other.Y),
        (this.Z * other.X) - (this.X * other.Z),
        (this.X * other.Y) - (this.Y * other.X));

    public Vec Without(Vec axis) => this - (axis * this.Dot(axis));
}
