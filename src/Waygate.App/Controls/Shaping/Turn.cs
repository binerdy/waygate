namespace Waygate.App.Controls.Shaping;

internal readonly record struct Turn(double W, double X, double Y, double Z)
{
    public static Turn None => new(1, 0, 0, 0);

    public static Turn operator *(Turn a, Turn b) => new(
        (a.W * b.W) - (a.X * b.X) - (a.Y * b.Y) - (a.Z * b.Z),
        (a.W * b.X) + (a.X * b.W) + (a.Y * b.Z) - (a.Z * b.Y),
        (a.W * b.Y) - (a.X * b.Z) + (a.Y * b.W) + (a.Z * b.X),
        (a.W * b.Z) + (a.X * b.Y) - (a.Y * b.X) + (a.Z * b.W));

    public static Turn Multiply(Turn a, Turn b) => a * b;

    public static Turn About(Vec axis, double angle)
    {
        var unit = axis.Unit * Math.Sin(angle / 2);
        return new Turn(Math.Cos(angle / 2), unit.X, unit.Y, unit.Z);
    }

    // Shortest rotation that brings one direction onto the other.
    public static Turn Between(Vec from, Vec to)
    {
        var a = from.Unit;
        var b = to.Unit;
        var cosine = a.Dot(b);
        if (cosine < -0.999999)
        {
            var side = Math.Abs(a.X) < 0.9 ? Vec.AxisX : Vec.AxisY;
            return About(a.Cross(side), Math.PI);
        }

        var cross = a.Cross(b);
        return new Turn(1 + cosine, cross.X, cross.Y, cross.Z).Normalized();
    }

    // Rotation whose result maps the unit axes onto the given right-handed frame.
    public static Turn FromFrame(Vec x, Vec y, Vec z)
    {
        var trace = x.X + y.Y + z.Z;
        if (trace > 0)
        {
            var s = Math.Sqrt(trace + 1) * 2;
            return new Turn(s / 4, (y.Z - z.Y) / s, (z.X - x.Z) / s, (x.Y - y.X) / s).Normalized();
        }

        if (x.X > y.Y && x.X > z.Z)
        {
            var s = Math.Sqrt(1 + x.X - y.Y - z.Z) * 2;
            return new Turn((y.Z - z.Y) / s, s / 4, (y.X + x.Y) / s, (z.X + x.Z) / s).Normalized();
        }

        if (y.Y > z.Z)
        {
            var s = Math.Sqrt(1 + y.Y - x.X - z.Z) * 2;
            return new Turn((z.X - x.Z) / s, (y.X + x.Y) / s, s / 4, (z.Y + y.Z) / s).Normalized();
        }

        var last = Math.Sqrt(1 + z.Z - x.X - y.Y) * 2;
        return new Turn((x.Y - y.X) / last, (z.X + x.Z) / last, (z.Y + y.Z) / last, last / 4).Normalized();
    }

    public static Turn Blend(Turn from, Turn to, double share)
    {
        var sign = (from.W * to.W) + (from.X * to.X) + (from.Y * to.Y) + (from.Z * to.Z) < 0 ? -1 : 1;
        return new Turn(
            from.W + (((to.W * sign) - from.W) * share),
            from.X + (((to.X * sign) - from.X) * share),
            from.Y + (((to.Y * sign) - from.Y) * share),
            from.Z + (((to.Z * sign) - from.Z) * share)).Normalized();
    }

    public Turn Inverse() => new(this.W, -this.X, -this.Y, -this.Z);

    public Turn Normalized()
    {
        var factor = 1 / Math.Sqrt((this.W * this.W) + (this.X * this.X) + (this.Y * this.Y) + (this.Z * this.Z));
        return new Turn(this.W * factor, this.X * factor, this.Y * factor, this.Z * factor);
    }

    public Turn Advance(Vec spin, double seconds)
    {
        var step = new Turn(0, spin.X * seconds / 2, spin.Y * seconds / 2, spin.Z * seconds / 2) * this;
        return new Turn(this.W + step.W, this.X + step.X, this.Y + step.Y, this.Z + step.Z).Normalized();
    }

    public Vec Apply(Vec v)
    {
        var axis = new Vec(this.X, this.Y, this.Z);
        var twice = axis.Cross(v) * 2;
        return v + (twice * this.W) + axis.Cross(twice);
    }
}
