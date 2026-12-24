using SkiaSharp;
using Waygate.App.Controls.Painting;
using Waygate.App.Controls.Shaping;
using Waygate.App.Theming;

namespace Waygate.App.Controls.Scenery;

internal sealed class SeaLandscape(ThemePalette palette) : Landscape(palette)
{
    private const double Horizon = 0.66;
    private const int Stars = 80;

    private const string Night = """
        half4 main(float2 at) {
            float2 p = at / size;
            float aspect = size.x / size.y;
            float2 q = float2(p.x * aspect, p.y);
            half3 sky = mix(b.rgb, a.rgb, half(smoothstep(0.0, 0.68, p.y)));
            float cloud = fbm(q * float2(2.2, 5.5) + fbm(q * 3.0, float2(1000.0)), float2(1000.0));
            float moon = length(q - float2(0.76 * aspect, 0.2));
            sky += c.rgb * half(0.42 * exp(-moon * 3.6));
            sky = mix(sky, sky * 0.55 + c.rgb * half(0.13 * exp(-moon * 2.2)), half(smoothstep(0.42, 0.72, cloud) * 0.9));
            sky += c.rgb * half(0.1 * exp(-abs(p.y - 0.66) * 16.0));
            half3 sea = mix(a.rgb * 0.62, b.rgb * 0.8, half(smoothstep(0.66, 1.0, p.y)));
            half3 tint = p.y < 0.66 ? sky : sea;
            return half4(tint * half(1.0 - 0.28 * smoothstep(0.4, 0.8, length(p - 0.5))), 1);
        }
        """;

    private static readonly Tone Moon = new(0.78, 0.92, 0.95);

    protected override SKImage Picture => Textures.Get("sea", Night, PictureWidth, PictureHeight, Tone.Mix(this.Stage, new Tone(0.12, 0.34, 0.42), 0.45), this.Deep, new Tone(0.5, 0.78, 0.82));

    protected override void DrawLife(SKCanvas canvas, SKSize size, double time)
    {
        var sprites = new SpriteBatch();
        var chance = new Chance(77);
        for (var i = 0; i < Stars; i++)
        {
            var at = new SKPoint((float)(size.Width * chance.Next()), (float)(size.Height * 0.52 * chance.Next()));
            var twinkle = 0.5 + (0.5 * Math.Sin((time * chance.Between(0.5, 1.6)) + (i * 2.1)));
            sprites.Add(i % 9 == 0 ? Sprite.Star : Sprite.Glow, at, size.Height * chance.Between(0.004, 0.011) * (i % 9 == 0 ? 2 : 1), 0, Moon.ToColor(0.3 + (0.5 * twinkle)), true);
        }

        this.DrawCompass(canvas, size, time);
        DrawMoon(canvas, size);
        var line = size.Height * (float)Horizon;
        DrawShip(canvas, size, line, time);
        for (var layer = 0; layer < 4; layer++)
        {
            this.DrawWaves(canvas, size, line, layer, time);
            if (layer == 3)
            {
                AddReflection(sprites, size, line, time);
                sprites.Draw(canvas);
            }
        }

        this.DrawMist(canvas, size, time);
    }

    private static void DrawMoon(SKCanvas canvas, SKSize size)
    {
        var at = new SKPoint(size.Width * 0.76f, size.Height * 0.2f);
        var radius = size.Height * 0.036f;
        DrawGlow(canvas, at, radius * 6, Moon, 0.24);
        using var paint = new SKPaint { IsAntialias = true, Color = Moon.ToColor(0.72) };
        canvas.DrawCircle(at, radius, paint);
        paint.Color = (Moon * 0.8).ToColor(0.35);
        canvas.DrawCircle(at.X - (radius * 0.3f), at.Y - (radius * 0.2f), radius * 0.24f, paint);
        canvas.DrawCircle(at.X + (radius * 0.32f), at.Y + (radius * 0.26f), radius * 0.17f, paint);
    }

    private static void AddReflection(SpriteBatch sprites, SKSize size, float line, double time)
    {
        var chance = new Chance(5);
        for (var i = 0; i < 46; i++)
        {
            var depth = chance.Next();
            var x = (size.Width * 0.76) + ((chance.Next() - 0.5) * size.Height * (0.05 + (depth * 0.26)));
            var glitter = Math.Max(0, Math.Sin((time * chance.Between(0.8, 2)) + (i * 1.9)));
            sprites.Add(Sprite.Glow, new SKPoint((float)x, (float)(line + (depth * depth * size.Height * 0.32) + 2)), size.Height * chance.Between(0.006, 0.016), 0, Moon.ToColor(0.42 * glitter), true);
        }
    }

    private static double WaveHeight(double x, double time, int layer) =>
        (Math.Sin((x * (9 - (layer * 1.6))) + (time * (0.35 + (layer * 0.12))) + (layer * 2)) * 0.55) + (Math.Sin((x * (17 - (layer * 2))) - (time * 0.42) + layer) * 0.3) + (Math.Sin((x * 31) + (time * 0.7)) * 0.13);

