using SkiaSharp;
using Waygate.App.Controls.Painting;
using Waygate.App.Controls.Shaping;
using Waygate.App.Theming;
using Waygate.Core.Campaigns;

namespace Waygate.App.Controls.Scenery;

// What a Dungeon Master may add to a background: everything is computed from the time, so nothing has to be remembered.
internal sealed class WeatherPainter(ThemePalette palette)
{
    private readonly string[] kinds = palette.Animations.Split(',', StringSplitOptions.RemoveEmptyEntries);
    private readonly Tone accent = Tone.Of(palette.Accent);

    public void Draw(SKCanvas canvas, SKSize size, double time)
    {
        if (this.kinds.Length == 0)
        {
            return;
        }

        var sprites = new SpriteBatch();
        foreach (var (index, kind) in this.kinds.Index())
        {
            var chance = new Chance(Chance.SeedOf(kind) + index);
            switch (kind)
            {
                case LookAnimation.Snow: Snow(sprites, size, time, chance); break;
                case LookAnimation.Rain: Rain(canvas, size, time, chance); break;
                case LookAnimation.Embers: this.Embers(sprites, size, time, chance); break;
                case LookAnimation.Fireflies: Fireflies(sprites, size, time, chance); break;
                case LookAnimation.Stars: Stars(sprites, size, time, chance); break;
                case LookAnimation.Mist: Mist(sprites, size, time, chance); break;
                case LookAnimation.Leaves: this.Leaves(sprites, size, time, chance); break;
                case LookAnimation.Bubbles: Bubbles(sprites, size, time, chance); break;
            }
        }

        sprites.Draw(canvas);
    }

    private static SKPoint At(SKSize size, double x, double y) => new((float)(size.Width * x), (float)(size.Height * y));

    // From just above to just below the window and around the sides, so nothing pops in or out.
    private static double Wrap(double value) => (Ease.Fraction(value) * 1.2) - 0.1;

    private static void Snow(SpriteBatch sprites, SKSize size, double time, Chance chance)
    {
        for (var i = 0; i < 150; i++)
        {
            var near = chance.Next();
            var x = Wrap(chance.Next() + (time * 0.008 * (0.4 + near)) + (0.02 * Math.Sin((time * chance.Between(0.3, 0.9)) + i)));
            var y = Wrap(chance.Next() + (time * (0.025 + (0.05 * near))));
            sprites.Add(Sprite.Glow, At(size, x, y), size.Height * (0.006 + (0.018 * near)), 0, Tone.White.ToColor(0.35 + (0.5 * near)), false);
        }
    }

