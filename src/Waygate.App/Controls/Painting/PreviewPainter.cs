using SkiaSharp;
using Waygate.App.Controls.Shaping;
using Waygate.App.Controls.Throwing;
using Waygate.App.Theming;
using Waygate.Core.Dice;

namespace Waygate.App.Controls.Painting;

internal static class PreviewPainter
{
    private const double Hover = 1.75;

    public static void Draw(SKCanvas canvas, SKSize size, int sides, string? skinId, ThemePalette palette, double time, bool isInviting, bool isTouched)
    {
        var skin = DiceSkin.Find(skinId);
        var material = DieMaterial.Of(skin);
        var look = DiceCast.Look(sides, sides, material, ResultPlate.NumberFont(palette));
        var side = Math.Min(size.Width, size.Height);
        var beat = isInviting ? 0.5 + (0.5 * Math.Sin(time * 2.6)) : 0;
        var grown = 1 + (0.045 * beat) + (isTouched ? 0.06 : 0);
        var middle = new SKPoint(size.Width / 2, (float)((size.Height / 2) - (side * 0.045)));
        var lens = new Lens(new Vec(0, 0, Hover), 0.8, 9, 0, side * 2.75 * grown, middle);
        if (isInviting || isTouched)
        {
            DrawHalo(canvas, middle, side, material, beat, isTouched);
        }

        var spin = Turn.About(new Vec(0.18, 0.25, 1), time * (isInviting ? 0.9 : 0.6));
        var towards = Turn.About(Vec.AxisX, 0.62);
        var start = Facing(look.Solid, look.Result);
        var pose = new Pose(new Vec(0, 0, Hover + (0.07 * Math.Sin(time * 1.7))), (towards * spin * start).Normalized());
        var painter = new DiePainter(canvas, lens, StageLight.For(palette.Id));
        canvas.SaveLayer();
        painter.DrawShadow(look, pose, 0.9);
        FadeEdges(canvas, size, side);
        canvas.Restore();
        painter.Draw(look, pose, DieMood.Plain with { Glow = isInviting ? 0.25 + (0.45 * beat) : 0.1 });
    }

    private static Turn Facing(Solid solid, int value)
    {
        var reading = solid.Readings.First(r => r.Value == value);
        return Turn.Between(solid.ReadsCorners ? -reading.Up : reading.Axis, Vec.AxisZ);
    }

    private static void FadeEdges(SKCanvas canvas, SKSize size, float side)
    {
        using var shader = SKShader.CreateRadialGradient(new SKPoint(size.Width / 2, size.Height / 2), side * 0.5f, [SKColors.White, SKColors.White, SKColors.Transparent], [0, 0.6f, 1], SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shader, BlendMode = SKBlendMode.DstIn };
        canvas.DrawPaint(paint);
    }

    private static void DrawHalo(SKCanvas canvas, SKPoint middle, float side, DieMaterial material, double beat, bool isTouched)
    {
        var strength = 0.2 + (0.22 * beat) + (isTouched ? 0.15 : 0);
        using var shader = SKShader.CreateRadialGradient(middle, side * 0.5f, [material.Edge.ToColor(strength), material.Edge.ToColor(strength * 0.35), material.Edge.ToColor(0)], [0.3f, 0.62f, 1], SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shader, IsAntialias = true };
        canvas.DrawCircle(middle, side * 0.5f, paint);
    }
}
