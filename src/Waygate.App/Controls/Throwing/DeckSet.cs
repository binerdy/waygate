using SkiaSharp;
using Waygate.App.Controls.Painting;
using Waygate.App.Controls.Shaping;

namespace Waygate.App.Controls.Throwing;

internal sealed class DeckSet : StageSet
{
    private const string Deck = """
        half4 main(float2 at) {
            float2 p = at / size;
            float row = floor(p.y * 13.0);
            float across = fract(p.y * 13.0);
            float along = p.x * 2.2 + hash(float2(row, 2.0)) * 3.0;
            float board = floor(along);
            float shade = hash(float2(row, board));
            float grain = fbm(float2(p.x * 5.0 + shade * 30.0, p.y * 150.0 + fbm(p * 5.0, float2(1000.0)) * 5.0), float2(4000.0));
            float salt = fbm(p * 7.0 + 4.0, float2(1000.0));
            half3 wood = mix(b.rgb, a.rgb, smoothstep(0.2, 0.72, grain));
            wood = mix(wood, c.rgb, half(smoothstep(0.5, 0.72, salt) * 0.35));
            wood *= half(0.82 + 0.3 * shade);
            float seam = smoothstep(0.015, 0.06, across) * smoothstep(0.985, 0.94, across);
            float butt = smoothstep(0.0, 0.006, fract(along)) * smoothstep(1.0, 0.994, fract(along));
            wood *= half(0.16 + 0.84 * seam * (0.35 + 0.65 * butt));
            float2 n = float2(min(fract(along), 1.0 - fract(along)) - 0.028, abs(across - 0.5) - 0.24);
            float nail = length(n * float2(0.455, 0.077) * 13.0);
            wood *= half(1.0 - 0.72 * smoothstep(0.075, 0.05, nail));
            wood += half(0.22 * smoothstep(0.03, 0.0, length((n + float2(0.004, 0.03)) * float2(0.455, 0.077) * 13.0)));
            float wet = smoothstep(0.52, 0.62, fbm(p * 3.0 + 9.0, float2(1000.0)));
            wood *= half(1.0 - 0.3 * wet);
            return half4(wood, 1);
        }
        """;

    private static readonly Tone Moon = new(0.55, 0.85, 0.95);
    private static readonly Tone Lantern = new(1, 0.74, 0.36);
    private static readonly Tone Gold = new(0.98, 0.76, 0.25);

    private readonly (Vec At, double Angle, double Phase)[] coins;
    private readonly List<Particle> spray = [];

    public DeckSet(Arena arena, int seed)
        : base(arena)
    {
        var chance = new Chance(seed + 77);
        this.coins =
        [
            .. Enumerable.Range(0, 7).Select(i =>
            {
                var angle = (i * 0.9) + chance.Between(-0.3, 0.3);
                var place = new Vec(Math.Cos(angle) * this.Reach * chance.Between(0.44, 0.58), Math.Sin(angle) * this.Reach * chance.Between(0.32, 0.44), 0);
                return (place, chance.Between(0, 360), chance.Between(0, 6));
            }),
        ];
        for (var wave = 0; wave < 3; wave++)
        {
            this.Splash(chance, 0.15 + (wave * 1.35), wave % 2 == 0 ? -1 : 1);
        }
    }

    public override StageLight Light => StageLight.Pirate;

    public override Entrance Entrance => Entrance.Toss;

    protected override SKImage Floor => Textures.Get("deck", Deck, 1280, 1280, new Tone(0.62, 0.49, 0.35), new Tone(0.3, 0.215, 0.15), new Tone(0.72, 0.7, 0.62));

    public override (double Tilt, double Roll) Sway(double time) => (0.018 * Math.Sin((time * 1.5) + 0.8), 0.03 * Math.Sin(time * 1.9));

    public override void DrawFloor(StageMoment moment, IReadOnlyList<Impact> impacts)
    {
        this.DrawDisc(moment);
        this.DrawRose(moment);
        var swing = Math.Sin(moment.Time * 1.9) * this.Reach * 0.09;
        DrawPool(moment, new Vec((-this.Reach * 0.28) + swing, this.Reach * 0.24, 0), this.Reach * 0.8, Lantern, 0.34 * Flicker(moment.Time) * moment.Opacity);
        DrawPool(moment, new Vec(this.Reach * 0.5, -this.Reach * 0.12, 0), this.Reach * 0.75, Moon, 0.13 * moment.Opacity);
        this.DrawCoins(moment);
    }