    private static void Rain(SKCanvas canvas, SKSize size, double time, Chance chance)
    {
        using var builder = new SKPathBuilder();
        for (var i = 0; i < 190; i++)
        {
            var near = chance.Next();
            var y = Wrap(chance.Next() + (time * (0.9 + (0.7 * near))));
            var x = Wrap(chance.Next() - (y * 0.08));
            var length = 0.02 + (0.035 * near);
            builder.MoveTo(At(size, x, y));
            builder.LineTo(At(size, x - (length * 0.08), y + length));
        }

        using var path = builder.Detach();
        using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = Math.Max(1, size.Height * 0.0014f), Color = new Tone(0.72, 0.82, 0.95).ToColor(0.3) };
        canvas.DrawPath(path, paint);
    }

    private static void Fireflies(SpriteBatch sprites, SKSize size, double time, Chance chance)
    {
        var tone = new Tone(0.86, 1, 0.42);
        for (var i = 0; i < 42; i++)
        {
            var x = chance.Next() + (0.05 * Math.Sin((time * chance.Between(0.1, 0.35)) + i));
            var y = chance.Between(0.35, 0.98) + (0.04 * Math.Sin((time * chance.Between(0.15, 0.5)) + (i * 2.3)));
            var light = Math.Pow(Math.Max(0, Math.Sin((time * chance.Between(0.5, 1.1)) + (i * 1.9))), 2);
            sprites.Add(Sprite.Glow, At(size, x, y), size.Height * 0.045, 0, tone.ToColor(0.32 * light), true);
            sprites.Add(Sprite.Glow, At(size, x, y), size.Height * 0.011, 0, Tone.Mix(tone, Tone.White, 0.5).ToColor(0.95 * light), true);
        }
    }

    private static void Stars(SpriteBatch sprites, SKSize size, double time, Chance chance)
    {
        for (var i = 0; i < 120; i++)
        {
            var isLarge = i % 9 == 0;
            var light = 0.45 + (0.55 * Math.Sin((time * chance.Between(0.4, 1.6)) + (i * 1.3)));
            sprites.Add(isLarge ? Sprite.Star : Sprite.Glow, At(size, chance.Next(), chance.Next() * 0.8), size.Height * (isLarge ? 0.03 : chance.Between(0.005, 0.011)), 0, new Tone(0.93, 0.93, 1).ToColor(Math.Max(0.1, light)), true);
        }
    }

    private static void Mist(SpriteBatch sprites, SKSize size, double time, Chance chance)
    {
        for (var i = 0; i < 26; i++)
        {
            var x = (Ease.Fraction(chance.Next() + (time * chance.Between(0.003, 0.009))) * 1.8) - 0.4;
            var y = chance.Between(0.55, 1.05);
            sprites.Add(Sprite.Puff, At(size, x, y), size.Height * chance.Between(0.5, 0.95), (time * 0.02) + i, new Tone(0.8, 0.85, 0.92).ToColor(0.085), false);
        }
    }

    private static void Bubbles(SpriteBatch sprites, SKSize size, double time, Chance chance)
    {
        for (var i = 0; i < 46; i++)
        {
            var large = chance.Next();
            var y = 1 - Wrap(chance.Next() + (time * (0.02 + (0.03 * large))));
            var x = chance.Next() + (0.012 * Math.Sin((time * chance.Between(0.8, 1.8)) + i));
            sprites.Add(Sprite.Bubble, At(size, x, y), size.Height * (0.008 + (0.026 * large * large)), 0, new Tone(0.78, 0.93, 1).ToColor(0.5), false);
        }
    }

    private void Embers(SpriteBatch sprites, SKSize size, double time, Chance chance)
    {
        for (var i = 0; i < 70; i++)
        {
            var share = Ease.Fraction(chance.Next() + (time * chance.Between(0.03, 0.09)));
            var x = chance.Next() + (0.05 * share * Math.Sin((time * chance.Between(0.6, 1.4)) + i));
            var light = Math.Sin(share * Math.PI) * (0.6 + (0.4 * Math.Sin((time * 7) + (i * 3))));
            sprites.Add(Sprite.Glow, At(size, x, 1.03 - (share * 0.95)), size.Height * chance.Between(0.007, 0.018), 0, Tone.Mix(this.accent, new Tone(1, 0.42, 0.12), 0.6).ToColor(light), true);
        }
    }

    private void Leaves(SpriteBatch sprites, SKSize size, double time, Chance chance)
    {
        for (var i = 0; i < 40; i++)
        {
            var near = chance.Next();
            var y = Wrap(chance.Next() + (time * (0.03 + (0.035 * near))));
            var x = Wrap(chance.Next() + (time * 0.015) + (0.035 * Math.Sin((time * chance.Between(0.6, 1.2)) + i)));
            var turn = (time * chance.Between(-1.2, 1.2)) + (i * 1.7);
            var tone = Tone.Mix(this.accent, i % 2 == 0 ? new Tone(0.72, 0.3, 0.16) : new Tone(0.62, 0.55, 0.2), 0.55);
            sprites.Add(Sprite.Shard, At(size, x, y), size.Height * (0.016 + (0.022 * near)) * (0.75 + (0.25 * Math.Sin(turn * 1.6))), turn, tone.ToColor(0.6 + (0.3 * near)), false);
        }
    }
}
