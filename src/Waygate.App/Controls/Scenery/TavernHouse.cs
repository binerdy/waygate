using SkiaSharp;
using Waygate.App.Controls.Painting;
using Waygate.App.Controls.Shaping;

namespace Waygate.App.Controls.Scenery;

// Drawn in its own units: the door sill is at 0,0 and the gable about 175 high.
internal static class TavernHouse
{
    private const float WindowLit = 0.94f;

    private static readonly Tone Plaster = new(0.27, 0.175, 0.125);
    private static readonly Tone Timber = new(0.075, 0.047, 0.042);
    private static readonly Tone Roof = new(0.125, 0.085, 0.105);
    private static readonly Tone Stone = new(0.17, 0.13, 0.135);
    private static readonly Tone Flame = new(1, 0.62, 0.24);
    private static readonly Tone Candle = new(1, 0.86, 0.5);

    private static readonly SKRect[] Windows =
    [
        SKRect.Create(-51, -33, 23, 20), SKRect.Create(28, -33, 23, 20), SKRect.Create(-43, -82, 19, 21), SKRect.Create(-9.5f, -82, 19, 21), SKRect.Create(24, -82, 19, 21),
        SKRect.Create(76, -36, 22, 19), SKRect.Create(116, -36, 22, 19), SKRect.Create(152, -36, 15, 19), SKRect.Create(93, -83, 14, 14), SKRect.Create(-6, -124, 12, 15),
    ];

    private static readonly SKPath Walls = SKPath.ParseSvgPathData("M-60,2 L-60,-48 L60,-48 L60,2 Z M-66,-48 L-66,-94 L0,-160 L66,-94 L66,-48 Z M60,2 L60,-54 L178,-54 L178,2 Z M-112,2 L-112,-26 L-60,-46 L-60,2 Z");

    private static readonly SKPath Beams = SKPath.ParseSvgPathData(
        "M-60,0 L-60,-48 M60,0 L60,-48 M-66,-48 L66,-48 M-66,-94 L66,-94 M-66,-48 L-66,-94 M66,-48 L66,-94 M-17,-48 L-17,-94 M17,-48 L17,-94 M-66,-94 L-50,-48 M66,-94 L50,-48 " +
        "M-40,-120 L40,-120 M0,-94 L0,-106 M0,-128 L0,-156 M-24,-94 L-40,-120 M24,-94 L40,-120 M-22,0 L-22,-46 M22,0 L22,-46 " +
        "M68,0 L68,-52 M106,0 L106,-52 M145,0 L145,-52 M176,0 L176,-52 M68,-10 L176,-10 M-86,0 L-86,-34 M-110,0 L-110,-26");

    private static readonly SKPath Roofs = SKPath.ParseSvgPathData("M54,-50 L70,-114 L172,-114 L188,-50 Z M-120,-22 L-58,-52 L-58,-60 L-120,-29 Z");

    private static readonly SKPath Gable = SKPath.ParseSvgPathData("M0,-176 L-80,-88 L-73,-82 L0,-161 L73,-82 L80,-88 Z");

    private static readonly SKPath RoofLight = SKPath.ParseSvgPathData("M0,-176 L-80,-88 M70,-114 L172,-114 M-58,-60 L-120,-29");

    private static readonly SKPath Chimney = SKPath.ParseSvgPathData("M138,-102 L138,-150 L135,-150 L135,-157 L161,-157 L161,-150 L158,-150 L158,-102 Z");

    private static readonly SKPath Dormer = SKPath.ParseSvgPathData("M88,-64 L88,-88 L100,-100 L112,-88 L112,-64 Z");

    private static readonly SKPath Door = SKPath.ParseSvgPathData("M-11,1 L-11,-24 C-11,-39 11,-39 11,-24 L11,1 Z");

    private static readonly SKPath Mug = SKPath.ParseSvgPathData("M-6,-5 L4,-5 L4,7 L-6,7 Z M4,-2 L9,-2 L9,4 L4,4 L4,2 L7,2 L7,0 L4,0 Z M-7,-6 C-7,-10 -3,-10 -2,-8 C0,-11 4,-9 5,-6 Z");

