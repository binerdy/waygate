using SkiaSharp;
using Waygate.App.Controls.Painting;

namespace Waygate.App.Controls.Boards;

internal static class RingPainter
{
    private const int Parts = 72;

    public static void Draw(SKCanvas canvas, SKPoint at, double radius, double width, Tone tone, double strength, RingShape shape, double time)
    {
        if (strength <= 0 || width <= 0.1 || radius < 1)
        {
            return;
        }

        using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = (float)width, StrokeJoin = SKStrokeJoin.Round, Color = tone.ToColor(strength) };
        switch (shape)
        {
            case RingShape.Wave:
                DrawWave(canvas, at, radius, time, paint);
                paint.StrokeWidth *= 0.4f;
                paint.Color = Tone.White.ToColor(strength * 0.7);
                DrawWave(canvas, at, radius * 0.86, -time * 1.4, paint);
                break;
            case RingShape.Sigil:
                DrawSigil(canvas, at, radius, time, paint);
                break;
            default:
                DrawRough(canvas, at, radius, paint);
                break;
        }
    }

    private static void DrawWave(SKCanvas canvas, SKPoint at, double radius, double time, SKPaint paint) =>
        DrawShape(canvas, at, a => radius * (1 + (0.055 * Math.Sin((a * 9) + (time * 6)))), paint);

    private static void DrawRough(SKCanvas canvas, SKPoint at, double radius, SKPaint paint)
    {
        DrawShape(canvas, at, a => radius * (1 + (0.02 * Math.Sin(a * 13)) + (0.018 * Math.Sin((a * 29) + 1))), paint);
        using var dash = SKPathEffect.CreateDash([(float)(radius * 0.05), (float)(radius * 0.21)], 0);
        paint.PathEffect = dash;
        paint.StrokeWidth *= 0.7f;
        canvas.DrawCircle(at, (float)(radius * 1.14), paint);
        paint.PathEffect = null;
    }

    private static void DrawSigil(SKCanvas canvas, SKPoint at, double radius, double time, SKPaint paint)
    {
        paint.StrokeWidth *= 0.5f;
        canvas.DrawCircle(at, (float)radius, paint);
        canvas.DrawCircle(at, (float)(radius * 0.84), paint);
        for (var side = 0; side < 2; side++)
        {
            using var builder = new SKPathBuilder();
            builder.AddPoly([.. Enumerable.Range(0, 3).Select(i => Spot(at, radius * 0.84, (time * (side == 0 ? 0.8 : -0.8)) + (side * Math.PI) + (i * Math.Tau / 3)))]);
            using var triangle = builder.Detach();
            canvas.DrawPath(triangle, paint);
        }
    }

    private static void DrawShape(SKCanvas canvas, SKPoint at, Func<double, double> radius, SKPaint paint)
    {
        using var builder = new SKPathBuilder();
        builder.AddPoly([.. Enumerable.Range(0, Parts).Select(i => i * Math.Tau / Parts).Select(a => Spot(at, radius(a), a))]);
        using var path = builder.Detach();
        canvas.DrawPath(path, paint);
    }

    private static SKPoint Spot(SKPoint at, double radius, double angle) => new((float)(at.X + (Math.Cos(angle) * radius)), (float)(at.Y + (Math.Sin(angle) * radius)));
}
