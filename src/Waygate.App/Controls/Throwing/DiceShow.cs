using SkiaSharp;
using Waygate.App.Controls.Painting;
using Waygate.App.Controls.Shaping;
using Waygate.App.Theming;
using Waygate.Core.Dice;

namespace Waygate.App.Controls.Throwing;

internal sealed class DiceShow
{
    public const double FadeTime = 0.35;

    private const float CornerWidth = 292;
    private const float CornerHeight = 150;
    private const float CornerMargin = 14;

    // Above the place where everybody types and picks dice.
    private const float CornerBottom = 176;

    private readonly ThemePalette palette;
    private readonly List<ShownDie> dice;
    private readonly Flight flight;
    private readonly ShowClock clock;
    private readonly Arena arena;
    private readonly StageSet set;
    private readonly List<Particle> sparks;
    private readonly List<Particle> finale;
    private readonly Landing landing;
    private readonly ResultPlate plate;
    private readonly CriticalMoment? critical;
    private readonly Vec focus;

    public DiceShow(IReadOnlyList<DiceThrow> throws, ThemePalette palette, bool isSmall)
    {
        this.Throws = throws;
        this.IsSmall = isSmall;
        this.palette = palette;
        this.dice = DiceCast.For(throws, ResultPlate.NumberFont(palette));
        this.plate = new ResultPlate(palette);
        this.arena = Arena.For(Math.Max(1, this.dice.Count));
        var seed = throws[0].Seed;
        this.set = StageSet.For(palette.Id, this.arena, seed);
        this.set.Prepare();
        this.Natural = throws.Count == 1 && throws[0].Roll.Natural is 1 or 20 ? throws[0].Roll.Natural : 0;
        this.flight = Flight.Plan([.. this.dice.Select(d => d.Rigged)], seed, this.set.Entrance);
        this.clock = new ShowClock(this.flight.RestAt, this.Natural > 0);
        this.focus = this.FindFocus();
        this.critical = this.Natural > 0 ? new CriticalMoment(this.Natural, this.focus, seed) : null;
        this.landing = Landing.Around([.. this.dice.Select((d, i) => (this.flight.Tracks[i].At(double.MaxValue).Position, d.Look.Solid.Radius))], throws.Count > 1);
        this.sparks = this.CreateSparks(new Chance(seed + 31));
        this.finale = this.CreateFinale(new Chance(seed + 32));
    }

    public IReadOnlyList<DiceThrow> Throws { get; }

    public int Natural { get; }

    public bool IsSmall { get; }

    public double SettledAt => this.clock.RestShown + 0.1;

    // Computes what does not depend on a throw, so that the first throw starts at once.
    public static void Prepare(ThemePalette palette)
    {
        StageSet.For(palette.Id, Arena.For(1), 0).Prepare();
        SpriteBatch.Prepare();
        foreach (var skin in DiceSkin.All)
        {
            _ = DieMaterial.Of(skin);
        }
    }

    public double Hold(bool isHurried)
    {
        var special = this.Natural > 0 ? 1 : 0;
        var reading = this.Throws.Count > 1 ? 0.9 : 0;
        return isHurried ? 0.75 : 1.6 + special + reading;
    }

    public void Draw(SKCanvas canvas, SKSize size, double shown, double leaveAt)
    {
        var fade = Math.Min(Ease.Share(shown, 0, 0.2), 1 - Ease.Share(shown, leaveAt, FadeTime));
        if (fade <= 0 || size.Width < 40 || size.Height < 40)
        {
            return;
        }

        if (fade < 1)
        {
            using var layer = new SKPaint { Color = SKColors.White.WithAlpha((byte)(255 * fade)) };
            canvas.SaveLayer(layer);
        }

        if (this.IsSmall)
        {
            this.DrawCorner(canvas, size, shown);
        }
        else
        {
            this.DrawScene(canvas, size, shown);
        }

        if (fade < 1)
        {
            canvas.Restore();
        }
    }

    private static double SpeedAt(Track track, double time) => (track.At(time).Position - track.At(time - 0.02).Position).Length * 50;

    private static void DrawBlur(StageMoment moment, DiePainter painter, ShownDie die, Track track)
    {
        var speed = SpeedAt(track, moment.Time);
        if (speed < 7 || moment.Time < 0.03)
        {
            return;
        }

        using var paint = new SKPaint { IsAntialias = true };
        for (var i = 3; i > 0; i--)
        {
            using var ghost = painter.Silhouette(die.Look, track.At(moment.Time - (i * 0.011)));
            paint.Color = die.Look.Material.Body.ToColor(Math.Min(0.2, speed * 0.011) * (1 - (i * 0.2)));
            moment.Canvas.DrawPath(ghost, paint);
        }
    }

    private Vec FindFocus()
    {
        var kept = this.dice.Select((d, i) => (d.IsDropped, At: this.flight.Tracks[i].At(double.MaxValue).Position)).Where(d => !d.IsDropped).Select(d => d.At).ToList();
        return kept.Count == 0 ? Vec.Zero : Vec.Average(kept);
    }

