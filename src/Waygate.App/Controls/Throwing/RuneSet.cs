using SkiaSharp;
using Waygate.App.Controls.Painting;
using Waygate.App.Controls.Shaping;

namespace Waygate.App.Controls.Throwing;

internal sealed class RuneSet(Arena arena, int seed) : StageSet(arena)
{
    private const string Night = """
        half4 main(float2 at) {
            float2 p = at / size * 5.0;
            float2 q = float2(fbm(p, float2(1000.0)), fbm(p + 4.2, float2(1000.0)));
            float n = fbm(p + q * 2.6, float2(1000.0));
            float2 tile = at / size * 11.0;
            float2 cell = floor(tile + float2(0.5 * mod(floor(tile.y), 2.0), 0));
            float2 inside = fract(tile + float2(0.5 * mod(floor(tile.y), 2.0), 0));
            float joint = min(min(inside.x, 1.0 - inside.x), min(inside.y, 1.0 - inside.y) );
            half3 stone = mix(b.rgb, a.rgb, smoothstep(0.25, 0.75, n)) * half(0.78 + 0.4 * hash(cell));
            stone *= half(0.4 + 0.6 * smoothstep(0.0, 0.035, joint));
            stone += c.rgb * half(0.2 * smoothstep(0.55, 0.8, n));
            float vein = smoothstep(0.02, 0.0, abs(n - 0.5)) * 0.2;
            return half4(stone + c.rgb * half(vein), 1);
        }
        """;

    private static readonly Tone Glow = new(0.66, 0.5, 1);
    private static readonly Tone Gold = new(1, 0.84, 0.46);

    private readonly double ring = arena.HalfDepth * 1.32;

    public override StageLight Light => StageLight.Wizard;

    public override Entrance Entrance => Entrance.Hover;

    protected override SKImage Floor => Textures.Get("night", Night, 1024, 1024, new Tone(0.24, 0.2, 0.4), new Tone(0.085, 0.07, 0.17), new Tone(0.4, 0.32, 0.72));

    public override void DrawFloor(StageMoment moment, IReadOnlyList<Impact> impacts)
    {
        this.DrawDisc(moment);
        var pulse = impacts.Where(i => i.Time < moment.Time).Sum(i => Math.Min(0.7, i.Strength / 18) * Math.Exp((i.Time - moment.Time) * 6));
        var waking = Ease.Smooth(Ease.Share(moment.Time, 0.05, 0.6));
        var power = moment.Opacity * waking * Math.Min(1.5, 0.72 + (0.1 * Math.Sin(moment.Time * 3)) + pulse);
        DrawPool(moment, Vec.Zero, this.ring * 1.7, Glow, 0.36 * power);
        var plane = moment.Lens.Plane(Vec.Zero, Vec.AxisX, -Vec.AxisY);
        Blur.SaveLight(moment.Canvas, 0.16 * moment.Lens.PixelsPerUnit(Vec.Zero));
        moment.Canvas.Concat(plane);
        this.DrawCircles(moment, waking, Glow.ToColor(Math.Min(1, 0.8 * power)), 0.13f);
        moment.Canvas.Restore();
        moment.Canvas.Save();
        moment.Canvas.Concat(plane);
        this.DrawCircles(moment, waking, Tone.Mix(Glow, Tone.White, 0.55).ToColor(Math.Min(1, 0.9 * power)), 0.045f);
        moment.Canvas.Restore();
    }

    public override void DrawAir(StageMoment moment)
    {
        var sprites = new SpriteBatch();
        var chance = new Chance(seed + 9);
        for (var i = 0; i < 40; i++)
        {
            var angle = chance.Between(0, Math.Tau) + (moment.Time * chance.Between(0.1, 0.5));
            var radius = this.ring * Math.Sqrt(chance.Between(0.1, 1.5));
            var height = 4.5 * Ease.Fraction(chance.Next() + (moment.Time * chance.Between(0.12, 0.35)));
            var at = new Vec(Math.Cos(angle) * radius, Math.Sin(angle) * radius, height);
            var fade = Math.Sin(height / 4.5 * Math.PI) * moment.Opacity * Ease.Share(moment.Time, 0.2, 0.5);
            var tone = i % 3 == 0 ? Gold : Glow;
            sprites.Add(i % 4 == 0 ? Sprite.Star : Sprite.Glow, moment.Lens.Project(at), moment.Lens.PixelsPerUnit(at) * chance.Between(0.14, 0.34), 0, tone.ToColor(fade * (0.6 + (0.4 * Math.Sin((moment.Time * 7) + i)))), true);
        }

        sprites.Draw(moment.Canvas);
    }

    private void DrawCircles(StageMoment moment, double waking, SKColor color, float width)
    {
        using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = width, Color = color, BlendMode = SKBlendMode.Plus, StrokeCap = SKStrokeCap.Round };
        var r = (float)this.ring;
        var canvas = moment.Canvas;
        var sweep = (float)(360 * waking);
        var turn = (float)(moment.Time * 14);
        foreach (var (share, start) in new[] { (1f, turn), (0.8f, -turn), (0.76f, 180 - turn), (0.4f, turn) })
        {
            canvas.DrawArc(new SKRect(-r * share, -r * share, r * share, r * share), start - 90, sweep, false, paint);
        }

        for (var i = 0; i < 7; i++)
        {
            canvas.Save();
            canvas.RotateDegrees(-turn + (i * 360f / 7));
            var next = 360f / 7 * 3 * MathF.PI / 180;
            canvas.DrawLine(0, -r * 0.76f, (float)Ease.Lerp(0, MathF.Sin(next) * r * 0.76f, waking), (float)Ease.Lerp(-r * 0.76f, -MathF.Cos(next) * r * 0.76f, waking), paint);
            canvas.Restore();
        }

        for (var i = 0; i < Runes.Count; i++)
        {
            if (i / (double)Runes.Count > waking)
            {
                break;
            }

            canvas.Save();
            canvas.RotateDegrees(turn + (i * 360f / Runes.Count));
            canvas.Translate(0, -r * 0.9f);
            canvas.Scale(r * 0.115f);
            paint.StrokeWidth = width / (r * 0.115f);
            canvas.DrawPath(Runes.Get(i), paint);
            paint.StrokeWidth = width;
            canvas.Restore();
        }
    }
}
