using Waygate.App.Controls.Shaping;

namespace Waygate.App.Controls.Throwing;

internal sealed class Tumble
{
    public const double Step = 1.0 / 240;

    private const double Gravity = 52;
    private const double Bounce = 0.46;
    private const double Grip = 0.42;

    private readonly IReadOnlyList<Launch> launches;
    private readonly Arena arena;
    private readonly double calmAfter;
    private readonly TumblingBody[] bodies;

    public Tumble(IReadOnlyList<Launch> launches, Arena arena, double calmAfter)
    {
        this.launches = launches;
        this.arena = arena;
        this.calmAfter = calmAfter;
        this.bodies = [.. launches.Select(l => new TumblingBody(l))];
        this.RestTimes = [.. launches.Select(_ => 0.0)];
    }

    public List<Impact> Impacts { get; } = [];

    public List<double> RestTimes { get; }

    public bool IsSettled => Array.TrueForAll(this.bodies, b => b.IsResting);

    public List<List<Pose>> Run(double seconds)
    {
        var tracks = this.bodies.Select(b => new List<Pose> { b.Pose }).ToList();
        var steps = (int)(seconds / Step);
        for (var i = 1; i <= steps; i++)
        {
            var time = i * Step;
            for (var b = 0; b < this.bodies.Length; b++)
            {
                if (time > this.launches[b].Delay)
                {
                    this.Advance(b, time);
                }
            }

            this.Separate(time);
            for (var b = 0; b < this.bodies.Length; b++)
            {
                tracks[b].Add(this.bodies[b].Pose);
                if (!this.bodies[b].IsResting)
                {
                    this.RestTimes[b] = time;
                }
            }
        }

        return tracks;
    }

    private void Advance(int index, double time)
    {
        var body = this.bodies[index];
        if (body.IsResting)
        {
            return;
        }

        var age = time - this.launches[index].Delay;
        body.Velocity += new Vec(0, 0, -Gravity * Step);
        body.Position += body.Velocity * Step;
        body.Turn = body.Turn.Advance(body.Spin, Step);
        this.KeepInside(body);
        var strength = body.Touch(Bounce, Grip);
        if (strength > 2.2 && time - body.LastImpact > 0.07)
        {
            body.LastImpact = time;
            this.Impacts.Add(new Impact(time, index, body.Position with { Z = 0 }, strength));
        }

        if (body.IsTouching)
        {
            body.Calm(Math.Max(0, age - this.calmAfter), Step);
        }
    }

    private void KeepInside(TumblingBody body)
    {
        var p = body.Position;
        var v = body.Velocity;
        var inX = Math.Abs(p.X) < this.arena.HalfWidth;
        var inY = Math.Abs(p.Y) < this.arena.HalfDepth;
        body.HasEntered |= inX && inY;
        if (!body.HasEntered)
        {
            return;
        }

        if (!inX && p.X * v.X > 0)
        {
            body.Velocity = v with { X = -v.X * 0.55 };
        }

        if (!inY && p.Y * v.Y > 0)
        {
            body.Velocity = body.Velocity with { Y = -v.Y * 0.55 };
        }
    }

    private void Separate(double time)
    {
        for (var a = 0; a < this.bodies.Length; a++)
        {
            for (var b = a + 1; b < this.bodies.Length; b++)
            {
                if (TumblingBody.Collide(this.bodies[a], this.bodies[b]) is { } strength and > 3)
                {
                    this.Impacts.Add(new Impact(time, a, Vec.Lerp(this.bodies[a].Position, this.bodies[b].Position, 0.5), strength * 0.5));
                }
            }
        }
    }
}