    private List<Particle> CreateSparks(Chance chance)
    {
        var source = new ParticleSource(chance, Math.Clamp(2.6 / Math.Max(1, this.dice.Count), 0.2, 1));
        foreach (var impact in this.flight.Impacts.Take(90))
        {
            source.Strike(this.dice[impact.Body].Look.Material, impact);
        }

        for (var i = 0; i < this.dice.Count; i++)
        {
            source.Trail(this.dice[i].Look.Material, this.flight.Tracks[i], 0.02);
        }

        return source.All;
    }

    // Drawn behind the dice, so the number stays readable from the first moment.
    private List<Particle> CreateFinale(Chance chance)
    {
        var source = new ParticleSource(chance, 1);
        if (this.critical is { IsTriumph: true })
        {
            source.Celebrate(this.dice[0].Look.Material, this.focus, this.flight.RestAt);
        }
        else if (this.critical is not null)
        {
            source.Mourn(this.focus, this.flight.RestAt);
        }

        return source.All;
    }

    private void DrawCorner(SKCanvas canvas, SKSize size, double shown)
    {
        var grown = this.Natural == 20 ? 1.4f : 1;
        var tray = new SKSize(Math.Min(CornerWidth * grown, size.Width - (2 * CornerMargin)), CornerHeight * grown);
        var card = SKRect.Create(size.Width - tray.Width - CornerMargin, size.Height - tray.Height - ResultPlate.CaptionHeight(this.Throws) - CornerBottom, tray.Width, tray.Height + ResultPlate.CaptionHeight(this.Throws));
        this.plate.DrawCard(canvas, card);
        canvas.Save();
        using var round = new SKRoundRect(SKRect.Inflate(card, -2, -2), 12);
        canvas.ClipRoundRect(round, SKClipOperation.Intersect, true);
        canvas.ClipRect(SKRect.Create(card.Left, card.Top, tray.Width, tray.Height));
        canvas.Translate(card.Left, card.Top);
        this.DrawScene(canvas, tray, shown);
        canvas.Restore();
        this.plate.DrawCaption(canvas, SKRect.Create(card.Left, card.Top + tray.Height, card.Width, card.Height - tray.Height), this.Throws, shown - this.SettledAt);
    }

    private void DrawScene(SKCanvas canvas, SKSize size, double shown)
    {
        var time = this.clock.ToFlight(shown);
        var age = time - this.flight.RestAt;
        var lens = this.Aim(size, time);
        var moment = new StageMoment(canvas, size, lens, time, this.flight.RestAt, 1);
        if (!this.IsSmall)
        {
            this.DrawScrim(canvas, size);
        }

        this.set.DrawFloor(moment, this.flight.Impacts);
        this.critical?.DrawBehind(moment, age);
        var painter = new ParticlePainter(canvas, lens, this.set.Light);
        painter.DrawGround(this.sparks, time, 1);
        painter.DrawGround(this.finale, time, 1);
        painter.Draw(this.finale, time, 1);
        this.DrawDice(moment, age);
        painter.Draw(this.sparks, time, 1);
        this.set.DrawAir(moment);
        this.critical?.DrawFront(moment, age);
        if (!this.IsSmall)
        {
            this.DrawResults(moment, shown - this.SettledAt);
        }
    }

    private Lens Aim(SKSize size, double time)
    {
        var share = Ease.Smooth(time / this.flight.RestAt);
        var (tilt, roll) = this.set.Sway(time);
        var distance = 9 + (this.arena.HalfDepth * 1.9);
        var wide = Math.Min(size.Width * 0.47 / this.arena.HalfWidth, size.Height * 0.36 / this.arena.HalfDepth) * distance;
        var covered = this.IsSmall ? 0 : ResultPlate.Covers(size, this.Throws);
        var free = (size.Height - covered) * 0.97;
        var close = Math.Min(wide * 1.12, Math.Min(size.Width * 0.94 / this.landing.Width, free / this.landing.Depth) * distance);
        var settle = Ease.Smooth((time - (this.flight.RestAt * 0.35)) / (this.flight.RestAt * 0.65));
        var near = this.critical is null ? 1 : Ease.Lerp(1, 0.92, Ease.Smooth((time - this.flight.RestAt + 0.3) / 0.6));
        var target = this.landing.Center * settle;
        var middle = Ease.Lerp(size.Height * (this.set.Entrance == Entrance.Hover ? 0.56 : 0.42), (size.Height - covered) * 0.51, settle);
        middle += this.critical is null ? 0 : size.Height * 0.045 * Ease.Smooth((time - this.flight.RestAt) / 0.5);
        var jolt = this.flight.Impacts.Where(i => i.Time <= time).Sum(i => Math.Min(1, i.Strength / 16) * Math.Exp((i.Time - time) * 13) * Math.Sin((time - i.Time) * 95));
        if (this.critical is not null && time > this.flight.RestAt)
        {
            var since = time - this.flight.RestAt;
            jolt += (this.Natural == 1 ? 2.6 : 1.5) * Math.Exp(-since * 6) * Math.Sin(since * 70);
        }

        var shake = Math.Clamp(jolt, -2.5, 2.5) * size.Height * 0.004;
        return new Lens(target, Ease.Lerp(0.86, 0.3, share) + tilt, distance * near * Ease.Lerp(1.28, 1, share), roll, Ease.Lerp(wide, close, settle), new SKPoint(size.Width / 2, (float)(middle + shake)));
    }