    public static SKPoint ChimneyTop => new(148, -158);

    public static void Draw(SKCanvas canvas, double time)
    {
        using var paint = new SKPaint { IsAntialias = true };
        Fill(canvas, paint, Chimney, Stone);
        Fill(canvas, paint, Walls, Plaster, -160);
        Fill(canvas, paint, Roofs, Roof, -114);
        DrawShingles(canvas, paint);
        Stroke(canvas, paint, Beams, Timber.ToColor(), 3.4f);
        Fill(canvas, paint, Dormer, Plaster * 0.9);
        Fill(canvas, paint, Gable, Roof * 0.85);
        Stroke(canvas, paint, RoofLight, new SKColor(196, 150, 150, 70), 1.4f);
        for (var i = 0; i < Windows.Length; i++)
        {
            DrawWindow(canvas, paint, Windows[i], time, i);
        }

        DrawDoor(canvas, paint, time);
        DrawBarrels(canvas, paint);
        DrawSign(canvas, paint, time);
    }

    public static double Flicker(double time, double phase) =>
        0.86 + (0.06 * Math.Sin((time * 5.3) + phase)) + (0.04 * Math.Sin((time * 12.9) + (phase * 3))) + (0.05 * Math.Sin((time * 1.7) + phase));

    private static void Fill(SKCanvas canvas, SKPaint paint, SKPath path, Tone tone, float top = 0)
    {
        using var shader = top < 0 ? SKShader.CreateLinearGradient(new SKPoint(0, top), SKPoint.Empty, [(tone * 0.5).ToColor(), tone.ToColor()], SKShaderTileMode.Clamp) : null;
        paint.Style = SKPaintStyle.Fill;
        paint.Color = tone.ToColor();
        paint.Shader = shader;
        canvas.DrawPath(path, paint);
        paint.Shader = null;
    }

    private static void Stroke(SKCanvas canvas, SKPaint paint, SKPath path, SKColor color, float width)
    {
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = width;
        paint.Color = color;
        canvas.DrawPath(path, paint);
        paint.Style = SKPaintStyle.Fill;
    }

    private static void DrawShingles(SKCanvas canvas, SKPaint paint)
    {
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = 1;
        paint.Color = new SKColor(8, 5, 8, 110);
        for (var row = 1; row < 7; row++)
        {
            var y = -114 + (row * 9.2f);
            var reach = (y + 114) * 0.25f;
            canvas.DrawLine(70 - reach, y, 172 + reach, y, paint);
        }

        paint.Style = SKPaintStyle.Fill;
    }

    private static void DrawWindow(SKCanvas canvas, SKPaint paint, SKRect frame, double time, int index)
    {
        var power = Flicker(time * 0.7, index * 2.3);
        var middle = new SKPoint(frame.MidX, frame.MidY);
        using (var shader = SKShader.CreateRadialGradient(new SKPoint(frame.MidX, frame.Bottom - 4), frame.Height * 1.25f, [Candle.ToColor(WindowLit), (Flame * power).ToColor(WindowLit)], SKShaderTileMode.Clamp))
        {
            paint.Shader = shader;
            canvas.DrawRect(frame, paint);
            paint.Shader = null;
        }

        DrawGuest(canvas, paint, frame, time, index);
        paint.Color = Timber.ToColor();
        canvas.DrawRect(SKRect.Create(frame.MidX - 0.8f, frame.Top, 1.6f, frame.Height), paint);
        canvas.DrawRect(SKRect.Create(frame.Left, frame.MidY - 0.8f, frame.Width, 1.6f), paint);
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = 2.4f;
        canvas.DrawRect(frame, paint);
        paint.Style = SKPaintStyle.Fill;
        Glow(canvas, middle, frame.Width * 2.1f, 0.34 * power);
    }