    private static void DrawShip(SKCanvas canvas, SKSize size, float line, double time)
    {
        var unit = size.Height / 900f;
        var x = size.Width * (float)(0.2 + (0.03 * Math.Sin(time * 0.03)));
        using var paint = new SKPaint { IsAntialias = true, Color = new SKColor(4, 12, 17, 235) };
        canvas.Save();
        canvas.Translate(x, line + (float)((6 + (Math.Sin(time * 0.6) * 2.5)) * unit));
        canvas.RotateDegrees((float)(Math.Sin((time * 0.5) + 1) * 1.6));
        canvas.Scale(unit * 1.15f);
        using var ship = SKPath.ParseSvgPathData(
            "M-62,-14 C-50,-10 40,-10 58,-20 L74,-26 L60,-4 C54,8 -44,8 -52,2 Z " +
            "M-30,-12 L-30,-88 L-27,-88 L-27,-12 Z M6,-12 L6,-104 L9,-104 L9,-12 Z M36,-12 L36,-80 L39,-80 L39,-12 Z M58,-22 L92,-44 L93,-42 L60,-18 Z " +
            "M-46,-52 C-40,-60 -18,-60 -12,-52 C-10,-42 -10,-32 -14,-24 C-22,-30 -36,-30 -44,-24 C-48,-34 -48,-42 -46,-52 Z M-42,-80 C-36,-85 -22,-85 -16,-80 L-14,-60 C-22,-64 -36,-64 -44,-60 Z " +
            "M-12,-62 C-4,-70 20,-70 28,-62 C31,-50 31,-36 26,-25 C16,-32 0,-32 -9,-25 C-15,-38 -15,-50 -12,-62 Z M-8,-94 C-2,-100 18,-100 24,-94 L27,-70 C18,-75 -2,-75 -11,-70 Z " +
            "M24,-46 C29,-52 46,-52 51,-46 C53,-38 53,-31 50,-24 C44,-29 32,-29 26,-24 C22,-32 22,-38 24,-46 Z M27,-72 C32,-76 44,-76 48,-72 L50,-54 C44,-57 32,-57 25,-54 Z " +
            "M9,-104 L24,-108 L9,-113 Z");
        canvas.DrawPath(ship, paint);
        DrawGlow(canvas, new SKPoint(-54, -16), 16, new Tone(1, 0.7, 0.3), 0.85);
        canvas.Restore();
    }

    private void DrawWaves(SKCanvas canvas, SKSize size, float line, int layer, double time)
    {
        var top = line + (size.Height * 0.075f * layer);
        var swell = size.Height * (0.004 + (0.0105 * layer));
        using var builder = new SKPathBuilder();
        builder.MoveTo(-9, size.Height + 9);
        builder.LineTo(-9, top);
        for (var i = 0; i <= 64; i++)
        {
            var x = i / 64.0;
            builder.LineTo((float)(size.Width * x), (float)(top + (WaveHeight(x * size.Width / size.Height / 1.6, time, layer) * swell)));
        }

        builder.LineTo(size.Width + 9, top);
        builder.LineTo(size.Width + 9, size.Height + 9);
        builder.Close();
        using var wave = builder.Detach();
        var tone = Tone.Mix(Tone.Mix(this.Stage, new Tone(0.1, 0.32, 0.4), 0.5), this.Deep, 0.25 + (layer * 0.21));
        using var shader = SKShader.CreateLinearGradient(new SKPoint(0, top), new SKPoint(0, top + (size.Height * 0.16f)), [tone.ToColor(0.95), Tone.Mix(tone, this.Deep, 0.75).ToColor(0.95)], SKShaderTileMode.Clamp);
        using var paint = new SKPaint { IsAntialias = true, Shader = shader };
        canvas.DrawPath(wave, paint);
        paint.Shader = null;
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = size.Height * 0.0014f;
        paint.Color = Moon.ToColor(0.13);
        canvas.DrawPath(wave, paint);
    }

    private void DrawCompass(SKCanvas canvas, SKSize size, double time)
    {
        var radius = size.Height * 0.3f;
        canvas.Save();
        canvas.Translate(size.Width * 0.5f, size.Height * 0.34f);
        canvas.RotateDegrees((float)(Math.Sin(time * 0.11) * 9));
        CompassRose.Draw(canvas, radius * 0.86f, this.Accent.ToColor(0.028), this.Accent.ToColor(0.055));
        using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = radius * 0.008f, Color = this.Accent.ToColor(0.09) };
        canvas.DrawCircle(0, 0, radius, paint);
        canvas.DrawCircle(0, 0, radius * 0.93f, paint);
        for (var i = 0; i < 32; i++)
        {
            canvas.DrawLine(0, -radius, 0, -radius * 0.93f, paint);
            canvas.RotateDegrees(360f / 32);
        }

        canvas.Restore();
    }

    private void DrawMist(SKCanvas canvas, SKSize size, double time)
    {
        var sprites = new SpriteBatch();
        var chance = new Chance(31);
        var tone = Tone.Mix(this.Stage, Moon, 0.42);
        for (var i = 0; i < 12; i++)
        {
            var x = (Drift(chance.Next(), time, chance.Between(0.003, 0.009)) * 1.6) - 0.3;
            var y = Horizon + chance.Between(-0.06, 0.2);
            sprites.Add(Sprite.Puff, new SKPoint((float)(size.Width * x), (float)(size.Height * y)), size.Height * chance.Between(0.45, 0.85), i, tone.ToColor(0.055), false);
        }

        sprites.Draw(canvas);
    }
}