    private void DrawScrim(SKCanvas canvas, SKSize size)
    {
        var deep = Tone.Of(this.palette.StageDeep);
        using var shader = SKShader.CreateRadialGradient(new SKPoint(size.Width / 2, size.Height * 0.42f), Math.Max(size.Width, size.Height) * 0.62f, [deep.ToColor(0.55), deep.ToColor(0.86)], SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shader };
        canvas.DrawRect(SKRect.Create(size), paint);
    }

    private void DrawDice(StageMoment moment, double age)
    {
        var painter = new DiePainter(moment.Canvas, moment.Lens, this.set.Light);
        var poses = this.dice.Select((d, i) => (Die: d, Track: this.flight.Tracks[i], Pose: this.PoseOf(d, i, moment.Time, age))).OrderBy(d => -moment.Lens.Depth(d.Pose.Position)).ToList();
        foreach (var (die, _, pose) in poses)
        {
            painter.DrawShadow(die.Look, pose, 1);
        }

        foreach (var (die, track, pose) in poses)
        {
            this.DrawRibbon(moment, die, track);
            DrawBlur(moment, painter, die, track);
            painter.Draw(die.Look, pose, this.MoodOf(die, track, moment.Time));
        }
    }

    private Pose PoseOf(ShownDie die, int index, double time, double age)
    {
        var pose = this.flight.Tracks[index].At(time);
        return this.critical is null || die.IsDropped || age <= 0 ? pose : pose with { Position = pose.Position + (Vec.AxisZ * this.critical.Lift(age)) };
    }

    private DieMood MoodOf(ShownDie die, Track track, double time)
    {
        var since = time - track.RestAt;
        var dim = die.IsDropped ? Ease.Smooth((time - this.flight.RestAt) / 0.35) : 0;
        var steady = this.critical is null ? 0.16 : 0.75;
        var glow = die.IsDropped || since < 0 ? 0 : Ease.Clamp(since / 0.08) * (steady + ((1 - steady) * Math.Exp(-since * 2.6)));
        return new DieMood(this.Natural == 1 && !die.IsDropped ? 0.35 * Ease.Clamp(since / 0.4) : dim, glow, 1);
    }

    private void DrawRibbon(StageMoment moment, ShownDie die, Track track)
    {
        if (this.set.Entrance != Entrance.Hover || moment.Time > Flight.HoverTime + 0.9)
        {
            return;
        }

        const int Pieces = 16;
        var tone = Tone.Mix(die.Look.Material.Edge, Tone.White, 0.35);
        using var paint = new SKPaint { IsAntialias = true, BlendMode = SKBlendMode.Plus, StrokeCap = SKStrokeCap.Round };
        var before = moment.Lens.Project(track.At(moment.Time).Position);
        for (var i = 1; i <= Pieces; i++)
        {
            var at = moment.Time - (i * 0.022);
            if (at < 0)
            {
                break;
            }

            var position = track.At(at).Position;
            var point = moment.Lens.Project(position);
            var share = 1 - (i / (double)Pieces);
            var width = moment.Lens.PixelsPerUnit(position) * 1.25 * share;
            paint.StrokeWidth = (float)width;
            paint.Color = tone.ToColor(0.16 * share);
            moment.Canvas.DrawLine(before, point, paint);
            paint.StrokeWidth = (float)(width * 0.35);
            paint.Color = tone.ToColor(0.4 * share);
            moment.Canvas.DrawLine(before, point, paint);
            before = point;
        }
    }

    private void DrawResults(StageMoment moment, double age)
    {
        if (this.Throws.Count == 1)
        {
            this.plate.Draw(moment.Canvas, moment.Size, this.Throws[0], this.Natural, age);
            return;
        }

        var unit = Math.Clamp(moment.Size.Height / 900, 0.62, 1.4);
        var isFromMany = !ResultPlate.IsFromOne(this.Throws);
        foreach (var own in this.dice.Select((d, i) => (Die: d, At: this.flight.Tracks[i].At(moment.Time).Position)).Where(_ => isFromMany && age > 0).GroupBy(d => d.Die.ThrowIndex))
        {
            var (die, rest) = own.MinBy(d => d.At.Y);
            var below = moment.Lens.Project(rest + new Vec(0, -die.Look.Solid.Radius * 1.05, 0));
            this.plate.DrawTag(moment.Canvas, below, this.Throws[own.Key].Thrower, unit, Ease.Clamp(age / 0.2));
        }

        this.plate.DrawList(moment.Canvas, moment.Size, this.Throws, age);
    }
}
