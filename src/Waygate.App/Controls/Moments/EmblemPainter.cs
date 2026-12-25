using SkiaSharp;
using Waygate.App.Controls.Painting;
using Waygate.App.Controls.Shaping;

namespace Waygate.App.Controls.Moments;

internal static class EmblemPainter
{
    public static void Draw(SKCanvas canvas, MomentKind kind, SKPoint at, float radius, Tone tone, Tone deep, double grown, double strength, double time)
    {
        if (grown <= 0.02)
        {
            return;
        }

        canvas.Save();
        canvas.Translate(at.X, at.Y);
        canvas.Scale((float)(radius * grown));
        using var paint = new SKPaint { IsAntialias = true, Color = deep.ToColor(strength) };
        canvas.DrawCircle(0, 0, 1.12f, paint);
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = 0.07f;
        paint.Color = tone.ToColor(strength);
        canvas.DrawCircle(0, 0, 1.08f, paint);
        paint.Style = SKPaintStyle.Fill;
        paint.Color = Tone.Mix(tone, Tone.White, 0.3).ToColor(strength);
        switch (kind)
        {
            case MomentKind.Battle:
                DrawBlades(canvas, paint, Ease.Out(Ease.Share(time, 0.15, 0.35)));
                break;
            case MomentKind.LevelUp:
                DrawArrow(canvas, paint, time);
                break;
            case MomentKind.LongRest:
                DrawMoon(canvas, paint);
                break;
            case MomentKind.ShortRest:
                DrawFire(canvas, paint, time);
                break;
            case MomentKind.Defeat:
            case MomentKind.Fallen:
                DrawBrokenBlade(canvas, paint);
                break;
            case MomentKind.Over:
                DrawBlades(canvas, paint, 1);
                break;
            default:
                DrawStar(canvas, paint, time);
                break;
        }

        canvas.Restore();
    }

    private static void DrawBlades(SKCanvas canvas, SKPaint paint, double closed)
    {
        foreach (var side in new[] { -1, 1 })
        {
            canvas.Save();
            canvas.Translate((float)(side * 1.4 * (1 - closed)), 0);
            canvas.RotateDegrees(side * 42);
            DrawBlade(canvas, paint, -0.82f);
            canvas.Restore();
        }
    }

    private static void DrawBlade(SKCanvas canvas, SKPaint paint, float tip)
    {
        using var builder = new SKPathBuilder();
        builder.AddPoly([new SKPoint(0, tip), new SKPoint(0.09f, tip + 0.16f), new SKPoint(0.09f, 0.42f), new SKPoint(0.3f, 0.42f), new SKPoint(0.3f, 0.52f), new SKPoint(0.06f, 0.52f), new SKPoint(0.06f, 0.82f), new SKPoint(-0.06f, 0.82f), new SKPoint(-0.06f, 0.52f), new SKPoint(-0.3f, 0.52f), new SKPoint(-0.3f, 0.42f), new SKPoint(-0.09f, 0.42f), new SKPoint(-0.09f, tip + 0.16f)]);
        using var path = builder.Detach();
        canvas.DrawPath(path, paint);
    }

    private static void DrawBrokenBlade(SKCanvas canvas, SKPaint paint)
    {
        canvas.Save();
        canvas.RotateDegrees(18);
        DrawBlade(canvas, paint, -0.05f);
        canvas.Restore();
        canvas.Save();
        canvas.Translate(0.3f, -0.42f);
        canvas.RotateDegrees(64);
        using var builder = new SKPathBuilder();
        builder.AddPoly([new SKPoint(0, -0.42f), new SKPoint(0.09f, -0.26f), new SKPoint(0.09f, 0.18f), new SKPoint(0.01f, 0.08f), new SKPoint(-0.09f, 0.22f), new SKPoint(-0.09f, -0.26f)]);
        using var path = builder.Detach();
        canvas.DrawPath(path, paint);
        canvas.Restore();
    }

    private static void DrawArrow(SKCanvas canvas, SKPaint paint, double time)
    {
        for (var i = 0; i < 2; i++)
        {
            var y = (float)((i * 0.45) - 0.2 - (0.06 * Math.Sin((time * 5) - i)));
            using var builder = new SKPathBuilder();
            builder.AddPoly([new SKPoint(0, y - 0.45f), new SKPoint(0.6f, y + 0.15f), new SKPoint(0.6f, y + 0.42f), new SKPoint(0, y - 0.14f), new SKPoint(-0.6f, y + 0.42f), new SKPoint(-0.6f, y + 0.15f)]);
            using var path = builder.Detach();
            canvas.DrawPath(path, paint);
        }
    }

    private static void DrawMoon(SKCanvas canvas, SKPaint paint)
    {
        using var full = new SKPathBuilder();
        full.AddCircle(0, 0, 0.72f);
        using var disc = full.Detach();
        using var bite = new SKPathBuilder();
        bite.AddCircle(0.36f, -0.2f, 0.6f);
        using var hole = bite.Detach();
        using var moon = disc.Op(hole, SKPathOp.Difference);
        canvas.DrawPath(moon, paint);
    }

    private static void DrawFire(SKCanvas canvas, SKPaint paint, double time)
    {
        foreach (var (x, height) in new[] { (-0.3, 0.75), (0.3, 0.7), (0, 1.15) })
        {
            var tip = height * (1 + (0.08 * Math.Sin((time * 11) + (x * 9))));
            using var builder = new SKPathBuilder();
            builder.MoveTo((float)x, (float)(0.45 - tip));
            builder.QuadTo((float)(x + 0.42), 0.1f, (float)x, 0.45f);
            builder.QuadTo((float)(x - 0.42), 0.1f, (float)x, (float)(0.45 - tip));
            using var path = builder.Detach();
            canvas.DrawPath(path, paint);
        }

        foreach (var turn in new[] { -14, 14 })
        {
            canvas.Save();
            canvas.Translate(0, 0.6f);
            canvas.RotateDegrees(turn);
            canvas.DrawRoundRect(SKRect.Create(-0.62f, -0.07f, 1.24f, 0.14f), 0.07f, 0.07f, paint);
            canvas.Restore();
        }
    }

    private static void DrawStar(SKCanvas canvas, SKPaint paint, double time)
    {
        canvas.Save();
        canvas.RotateDegrees((float)(4 * Math.Sin(time * 2)));
        using var builder = new SKPathBuilder();
        builder.AddPoly([.. Enumerable.Range(0, 10).Select(i => (Angle: (i * Math.PI / 5) - (Math.PI / 2), Reach: i % 2 == 0 ? 0.85 : 0.38)).Select(p => new SKPoint((float)(Math.Cos(p.Angle) * p.Reach), (float)(Math.Sin(p.Angle) * p.Reach)))]);
        using var path = builder.Detach();
        canvas.DrawPath(path, paint);
        canvas.Restore();
    }
}
