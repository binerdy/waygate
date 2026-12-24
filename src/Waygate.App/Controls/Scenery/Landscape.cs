using SkiaSharp;
using Waygate.App.Controls.Painting;
using Waygate.App.Controls.Shaping;
using Waygate.App.Theming;

namespace Waygate.App.Controls.Scenery;

internal abstract class Landscape(ThemePalette palette) : IDisposable
{
    protected const int PictureWidth = 960;
    protected const int PictureHeight = 600;

    private readonly WeatherPainter weather = new(palette);

    protected Tone Deep { get; } = Tone.Of(palette.StageDeep);

    protected Tone Stage { get; } = Tone.Of(palette.Stage);

    protected Tone Accent { get; } = Tone.Of(palette.Accent);

    protected abstract SKImage Picture { get; }

    // Computes the picture; call it away from the user interface.
    public static Landscape Create(ThemePalette palette, byte[]? content)
    {
        using var data = content is null ? null : SKData.CreateCopy(content);
        using var encoded = data is null ? null : SKImage.FromEncodedData(data);
        Landscape landscape = palette.Id switch
        {
            _ when encoded is not null => new PictureLandscape(palette, Fitting(encoded)),
            "pirate" => new SeaLandscape(palette),
            "wizard" => new SkyLandscape(palette),
            _ => new TavernLandscape(palette),
        };
        _ = landscape.Picture;
        SpriteBatch.Prepare();
        return landscape;
    }

    public void Draw(SKCanvas canvas, SKSize size, double time)
    {
        this.DrawPicture(canvas, size, time);
        this.DrawLife(canvas, size, time);
        this.weather.Draw(canvas, size, time);
    }

    public void Dispose()
    {
        this.Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected static void DrawGlow(SKCanvas canvas, SKPoint at, double radius, Tone tone, double strength)
    {
        using var shader = SKShader.CreateRadialGradient(at, (float)radius, [tone.ToColor(strength), tone.ToColor(strength * 0.35), tone.ToColor(0)], [0, 0.4f, 1], SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shader, BlendMode = SKBlendMode.Plus };
        canvas.DrawCircle(at, (float)radius, paint);
    }

    protected static double Drift(double phase, double time, double pace) => Ease.Fraction(phase + (time * pace));

    protected virtual void DrawPicture(SKCanvas canvas, SKSize size, double time) => canvas.DrawImage(this.Picture, SKRect.Create(size), new SKSamplingOptions(SKFilterMode.Linear));

    protected virtual void Dispose(bool isDisposing)
    {
    }

    protected abstract void DrawLife(SKCanvas canvas, SKSize size, double time);

    // Large photos are reduced once, otherwise every frame has to read all of their pixels.
    private static SKImage Fitting(SKImage picture)
    {
        const double Most = 2200;
        var share = Math.Min(1, Most / Math.Max(picture.Width, picture.Height));
        var info = new SKImageInfo(Math.Max(1, (int)(picture.Width * share)), Math.Max(1, (int)(picture.Height * share)));
        using var surface = SKSurface.Create(info);
        surface.Canvas.DrawImage(picture, SKRect.Create(info.Size), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        return surface.Snapshot();
    }
}
