using SkiaSharp;
using Waygate.App.Controls.Painting;
using Waygate.App.Controls.Shaping;

namespace Waygate.App.Controls.Throwing;

internal sealed class CriticalMoment(int natural, Vec spot, int seed)
{
    private const int Rays = 16;

    private static readonly Tone Gold = new(1, 0.82, 0.36);
    private static readonly Tone Blood = new(0.85, 0.07, 0.07);

    public bool IsTriumph => natural == 20;

    public double Lift(double age) => this.IsTriumph ? (Ease.Smooth(age / 0.5) * 1.1) + (0.09 * Math.Sin(Math.Max(0, age - 0.5) * 3)) : 0;

    public void DrawBehind(StageMoment moment, double age)
    {
        if (age <= 0)
        {
            return;
        }

        if (this.IsTriumph)
        {
            this.DrawWaves(moment, age);
            this.DrawRays(moment, age);
            return;
        }

        this.DrawCracks(moment, age);
    }

    public void DrawFront(StageMoment moment, double age)
    {
        if (age <= 0)
        {
            return;
        }

        var area = SKRect.Create(moment.Size);
        using var paint = new SKPaint();
        if (this.IsTriumph)
        {
            paint.BlendMode = SKBlendMode.Plus;
            paint.Color = Tone.Mix(Gold, Tone.White, 0.6).ToColor(0.7 * Math.Exp(-age * 9));
            moment.Canvas.DrawRect(area, paint);
            return;
        }

        var beat = (0.5 * Math.Exp(-age * 5)) + 0.34 + (0.1 * Math.Sin(age * 7));
        using var shader = SKShader.CreateRadialGradient(new SKPoint(area.MidX, area.MidY), Math.Max(area.Width, area.Height) * 0.62f, [SKColors.Transparent, (Blood * 0.6).ToColor(beat * 0.5), (Blood * 0.35).ToColor(Math.Min(1, beat * 1.7))], [0.3f, 0.68f, 1], SKShaderTileMode.Clamp);
        paint.Shader = shader;
        moment.Canvas.DrawRect(area, paint);
    }

    private static SKPoint At(SKPoint center, double angle, double reach) => new(center.X + (float)(Math.Cos(angle) * reach), center.Y + (float)(Math.Sin(angle) * reach));

    private void DrawWaves(StageMoment moment, double age)
    {
        using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, BlendMode = SKBlendMode.Plus };
        Blur.SaveLight(moment.Canvas, 0.14 * moment.Lens.PixelsPerUnit(spot));
        moment.Canvas.Concat(moment.Lens.Plane(spot with { Z = 0 }, Vec.AxisX, Vec.AxisY));
        for (var i = 0; i < 3; i++)
        {
            var share = Ease.Share(age, i * 0.13, 0.75);
            if (share is <= 0 or >= 1)
            {
                continue;
            }

            paint.StrokeWidth = (float)(0.4 * (1 - share));
            paint.Color = Gold.ToColor(0.75 * (1 - share) * (1 - share));
            moment.Canvas.DrawCircle(0, 0, (float)(1 + (Ease.Out(share) * 9)), paint);
        }

        moment.Canvas.Restore();
    }

    private void DrawRays(StageMoment moment, double age)
    {
        var center = moment.Lens.Project(spot + (Vec.AxisZ * this.Lift(age)));
        var unit = moment.Lens.PixelsPerUnit(spot);
        var reach = (float)(unit * 8.5 * Ease.Out(age / 0.45));
        if (reach < 1)
        {
            return;
        }

        var strength = 0.6 * Ease.Clamp(age / 0.2) * (0.72 + (0.28 * Math.Exp(-age * 2)));
        using var shader = SKShader.CreateRadialGradient(center, reach, [Tone.Mix(Gold, Tone.White, 0.5).ToColor(strength), Gold.ToColor(strength * 0.42), Gold.ToColor(0)], [0.1f, 0.4f, 1], SKShaderTileMode.Clamp);
        using var paint = new SKPaint { IsAntialias = true, Shader = shader, BlendMode = SKBlendMode.Plus };
        var chance = new Chance(seed);
        Blur.SaveLight(moment.Canvas, unit * 0.07);
        for (var i = 0; i < Rays; i++)
        {
            var angle = (i * Math.Tau / Rays) + (age * (i % 2 == 0 ? 0.35 : -0.22)) + chance.Between(-0.1, 0.1);
            var half = chance.Between(0.035, 0.1);
            using var builder = new SKPathBuilder();
            builder.AddPoly([center, At(center, angle - half, reach), At(center, angle + half, reach)]);
            using var path = builder.Detach();
            moment.Canvas.DrawPath(path, paint);
        }

        moment.Canvas.Restore();
        var batch = new SpriteBatch();
        batch.Add(Sprite.Glow, center, unit * 7.5, 0, Gold.ToColor(strength), true);
        batch.Draw(moment.Canvas);
    }

    private void DrawCracks(StageMoment moment, double age)
    {
        var chance = new Chance(seed + 3);
        var grown = Ease.Out(age / 0.22);
        using var builder = new SKPathBuilder();
        for (var i = 0; i < 9; i++)
        {
            var angle = (i * Math.Tau / 9) + chance.Between(-0.25, 0.25);
            var length = chance.Between(2.2, 4.6) * grown;
            var at = new SKPoint((float)(Math.Cos(angle) * 0.5), (float)(Math.Sin(angle) * 0.5));
            builder.MoveTo(at);
            for (var step = 1; step <= 6; step++)
            {
                var bend = angle + chance.Between(-0.5, 0.5);
                at = new SKPoint(at.X + (float)(Math.Cos(bend) * length / 6), at.Y + (float)(Math.Sin(bend) * length / 6));
                builder.LineTo(at);
                if (chance.Next() < 0.35)
                {
                    var side = bend + (chance.Next() < 0.5 ? 0.9 : -0.9);
                    builder.LineTo(at.X + (float)(Math.Cos(side) * length * 0.12), at.Y + (float)(Math.Sin(side) * length * 0.12));
                    builder.MoveTo(at);
                }
            }
        }

        using var path = builder.Detach();
        using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeJoin = SKStrokeJoin.Round };
        var plane = moment.Lens.Plane(spot with { Z = 0 }, Vec.AxisX, Vec.AxisY);
        using (var blur = Blur.Of(0.16 * moment.Lens.PixelsPerUnit(spot)))
        using (var layer = new SKPaint { ImageFilter = blur })
        {
            moment.Canvas.SaveLayer(layer);
            moment.Canvas.Concat(plane);
            paint.StrokeWidth = 0.32f;
            paint.Color = Blood.ToColor(0.55 + (0.35 * Math.Sin(age * 7)));
            moment.Canvas.DrawPath(path, paint);
            moment.Canvas.Restore();
        }

        moment.Canvas.Save();
        moment.Canvas.Concat(plane);
        paint.StrokeWidth = 0.1f;
        paint.Color = SKColors.Black;
        moment.Canvas.DrawPath(path, paint);
        paint.StrokeWidth = 0.035f;
        paint.Color = new Tone(1, 0.35, 0.15).ToColor(0.9);
        moment.Canvas.DrawPath(path, paint);
        moment.Canvas.Restore();
    }
}
