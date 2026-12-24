using SkiaSharp;

namespace Waygate.App.Controls.Painting;

internal static class CompassRose
{
    public static void Draw(SKCanvas canvas, float radius, SKColor dark, SKColor light)
    {
        using var paint = new SKPaint { IsAntialias = true };
        foreach (var isMain in new[] { false, true })
        {
            for (var i = 0; i < 4; i++)
            {
                canvas.Save();
                canvas.RotateDegrees((i * 90) + (isMain ? 0 : 45));
                var length = isMain ? radius : radius * 0.62f;
                var waist = radius * (isMain ? 0.17f : 0.13f);
                DrawHalf(canvas, paint, dark, length, waist);
                DrawHalf(canvas, paint, light, length, -waist);
                canvas.Restore();
            }
        }
    }

    private static void DrawHalf(SKCanvas canvas, SKPaint paint, SKColor color, float length, float waist)
    {
        using var builder = new SKPathBuilder();
        builder.AddPoly([new SKPoint(0, 0), new SKPoint(waist, waist < 0 ? -waist : waist), new SKPoint(0, length)]);
        using var path = builder.Detach();
        paint.Color = color;
        canvas.DrawPath(path, paint);
    }
}
