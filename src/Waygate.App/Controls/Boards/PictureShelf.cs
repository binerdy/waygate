using SkiaSharp;
using Waygate.Core.Battles;

namespace Waygate.App.Controls.Boards;

internal sealed class PictureShelf(Action changed)
{
    private const int LargestSide = 4096;
    private const int PortraitSide = 256;

    private readonly Dictionary<string, (SKImage Full, SKImage Portrait, SKSize Size)?> ready = [];

    public Func<string, Task<byte[]?>>? Loader { get; set; }

    public SKImage? Full(string? id) => this.Get(id)?.Full;

    public SKImage? Portrait(string? id) => this.Get(id)?.Portrait;

    // In pixels of the original, which the grid is measured in, even when a huge picture is kept smaller.
    public SKSize SizeOf(string? id) => this.Get(id)?.Size ?? SKSize.Empty;

    internal static (SKImage Full, SKImage Portrait, SKSize Size)? Decode(byte[] bytes)
    {
        using var encoded = SKImage.FromEncodedData(bytes);
        if (encoded is null)
        {
            return null;
        }

        var share = Math.Min(1f, LargestSide / (float)Math.Max(encoded.Width, encoded.Height));
        var full = Draw(encoded, Math.Max(1, (int)(encoded.Width * share)), Math.Max(1, (int)(encoded.Height * share)), SKRect.Create(encoded.Width, encoded.Height));
        return (full, Draw(encoded, PortraitSide, PortraitSide, FaceOf(encoded)), new SKSize(encoded.Width, encoded.Height));
    }

    internal static byte[]? Face(byte[] bytes, int side)
    {
        using var encoded = SKImage.FromEncodedData(bytes);
        if (encoded is null)
        {
            return null;
        }

        using var face = Draw(encoded, side, side, FaceOf(encoded));
        using var png = face.Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }

    internal static byte[]? Fit(byte[] bytes, int width)
    {
        using var encoded = SKImage.FromEncodedData(bytes);
        if (encoded is null)
        {
            return null;
        }

        var share = Math.Min(1f, width / (float)encoded.Width);
        using var small = Draw(encoded, Math.Max(1, (int)(encoded.Width * share)), Math.Max(1, (int)(encoded.Height * share)), SKRect.Create(encoded.Width, encoded.Height));
        using var jpeg = small.Encode(SKEncodedImageFormat.Jpeg, 85);
        return jpeg.ToArray();
    }

    // Faces are usually near the top of a tall portrait.
    private static SKRect FaceOf(SKImage image)
    {
        var side = Math.Min(image.Width, image.Height);
        return SKRect.Create((image.Width - side) / 2f, (image.Height - side) * 0.2f, side, side);
    }

    private static SKImage Draw(SKImage image, int width, int height, SKRect source)
    {
        using var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        surface.Canvas.DrawImage(image, source, SKRect.Create(width, height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        return surface.Snapshot();
    }

    private (SKImage Full, SKImage Portrait, SKSize Size)? Get(string? id)
    {
        if (id is null || this.Loader is null)
        {
            return null;
        }

        if (this.ready.TryGetValue(id, out var pictures))
        {
            return pictures;
        }

        this.ready[id] = null;
        _ = this.LoadAsync(id, this.Loader);
        return null;
    }

    private async Task LoadAsync(string id, Func<string, Task<byte[]?>> loader)
    {
        if (await loader(id) is not { } bytes)
        {
            // It may arrive later, for example after a reconnect.
            await Task.Delay(TimeSpan.FromSeconds(4));
            this.ready.Remove(id);
            changed();
            return;
        }

        var picture = await Task.Run(() => Decode(bytes));
        foreach (var old in this.ready.Keys.Where(k => k != id && Fog.AreSameMap(k, id)).ToList())
        {
            this.ready[old]?.Full.Dispose();
            this.ready[old]?.Portrait.Dispose();
            this.ready.Remove(old);
        }

        this.ready[id] = picture;
        changed();
    }
}
