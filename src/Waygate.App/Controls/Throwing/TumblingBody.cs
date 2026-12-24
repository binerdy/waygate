using Waygate.App.Controls.Shaping;

namespace Waygate.App.Controls.Throwing;

internal sealed class TumblingBody(Launch launch)
{
    private readonly Solid solid = launch.Solid;
    private readonly Vec[] offsets = new Vec[launch.Solid.Vertices.Count];

    public Vec Position { get; set; } = launch.Position;

    public Vec Velocity { get; set; } = launch.Velocity;

    public Vec Spin { get; set; } = launch.Spin;

    public Turn Turn { get; set; } = launch.Turn;

    public double LastImpact { get; set; } = -1;

    public bool HasEntered { get; set; }

    public bool IsTouching { get; private set; }

    public bool IsResting { get; private set; }

    public Pose Pose => new(this.Position, this.Turn);

    private double Inertia => this.solid.Inertia;

    // Returns the approach speed, or null when the dice do not meet.
    public static double? Collide(TumblingBody a, TumblingBody b)
    {
        var gap = b.Position - a.Position;
        var reach = (a.solid.Radius + b.solid.Radius) * 0.94;
        if (gap.LengthSquared >= reach * reach)
        {
            return null;
        }

        var distance = Math.Max(1e-6, gap.Length);
        var flat = gap with { Z = gap.Z * 0.35 };
        var normal = flat.LengthSquared > 1e-6 ? flat.Unit : Vec.AxisX;
        var push = normal * ((reach - distance) * 0.12);
        a.Position -= push with { Z = 0 };
        b.Position += push with { Z = 0 };
        var speed = (a.Velocity - b.Velocity).Dot(normal);
        if (speed <= 0)
        {
            return null;
        }

        var impulse = normal * (speed * 0.72);
        a.Velocity -= impulse;
        b.Velocity += impulse;
        a.Spin += normal.Cross(b.Velocity) * 0.05;
        b.Spin -= normal.Cross(a.Velocity) * 0.05;
        if (speed > 0.6)
        {
            a.IsResting = false;
            b.IsResting = false;
        }

        return speed;
    }

    public double Touch(double bounce, double grip)
    {
        var lowest = 0.0;
        for (var i = 0; i < this.offsets.Length; i++)
        {
            this.offsets[i] = this.Turn.Apply(this.solid.Vertices[i]);
            lowest = Math.Min(lowest, this.Position.Z + this.offsets[i].Z);
        }

        this.IsTouching = lowest < 0;
        if (!this.IsTouching)
        {
            return 0;
        }

        var strongest = 0.0;
        for (var round = 0; round < 3; round++)
        {
            foreach (var arm in this.offsets)
            {
                if (this.Position.Z + arm.Z < 0.004)
                {
                    strongest = Math.Max(strongest, this.Push(arm, round == 0 ? bounce : 0, grip));
                }
            }
        }

        this.Position += new Vec(0, 0, -lowest * 0.6);
        return strongest;
    }

    public void Calm(double age, double seconds)
    {
        var drag = 0.6 + (age * 5.5);
        this.Spin *= 1 / (1 + (drag * seconds));
        this.Velocity *= 1 / (1 + (drag * 0.8 * seconds));
        var energy = this.Velocity.LengthSquared + (this.Spin.LengthSquared * this.Inertia);
        if (energy > 14 + (age * 10))
        {
            return;
        }

        var lowest = this.solid.Readings.Count == 0 ? -Vec.AxisZ : this.Turn.Apply(this.LowestSide());
        var topple = lowest.Cross(-Vec.AxisZ);
        this.Spin += topple * ((22 + (age * 60)) * seconds);
        this.Spin *= 1 / (1 + ((3 + (age * 6)) * seconds));
        if (energy < 0.35 && topple.LengthSquared < 0.0012)
        {
            this.IsResting = true;
            this.Velocity = Vec.Zero;
            this.Spin = Vec.Zero;
        }
    }

    private Vec LowestSide()
    {
        var best = Vec.Zero;
        var depth = double.MaxValue;
        foreach (var axis in this.solid.Readings.Select(r => r.Axis))
        {
            // A d4 rests on the side opposite the corner that is read; every other die has parallel sides.
            var z = this.Turn.Apply(-axis).Z;
            if (z < depth)
            {
                depth = z;
                best = -axis;
            }
        }

        return best;
    }

    private double Push(Vec arm, double bounce, double grip)
    {
        var speed = this.Velocity + this.Spin.Cross(arm);
        if (speed.Z >= 0)
        {
            return 0;
        }

        var lever = arm.Cross(Vec.AxisZ);
        var rebound = speed.Z < -1.4 ? bounce : 0;
        var press = -(1 + rebound) * speed.Z / (1 + (lever.LengthSquared / this.Inertia));
        this.Apply(arm, new Vec(0, 0, press));
        var across = speed with { Z = 0 };
        var slide = across.Length;
        if (slide > 1e-6)
        {
            var along = across * (1 / slide);
            var stop = slide / (1 + (arm.Cross(along).LengthSquared / this.Inertia));
            this.Apply(arm, along * Math.Max(-grip * press, -stop));
        }

        return -speed.Z;
    }

    private void Apply(Vec arm, Vec impulse)
    {
        this.Velocity += impulse;
        this.Spin += arm.Cross(impulse) * (1 / this.Inertia);
    }
}