    private static void DrawGuest(SKCanvas canvas, SKPaint paint, SKRect frame, double time, int index)
    {
        var walk = Ease.Fraction((time * 0.021) + (index * 0.37)) * 5;
        if (walk > 1)
        {
            return;
        }

        canvas.Save();
        canvas.ClipRect(frame);
        var at = new SKPoint(frame.Left - 8 + ((frame.Width + 16) * (float)walk), frame.MidY + 1);
        paint.Color = Timber.ToColor(0.85);
        canvas.DrawCircle(at.X, at.Y - 2, 3.6f, paint);
        canvas.DrawOval(at.X, at.Y + 11, 7, 10, paint);
        canvas.Restore();
    }

    private static void DrawDoor(SKCanvas canvas, SKPaint paint, double time)
    {
        var power = Flicker(time, 1);
        using (var shader = SKShader.CreateLinearGradient(new SKPoint(0, -34), SKPoint.Empty, [(Flame * 0.85).ToColor(), Candle.ToColor()], SKShaderTileMode.Clamp))
        {
            paint.Shader = shader;
            canvas.DrawPath(Door, paint);
            paint.Shader = null;
        }

        Stroke(canvas, paint, Door, Timber.ToColor(), 3);
        paint.Color = (Timber * 1.5).ToColor();
        using var leaf = SKPath.ParseSvgPathData("M-11,1 L-11,-24 C-11,-30 -8,-33 -5,-34 L-4,3 Z");
        canvas.DrawPath(leaf, paint);
        Glow(canvas, new SKPoint(0, -14), 62, 0.5 * power);
        foreach (var side in (ReadOnlySpan<int>)[-18, 18])
        {
            paint.Color = Candle.ToColor();
            canvas.DrawRoundRect(side - 1.8f, -34, 3.6f, 6, 1.2f, 1.2f, paint);
            Glow(canvas, new SKPoint(side, -31), 20, 0.7 * Flicker(time, side));
        }
    }

    private static void DrawBarrels(SKCanvas canvas, SKPaint paint)
    {
        foreach (var (x, y) in (ReadOnlySpan<(float, float)>)[(-77, 1), (-92, 1), (-84.5f, -15)])
        {
            paint.Color = (Plaster * 0.75).ToColor();
            canvas.DrawRoundRect(x - 7, y - 16, 14, 16, 4, 6, paint);
            paint.Color = Timber.ToColor();
            canvas.DrawRect(SKRect.Create(x - 7, y - 13, 14, 1.4f), paint);
            canvas.DrawRect(SKRect.Create(x - 7, y - 5, 14, 1.4f), paint);
        }
    }

    private static void DrawSign(SKCanvas canvas, SKPaint paint, double time)
    {
        paint.Color = Timber.ToColor();
        canvas.DrawRect(SKRect.Create(-152, -74, 4.5f, 80), paint);
        canvas.DrawRect(SKRect.Create(-152, -70, 40, 3.4f), paint);
        canvas.Save();
        canvas.Translate(-128, -67);
        canvas.RotateDegrees((float)((Math.Sin(time * 1.1) * 5) + (Math.Sin(time * 0.37) * 3)));
        canvas.DrawRect(SKRect.Create(-9, 0, 1, 6), paint);
        canvas.DrawRect(SKRect.Create(8, 0, 1, 6), paint);
        paint.Color = (Plaster * 0.95).ToColor();
        canvas.DrawRoundRect(-14, 5, 28, 26, 3, 3, paint);
        paint.Color = (Flame * 0.92).ToColor();
        canvas.Translate(-1, 18);
        canvas.DrawPath(Mug, paint);
        canvas.Restore();
        Glow(canvas, new SKPoint(-128, -48), 34, 0.22);
    }

    private static void Glow(SKCanvas canvas, SKPoint at, float radius, double strength)
    {
        using var shader = SKShader.CreateRadialGradient(at, radius, [Flame.ToColor(strength), Flame.ToColor(strength * 0.3), Flame.ToColor(0)], [0, 0.4f, 1], SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shader, BlendMode = SKBlendMode.Plus };
        canvas.DrawCircle(at, radius, paint);
    }
}
