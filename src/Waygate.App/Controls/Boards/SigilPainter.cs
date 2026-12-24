using SkiaSharp;
using Waygate.App.Controls.Painting;
using Waygate.App.Controls.Shaping;

namespace Waygate.App.Controls.Boards;

// Under whoever casts: a ring of candles, a compass on whirling water or a circle of runes.
internal sealed class SigilPainter(SKCanvas canvas, SpriteBatch sprites, EffectStyle style)
{
    private const int Marks = 9;

    public void Draw(SKPoint at, double radius, Tone tone, double share, double time)
    {
        var grown = Ease.Overshoot(Ease.Share(share, 0, 0.25));
        var strength = 1 - Ease.Smooth(Ease.Share(share, 0.65, 0.35));
        var reach = radius * 1.55 * grown;
        sprites.Add(Sprite.Glow, at, reach * 3, 0, tone.ToColor(0.55 * strength), true);
        switch (style.Ring)
        {
            case RingShape.Wave:
                this.DrawCompass(at, reach, tone, strength, time);
                break;
            case RingShape.Sigil:
                this.DrawRunes(at, reach, tone, strength, time);
                break;
            default:
                this.DrawCandles(at, reach, tone, strength, time);
                break;
        }
    }

    private void DrawCandles(SKPoint at, double reach, Tone tone, double strength, double time)
    {
        RingPainter.Draw(canvas, at, reach, reach * 0.05, tone, strength * 0.8, RingShape.Rough, time);
        for (var i = 0; i < Marks; i++)
        {
            var angle = i * Math.Tau / Marks;
            var spot = new SKPoint((float)(at.X + (Math.Cos(angle) * reach)), (float)(at.Y + (Math.Sin(angle) * reach)));
            var flicker = 0.85 + (0.15 * Math.Sin((time * 17) + (i * 2.3)));
            sprites.Add(Sprite.Flame, new SKPoint(spot.X, spot.Y - (float)(reach * 0.14)), reach * 0.46 * flicker, 0, Tone.Mix(style.Tint, tone, 0.35).ToColor(strength), false);
            sprites.Add(Sprite.Glow, spot, reach * 0.8, 0, style.Tint.ToColor(0.5 * strength * flicker), true);
        }
    }

    private void DrawCompass(SKPoint at, double reach, Tone tone, double strength, double time)
    {
        for (var i = 0; i < 3; i++)
        {
            RingPainter.Draw(canvas, at, reach * (1 - (0.25 * i)), reach * 0.05, Tone.Mix(tone, style.Tint, 0.3 * i), strength * (0.9 - (0.2 * i)), RingShape.Wave, time * (i + 1));
        }

        canvas.Save();
        canvas.Translate(at.X, at.Y);
        canvas.RotateRadians((float)(time * 1.6));
        CompassRose.Draw(canvas, (float)(reach * 0.95), (tone * 0.45).ToColor(strength * 0.8), Tone.Mix(tone, Tone.White, 0.4).ToColor(strength * 0.8));
        canvas.Restore();
    }

    private void DrawRunes(SKPoint at, double reach, Tone tone, double strength, double time)
    {
        RingPainter.Draw(canvas, at, reach, reach * 0.07, Tone.Mix(tone, Tone.White, 0.25), strength, RingShape.Sigil, time);
        using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 0.13f, StrokeCap = SKStrokeCap.Round, Color = Tone.Mix(tone, Tone.White, 0.55).ToColor(strength) };
        for (var i = 0; i < Marks; i++)
        {
            canvas.Save();
            canvas.Translate(at.X, at.Y);
            canvas.RotateRadians((float)((i * Math.Tau / Marks) + (time * 0.5)));
            canvas.Translate(0, (float)(-reach * 0.92));
            canvas.Scale((float)(reach * 0.15));
            canvas.DrawPath(Runes.Get(i * 2), paint);
            canvas.Restore();
        }
    }
}
