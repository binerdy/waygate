using SkiaSharp;

namespace Waygate.App.Controls.Painting;

// Instead of mask filters: those keep every shape they ever blurred in the graphics memory, and animations never repeat one.
internal static class Blur
{
    public static SKImageFilter Of(double sigma) => SKImageFilter.CreateBlur((float)sigma, (float)sigma);

    // Everything drawn until Restore is blurred together and added as light.
    public static void SaveLight(SKCanvas canvas, double sigma)
    {
        using var filter = Of(sigma);
        using var paint = new SKPaint { ImageFilter = filter, BlendMode = SKBlendMode.Plus };
        canvas.SaveLayer(paint);
    }
}
