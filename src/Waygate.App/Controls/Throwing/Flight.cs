using Waygate.App.Controls.Shaping;

namespace Waygate.App.Controls.Throwing;

internal sealed class Flight
{
    public const double HoverTime = 0.72;

    private const double Simulated = 2.4;

    private Flight(IReadOnlyList<Track> tracks, IReadOnlyList<Impact> impacts, double restAt)
    {
        this.Tracks = tracks;
        this.Impacts = impacts;
        this.RestAt = restAt;
    }

    public IReadOnlyList<Track> Tracks { get; }

    public IReadOnlyList<Impact> Impacts { get; }

    public double RestAt { get; }

    public static Flight Plan(List<RiggedDie> dice, int seed, Entrance entrance)
    {
        var arena = Arena.For(dice.Count);
        var best = (Score: double.MaxValue, Launches: (IReadOnlyList<Launch>)[], Tumble: (Tumble?)null, Poses: (List<List<Pose>>)[]);
        var attempts = dice.Count > 8 ? 4 : 9;
        var isHovering = entrance == Entrance.Hover;
        for (var attempt = 0; attempt < attempts && best.Score > 0; attempt++)
        {
            var chance = new Chance(((long)seed << 8) + attempt);
            var launches = isHovering ? Hovering(dice, chance, arena) : Tossed(dice, chance, arena);
            var tumble = new Tumble(launches, arena, isHovering ? 0.45 : 0.85);
            var poses = tumble.Run(Simulated);
            var score = Penalty(dice, tumble, poses, isHovering ? 2.25 : 2.05);
            if (score < best.Score)
            {
                best = (score, launches, tumble, poses);
            }
        }

        var tracks = dice.Select((d, i) => Correct(d, best.Poses[i], best.Tumble!.RestTimes[i], best.Launches[i], entrance)).ToList();
        return new Flight(tracks, best.Tumble!.Impacts, tracks.Max(t => t.RestAt));
    }

    private static List<Launch> Tossed(List<RiggedDie> dice, Chance chance, Arena arena)
    {
        var side = chance.Next() < 0.5 ? -1 : 1;
        var slope = chance.Between(-0.35, 0.35);
        return
        [
            .. dice.Select((d, i) =>
            {
                var row = dice.Count == 1 ? 0 : ((i % 4) - 1.5) / 1.5;
                var start = new Vec(side * (arena.HalfWidth + 3.5 + (i / 4 * 2.6)), (row * arena.HalfDepth * 0.7) - (slope * arena.HalfWidth), chance.Between(2.2, 3.4));
                var speed = (arena.HalfWidth * chance.Between(1.95, 2.6)) + 7;
                var velocity = new Vec(-side * speed, (slope * speed) + chance.Between(-1.5, 1.5), chance.Between(-1, 2.5));
                var spin = (new Vec(0, -side, 0) * chance.Between(9, 15)) + (chance.Direction() * chance.Between(3, 7));
                return new Launch(d.Solid, start, velocity, chance.Orientation(), spin, 0);
            }),
        ];
    }

    private static List<Launch> Hovering(List<RiggedDie> dice, Chance chance, Arena arena)
    {
        var turn = chance.Between(0, Math.Tau);
        return
        [
            .. dice.Select((d, i) =>
            {
                var angle = turn + (i * 2.39996);
                var reach = dice.Count == 1 ? 0.25 : Math.Sqrt((i + 0.5) / dice.Count);
                var spot = new Vec(Math.Cos(angle) * reach * arena.HalfWidth * 0.8, Math.Sin(angle) * reach * arena.HalfDepth * 0.8, chance.Between(2.6, 3.3));
                var drift = new Vec(chance.Between(-4, 4), chance.Between(-3, 3), chance.Between(3, 4.5));
                return new Launch(d.Solid, spot, drift, chance.Orientation(), chance.Direction() * chance.Between(9, 13), HoverTime + (i * 0.25 / dice.Count));
            }),
        ];
    }

    private static double Penalty(List<RiggedDie> dice, Tumble tumble, List<List<Pose>> poses, double limit)
    {
        var latest = tumble.RestTimes.Max();
        var score = tumble.IsSettled ? 0.0 : 50;
        score += Math.Max(0, latest - limit) + Math.Max(0, 1.45 - latest);
        for (var a = 0; a < dice.Count; a++)
        {
            for (var b = a + 1; b < dice.Count; b++)
            {
                var gap = (poses[a][^1].Position - poses[b][^1].Position) with { Z = 0 };
                score += Math.Max(0, ((dice[a].Solid.Radius + dice[b].Solid.Radius) * 0.86) - gap.Length);
            }
        }

        return score;
    }

