using SkiaSharp;
using Waygate.App.Theming;

namespace Waygate.App.Controls.Scenery;

// The Dungeon Master's own picture, always covering the window and slowly moving.
internal sealed class PictureLandscape(ThemePalette palette, SKImage picture) : Landscape(palette)
{
    private const double Zoom = 0.05;

    private readonly double darkness = palette.Darkness;

    protected override SKImage Picture => picture;

    protected override void DrawPicture(SKCanvas canvas, SKSize size, double time)
    {
        var scale = Math.Max(size.Width / picture.Width, size.Height / picture.Height) * (1 + Zoom + (Zoom * Math.Sin(time * 0.05)));
        var width = (float)(picture.Width * scale);
        var height = (float)(picture.Height * scale);
        var left = (size.Width - width) * (float)(0.5 + (0.4 * Math.Sin(time * 0.031)));
        var top = (size.Height - height) * (float)(0.5 + (0.4 * Math.Cos(time * 0.037)));
        canvas.DrawImage(picture, SKRect.Create(left, top, width, height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        using var shade = new SKPaint { Color = SKColors.Black.WithAlpha((byte)(255 * this.darkness)) };
        canvas.DrawRect(SKRect.Create(size), shade);
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing)
        {
            picture.Dispose();
        }

        base.Dispose(isDisposing);
    }

    protected override void DrawLife(SKCanvas canvas, SKSize size, double time)
    {
    }
}
