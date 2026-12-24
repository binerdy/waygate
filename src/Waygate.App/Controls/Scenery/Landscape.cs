using SkiaSharp;
using Waygate.App.Controls.Painting;
using Waygate.App.Controls.Shaping;
using Waygate.App.Theming;

namespace Waygate.App.Controls.Scenery;

internal abstract class Landscape(ThemePalette palette)
{
    protected const int PictureWidth = 960;
    protected const int PictureHeight = 600;

    protected Tone Deep { get; } = Tone.Of(palette.StageDeep);

    protected Tone Stage { get; } = Tone.Of(palette.Stage);

    protected Tone Accent { get; } = Tone.Of(palette.Accent);

    protected abstract SKImage Picture { get; }

    // Computes the picture; call it away from the user interface.
    public static Landscape Create(ThemePalette palette)
    {
        Landscape landscape = palette.Id switch
        {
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
        canvas.DrawImage(this.Picture, SKRect.Create(size), new SKSamplingOptions(SKFilterMode.Linear));
        this.DrawLife(canvas, size, time);
    }

    protected static void DrawGlow(SKCanvas canvas, SKPoint at, double radius, Tone tone, double strength)
    {
        using var shader = SKShader.CreateRadialGradient(at, (float)radius, [tone.ToColor(strength), tone.ToColor(strength * 0.35), tone.ToColor(0)], [0, 0.4f, 1], SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shader, BlendMode = SKBlendMode.Plus };
        canvas.DrawCircle(at, (float)radius, paint);
    }

    protected static double Drift(double phase, double time, double pace) => Ease.Fraction(phase + (time * pace));

    protected abstract void DrawLife(SKCanvas canvas, SKSize size, double time);
}