    private static Track Correct(RiggedDie die, List<Pose> raw, double restAt, Launch launch, Entrance entrance)
    {
        var solid = die.Solid;
        var end = raw[^1].Turn;
        var level = Turn.Between(end.Apply(solid.Readings.MaxBy(r => end.Apply(r.Axis).Z)!.Axis), Vec.AxisZ);
        var (relabel, yaw) = Relabel(solid, die.Value, level * end);
        var travelled = Travelled(raw);
        var lift = solid.ReadsCorners ? 0.42 : 0;
        var leanFrom = restAt - (solid.ReadsCorners ? 0.08 : 0.3);
        var leanTime = solid.ReadsCorners ? 0.42 : 0.3;
        var flat = level * end * relabel;
        var raised = solid.Height(Turn.About(Vec.AxisX, solid.Lean) * Turn.About(Vec.AxisZ, yaw) * flat) - solid.Height(flat) + lift;
        var poses = new List<Pose>();
        for (var time = 0.0; time < Math.Max(Simulated, leanFrom + leanTime) + 0.1; time += Track.Step)
        {
            var index = Math.Min(raw.Count - 1, (int)Math.Round(time / Tumble.Step));
            var pose = time < launch.Delay && entrance == Entrance.Hover ? Approach(launch, time) : raw[index];
            var lean = Ease.Smooth(Ease.Share(time, leanFrom, leanTime));
            var levelled = Turn.Blend(Turn.None, level, Ease.Smooth(Ease.Share(time, restAt - 0.2, 0.2)));
            var turn = Turn.About(Vec.AxisX, solid.Lean * lean) * Turn.About(Vec.AxisZ, yaw * travelled[index]) * levelled * pose.Turn * relabel;
            poses.Add(new Pose(pose.Position + (Vec.AxisZ * (raised * lean)), turn.Normalized()));
        }

        return new Track(poses, solid.ReadsCorners ? leanFrom + leanTime : restAt);
    }

    // The die is symmetric, so its numbers can be turned onto the side that happens to end on top.
    private static (Turn Relabel, double Yaw) Relabel(Solid solid, int value, Turn end)
    {
        var landed = solid.Readings.MaxBy(r => end.Apply(r.Axis).Z)!;
        var wanted = solid.Readings.First(r => r.Value == value);
        var from = Turn.FromFrame(wanted.Spokes[0], wanted.Axis.Cross(wanted.Spokes[0]), wanted.Axis);
        return landed.Spokes
            .Select(s => Turn.FromFrame(s, landed.Axis.Cross(s), landed.Axis) * from.Inverse())
            .Where(r => MapsOntoItself(solid, r))
            .Select(r =>
            {
                var up = end.Apply(r.Apply(wanted.Up));
                return (Relabel: r, Yaw: Math.Atan2(up.X, up.Y));
            })
            .MinBy(r => Math.Abs(r.Yaw));
    }

    private static bool MapsOntoItself(Solid solid, Turn turn) =>
        solid.Vertices.All(v => solid.Vertices.Any(w => (turn.Apply(v) - w).LengthSquared < 1e-6));

    private static double[] Travelled(List<Pose> raw)
    {
        var sums = new double[raw.Count];
        for (var i = 1; i < raw.Count; i++)
        {
            sums[i] = sums[i - 1] + (raw[i].Position - raw[i - 1].Position).Length;
        }

        var total = Math.Max(1e-9, sums[^1]);
        return [.. sums.Select(s => s / total)];
    }

    private static Pose Approach(Launch launch, double time)
    {
        var share = Ease.Clamp(time / launch.Delay);
        var rest = 1 - Ease.Out(share);
        var side = launch.Position.X >= 0 ? 1 : -1;
        var sweep = new Vec(side * rest * 15, Math.Sin(rest * 3.4) * 4.5, Math.Sin(share * Math.PI) * 0.9);
        var turned = launch.Spin.Length * (time - launch.Delay) * 0.55;
        return new Pose(launch.Position + sweep, Turn.About(launch.Spin, turned) * launch.Turn);
    }
}
