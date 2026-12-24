using SkiaSharp;
using Waygate.App.Controls.Painting;
using Waygate.App.Controls.Shaping;

namespace Waygate.App.Controls.Throwing;

internal abstract class StageSet(Arena arena)
{
    public abstract StageLight Light { get; }

    public abstract Entrance Entrance { get; }

    protected double Reach { get; } = arena.HalfWidth * 2.2;

    protected abstract SKImage Floor { get; }

    public static StageSet For(string themeId, Arena arena, int seed) => themeId switch
    {
        "pirate" => new DeckSet(arena, seed),
        "wizard" => new RuneSet(arena, seed),
        _ => new TavernSet(arena, seed),
    };

    // The floor takes a moment to compute, so the show asks for it before the first frame.
    public void Prepare() => _ = this.Floor;

    public virtual (double Tilt, double Roll) Sway(double time) => default;

    public abstract void DrawFloor(StageMoment moment, IReadOnlyList<Impact> impacts);

    public abstract void DrawAir(StageMoment moment);

    protected static double Flicker(double time) => 0.86 + (0.07 * Math.Sin(time * 9.1)) + (0.05 * Math.Sin((time * 23.7) + 1)) + (0.04 * Math.Sin((time * 5.3) + 2));

    protected static void DrawPool(StageMoment moment, Vec center, double radius, Tone tone, double strength, SKBlendMode mode = SKBlendMode.Plus)
    {
        ArgumentNullException.ThrowIfNull(moment);
        using var shader = SKShader.CreateRadialGradient(default, (float)radius, [tone.ToColor(strength), tone.ToColor(strength * 0.45), tone.ToColor(strength * 0.1), tone.ToColor(0)], [0, 0.35f, 0.7f, 1], SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shader, BlendMode = mode };
        moment.Canvas.Save();
        moment.Canvas.Concat(moment.Lens.Plane(center, Vec.AxisX, Vec.AxisY));
        moment.Canvas.DrawCircle(0, 0, (float)radius, paint);
        moment.Canvas.Restore();
    }

    protected void DrawDisc(StageMoment moment)
    {
        ArgumentNullException.ThrowIfNull(moment);
        var image = this.Floor;
        var opacity = moment.Opacity;
        var reach = (float)this.Reach;
        var place = SKMatrix.CreateScaleTranslation(reach * 2 / image.Width, -reach * 2 / image.Height, -reach, reach);
        using var picture = SKShader.CreateImage(image, SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear), place);
        using var fade = SKShader.CreateRadialGradient(default, reach, [Tone.White.ToColor(opacity), Tone.White.ToColor(opacity * 0.94), Tone.White.ToColor(opacity * 0.42), Tone.White.ToColor(0)], [0, 0.45f, 0.78f, 1], SKShaderTileMode.Clamp);
        using var shader = SKShader.CreateBlend(SKBlendMode.DstIn, picture, fade);
        using var paint = new SKPaint { Shader = shader };
        moment.Canvas.Save();
        moment.Canvas.Concat(moment.Lens.Plane(Vec.Zero, Vec.AxisX, Vec.AxisY));
        moment.Canvas.DrawCircle(0, 0, reach, paint);
        moment.Canvas.Restore();
    }
}
