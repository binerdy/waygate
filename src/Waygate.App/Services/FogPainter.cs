using SkiaSharp;
using Waygate.Core.Catalog;
using Waygate.Infrastructure.Hosting;
using Waygate.Infrastructure.Storage;

namespace Waygate.App.Services;

public sealed class FogPainter : IFogPainter
{
    private const int Quality = 82;

    public PictureContent? Cover(PictureContent picture, MapGrid grid, IReadOnlyList<Cell> uncovered)
    {
        using var original = SKImage.FromEncodedData(picture.Bytes);
        if (original is null)
        {
            return null;
        }

        using var surface = SKSurface.Create(new SKImageInfo(original.Width, original.Height, SKColorType.Rgba8888, SKAlphaType.Opaque));
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Black);

        // Cell by cell without soft edges: not a single pixel of what is covered may get into the picture.
        var frame = SKRect.Create(original.Width, original.Height);
        foreach (var cell in uncovered.Distinct().Where(c => grid.Contains(c)))
        {
            var area = SKRect.Create((float)(grid.OffsetX + (cell.X * grid.CellSize)), (float)(grid.OffsetY + (cell.Y * grid.CellSize)), (float)grid.CellSize, (float)grid.CellSize);
            if (area.IntersectsWith(frame))
            {
                area.Intersect(frame);
                canvas.DrawImage(original, area, area, new SKSamplingOptions(SKFilterMode.Nearest));
            }
        }

        using var covered = surface.Snapshot();
        using var bytes = covered.Encode(SKEncodedImageFormat.Jpeg, Quality);
        return new PictureContent("image/jpeg", bytes.ToArray());
    }
}