    public override void DrawAir(StageMoment moment) =>
        new ParticlePainter(moment.Canvas, moment.Lens, this.Light).Draw(this.spray, moment.Time, moment.Opacity);

    private void Splash(Chance chance, double time, int side)
    {
        for (var i = 0; i < 46; i++)
        {
            var origin = new Vec(side * this.Reach * 0.8, chance.Between(-0.6, 0.35) * this.Reach, chance.Between(-0.5, 0.6));
            var velocity = new Vec(-side * chance.Between(1.5, 8), chance.Between(-1.5, 1.5), chance.Between(4, 11));
            var kind = i % 3 == 0 ? ParticleKind.Dust : ParticleKind.Droplet;
            var tone = kind == ParticleKind.Dust ? new Tone(0.8, 0.93, 0.98) : Tone.Mix(Moon, Tone.White, chance.Next());
            this.spray.Add(new Particle(kind, time + chance.Between(0, 0.3), chance.Between(0.6, 1.1), origin, velocity, 15, 0.5, kind == ParticleKind.Dust ? chance.Between(1, 2) : chance.Between(0.05, 0.13), 1, tone));
        }
    }

    private void DrawRose(StageMoment moment)
    {
        var radius = (float)(this.Reach * 0.36);
        using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = radius * 0.012f, Color = new Tone(0.1, 0.07, 0.05).ToColor(0.42 * moment.Opacity) };
        moment.Canvas.Save();
        moment.Canvas.Concat(moment.Lens.Plane(Vec.Zero, Vec.AxisX, Vec.AxisY));
        moment.Canvas.DrawCircle(0, 0, radius, paint);
        moment.Canvas.DrawCircle(0, 0, radius * 0.9f, paint);
        paint.Style = SKPaintStyle.Fill;
        CompassRose.Draw(moment.Canvas, radius * 0.88f, paint.Color, new Tone(0.86, 0.76, 0.56).ToColor(0.2 * moment.Opacity));
        moment.Canvas.Restore();
    }

    private void DrawCoins(StageMoment moment)
    {
        var sprites = new SpriteBatch();
        using var paint = new SKPaint { IsAntialias = true };
        foreach (var (at, angle, phase) in this.coins)
        {
            var glint = Math.Pow(Math.Max(0, Math.Sin((moment.Time * 2.3) + phase)), 12);
            moment.Canvas.Save();
            moment.Canvas.Concat(moment.Lens.Plane(at, Vec.AxisX, Vec.AxisY));
            moment.Canvas.RotateDegrees((float)angle);
            paint.Style = SKPaintStyle.Fill;
            paint.Color = SKColors.Black.WithAlpha((byte)(120 * moment.Opacity));
            moment.Canvas.DrawCircle(0.06f, -0.08f, 0.46f, paint);
            paint.Color = (Gold * 0.55).ToColor(moment.Opacity);
            moment.Canvas.DrawCircle(0, 0, 0.44f, paint);
            paint.Color = Tone.Mix(Gold * 0.86, Tone.White, glint * 0.5).ToColor(moment.Opacity);
            moment.Canvas.DrawCircle(-0.02f, 0.03f, 0.41f, paint);
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = 0.035f;
            paint.Color = (Gold * 0.5).ToColor(moment.Opacity);
            moment.Canvas.DrawCircle(-0.02f, 0.03f, 0.31f, paint);
            moment.Canvas.DrawLine(-0.14f, -0.09f, 0.1f, 0.15f, paint);
            moment.Canvas.DrawLine(-0.14f, 0.15f, 0.1f, -0.09f, paint);
            moment.Canvas.Restore();
            sprites.Add(Sprite.Star, moment.Lens.Project(at + new Vec(-0.15, 0.2, 0)), moment.Lens.PixelsPerUnit(at) * 2.2 * glint, 0.2, Tone.White.ToColor(glint * moment.Opacity), true);
        }

        sprites.Draw(moment.Canvas);
    }
}
