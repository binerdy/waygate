using SkiaSharp;
using Waygate.App.Controls.Painting;
using Waygate.App.Controls.Shaping;

namespace Waygate.App.Controls.Boards;

internal sealed class WordPainter(SKCanvas canvas, SpriteBatch sprites, EffectStyle style, string displayFont)
{
    public static double SizeOf(bool isNumber, double unit) => isNumber ? Math.Clamp(unit * 0.78, 24, 76) : Math.Clamp(unit * 0.32, 14, 26);

    public void Draw(string text, SKPoint at, double size, Tone tone, double share, bool isStruckOut)
    {
        var grown = Math.Max(0.05, Ease.Overshoot(Ease.Share(share, 0, 0.16)));
        var fade = 1 - Ease.Smooth(Ease.Share(share, 0.68, 0.32));
        using var font = Fonts.For(text, displayFont, size, true);
        var width = font.MeasureText(text);
        canvas.Save();
        canvas.Translate(at.X, at.Y);
        canvas.Scale((float)grown);
        if (style.Ring == RingShape.Rough)
        {
            canvas.RotateDegrees((float)(-7 * (1 - Ease.Out(share * 2.5))));
        }

        if (style.Ring == RingShape.Sigil)
        {
            for (var i = -1; i <= 1; i++)
            {
                sprites.Add(Sprite.Glow, new SKPoint(i * width * 0.32f, (float)(-size * 0.35)), Math.Max(width * 0.75, size * 2), 0, tone.ToColor(0.4 * fade), true);
            }

            sprites.Draw(canvas);
        }

        using var paint = new SKPaint { IsAntialias = true, StrokeJoin = SKStrokeJoin.Round, StrokeWidth = (float)(size * 0.2) };
        foreach (var isOutline in new[] { true, false })
        {
            paint.Style = isOutline ? SKPaintStyle.Stroke : SKPaintStyle.Fill;
            paint.Color = isOutline ? SKColors.Black.WithAlpha((byte)(215 * fade)) : tone.ToColor(fade);
            this.DrawLetters(text, font, width, share, paint);
        }

        if (isStruckOut)
        {
            var reach = (float)Ease.Out(Ease.Share(share, 0.12, 0.25));
            paint.Color = Tone.White.ToColor(fade);
            canvas.DrawRect(SKRect.Create(-width / 2, (float)(-size * 0.36), width * reach, Math.Max(2, (float)(size * 0.1))), paint);
        }

        canvas.Restore();
    }

    private void DrawLetters(string text, SKFont font, float width, double share, SKPaint paint)
    {
        if (style.Ring != RingShape.Wave)
        {
            canvas.DrawText(text, 0, 0, SKTextAlign.Center, font, paint);
            return;
        }

        var x = -width / 2;
        for (var i = 0; i < text.Length; i++)
        {
            var letter = text[i].ToString();
            canvas.DrawText(letter, x, (float)(font.Size * 0.12 * Math.Sin((i * 0.9) + (share * 9))), SKTextAlign.Left, font, paint);
            x += font.MeasureText(letter);
        }
    }
}
