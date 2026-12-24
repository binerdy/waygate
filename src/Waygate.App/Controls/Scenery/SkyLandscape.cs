using SkiaSharp;
using Waygate.App.Controls.Painting;
using Waygate.App.Controls.Shaping;
using Waygate.App.Theming;

namespace Waygate.App.Controls.Scenery;

internal sealed class SkyLandscape(ThemePalette palette) : Landscape(palette)
{
    private const int Stars = 130;
    private const int Motes = 34;

    private const string Night = """
        half4 main(float2 at) {
            float2 p = at / size;
            float aspect = size.x / size.y;
            float2 q = float2(p.x * aspect, p.y);
            half3 sky = mix(b.rgb, a.rgb, half(smoothstep(-0.1, 1.0, p.y)));
            float band = q.y - 0.55 + 0.32 * (q.x - 0.8);
            float n = fbm(q * 2.6 + fbm(q * 2.0 + 3.0, float2(1000.0)) * 1.6, float2(1000.0));
            float cloud = smoothstep(0.35, 0.8, n) * exp(-band * band * 5.0);
            sky += c.rgb * half(cloud * 0.42);
            float dust = fbm(q * 9.0 + 7.0, float2(1000.0));
            sky *= half(1.0 - 0.3 * smoothstep(0.5, 0.75, dust) * exp(-band * band * 12.0));
            float2 cell = floor(q * 95.0);
            float star = step(0.985, hash(cell)) * smoothstep(0.4, 0.0, length(fract(q * 95.0) - 0.5));
            sky += half3(half(star * 0.28));
            sky += c.rgb * half(0.2 * exp(-abs(p.y - 1.02) * 5.0));
            return half4(sky * half(1.0 - 0.3 * smoothstep(0.4, 0.8, length(p - 0.5))), 1);
        }
        """;

    private static readonly ((float X, float Y)[] Points, (int From, int To)[] Lines, SKRect Place)[] Figures =
    [
        ([(0, 0.7f), (0.25f, 0.5f), (0.5f, 0.55f), (0.72f, 0.3f), (1, 0.1f), (0.55f, 0.9f), (0.2f, 0.1f)], [(0, 1), (1, 2), (2, 3), (3, 4), (2, 5), (1, 6)], new SKRect(0.08f, 0.12f, 0.25f, 0.34f)),
        ([(0.5f, 0), (0.3f, 0.35f), (0.7f, 0.35f), (0.5f, 0.6f), (0.5f, 1), (0.05f, 0.3f), (0.95f, 0.3f)], [(0, 1), (0, 2), (1, 3), (2, 3), (3, 4), (1, 5), (2, 6)], new SKRect(0.74f, 0.08f, 0.9f, 0.36f)),
        ([(0, 0.4f), (0.2f, 0.1f), (0.45f, 0), (0.7f, 0.15f), (0.75f, 0.45f), (0.55f, 0.65f), (0.3f, 0.6f), (1, 0.9f)], [(0, 1), (1, 2), (2, 3), (3, 4), (4, 5), (5, 6), (4, 7)], new SKRect(0.42f, 0.16f, 0.58f, 0.4f)),
    ];

    private static readonly Tone Star = new(0.88, 0.86, 1);

    protected override SKImage Picture => Textures.Get("sky", Night, PictureWidth, PictureHeight, Tone.Mix(this.Stage, new Tone(0.2, 0.15, 0.42), 0.45), this.Deep, new Tone(0.46, 0.34, 0.86));

    protected override void DrawLife(SKCanvas canvas, SKSize size, double time)
    {
        var sprites = new SpriteBatch();
        var chance = new Chance(9);
        for (var i = 0; i < Stars; i++)
        {
            var at = new SKPoint((float)(size.Width * chance.Next()), (float)(size.Height * 0.86 * chance.Next()));
            var twinkle = 0.5 + (0.5 * Math.Sin((time * chance.Between(0.4, 1.7)) + (i * 1.3)));
            var isLarge = i % 11 == 0;
            sprites.Add(isLarge ? Sprite.Star : Sprite.Glow, at, size.Height * (isLarge ? 0.026 : chance.Between(0.004, 0.01)), 0, Star.ToColor((isLarge ? 0.2 : 0.3) + (0.5 * twinkle)), true);
        }

        this.DrawCircle(canvas, size, time);
        for (var i = 0; i < Figures.Length; i++)
        {
            DrawFigure(canvas, size, sprites, i, 0.35 + (0.65 * Math.Max(0, Math.Sin((time * 0.16) + (i * 2.1)))));
        }

        sprites.Draw(canvas);
        this.DrawHills(canvas, size, time);
        for (var i = 0; i < Motes; i++)
        {
            var share = Drift(chance.Next(), time, chance.Between(0.012, 0.03));
            var x = chance.Next() + (0.04 * Math.Sin((time * chance.Between(0.15, 0.4)) + i));
            var fade = Math.Sin(share * Math.PI) * (0.6 + (0.4 * Math.Sin((time * 1.3) + (i * 2))));
            var tone = i % 3 == 0 ? this.Accent : new Tone(0.66, 0.52, 1);
            sprites.Add(Sprite.Glow, new SKPoint((float)(size.Width * x), (float)(size.Height * (1.02 - (share * 0.8)))), size.Height * chance.Between(0.008, 0.02), 0, tone.ToColor(0.55 * fade), true);
        }

        sprites.Draw(canvas);
    }

    private static void DrawFigure(SKCanvas canvas, SKSize size, SpriteBatch sprites, int index, double strength)
    {
        var (points, lines, place) = Figures[index];
        var spots = points.Select(p => new SKPoint(size.Width * (place.Left + (p.X * place.Width)), size.Height * (place.Top + (p.Y * place.Height)))).ToArray();
        using var paint = new SKPaint { IsAntialias = true, StrokeWidth = Math.Max(1, size.Height * 0.0012f), Color = Star.ToColor(0.2 * strength) };
        foreach (var (from, to) in lines)
        {
            canvas.DrawLine(spots[from], spots[to], paint);
        }

        foreach (var spot in spots)
        {
            sprites.Add(Sprite.Star, spot, size.Height * 0.03, 0.4, Star.ToColor(0.75 * strength), true);
        }
    }

    private static SKPath Ridge(SKSize size, double height, double shift)
    {
        using var builder = new SKPathBuilder();
        builder.MoveTo(0, size.Height);
        for (var i = 0; i <= 48; i++)
        {
            var x = i / 48.0;
            var rise = (Math.Sin((x * 5.2) + shift) * 0.4) + (Math.Sin((x * 12.7) + (shift * 2)) * 0.16) + (Math.Sin((x * 29) + shift) * 0.05) + 0.75;
            builder.LineTo((float)(size.Width * x), (float)(size.Height * (1 - (height * rise))));
        }

        builder.LineTo(size.Width, size.Height);
        return builder.Detach();
    }

    private static void DrawWindows(SKCanvas canvas, double time)
    {
        using var paint = new SKPaint { IsAntialias = true };
        foreach (var (x, y, phase) in new[] { (0f, -84f, 0.0), (0f, -52f, 1.7), (24f, -32f, 3.1), (-34f, -4f, 4.4) })
        {
            var power = 0.75 + (0.15 * Math.Sin((time * 1.9) + phase)) + (0.1 * Math.Sin((time * 5.3) + (phase * 2)));
            DrawGlow(canvas, new SKPoint(x, y), 17, new Tone(1, 0.74, 0.34), 0.5 * power);
            paint.Color = new Tone(1, 0.82, 0.48).ToColor(0.92 * power);
            canvas.DrawRoundRect(x - 2.2f, y - 4.5f, 4.4f, 9, 2.2f, 2.2f, paint);
        }
    }

    private void DrawHills(SKCanvas canvas, SKSize size, double time)
    {
        var unit = size.Height / 900f;
        using var paint = new SKPaint { IsAntialias = true };
        foreach (var (height, shift, shade) in new[] { (0.085, 1.3, 0.35), (0.045, 4.2, 0.72) })
        {
            using var hill = Ridge(size, height, shift);
            paint.Color = Tone.Mix(Tone.Mix(this.Stage, new Tone(0.2, 0.16, 0.42), 0.35), this.Deep * 0.55, shade).ToColor();
            canvas.DrawPath(hill, paint);
            if (shade < 0.5)
            {
                paint.Color = (this.Deep * 0.72).ToColor();
                canvas.Save();
                canvas.Translate(size.Width * 0.83f, size.Height * 0.957f);
                canvas.Scale(unit * 1.25f);
                using var tower = SKPath.ParseSvgPathData(
                    "M-16,40 L-13,-92 L-20,-98 L-20,-106 L-17,-106 L-17,-101 L-11,-101 L-11,-106 L0,-150 L11,-106 L11,-101 L17,-101 L17,-106 L20,-106 L20,-98 L13,-92 L16,40 Z " +
                    "M14,40 L15,-40 L11,-44 L11,-49 L24,-78 L37,-49 L37,-44 L33,-40 L35,40 Z M-46,40 L-44,-12 L-47,-16 L-34,-42 L-21,-16 L-24,-12 L-22,40 Z M-70,40 L-70,8 L70,2 L70,40 Z");
                canvas.DrawPath(tower, paint);
                DrawWindows(canvas, time);
                canvas.Restore();
            }
        }
    }

    private void DrawCircle(SKCanvas canvas, SKSize size, double time)
    {
        var radius = size.Height * 0.36f;
        using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = radius * 0.006f, Color = Tone.Mix(this.Accent, Star, 0.4).ToColor(0.075), StrokeCap = SKStrokeCap.Round };
        canvas.Save();
        canvas.Translate(size.Width * 0.5f, size.Height * 0.52f);
        canvas.RotateDegrees((float)(time * 0.8));
        canvas.DrawCircle(0, 0, radius, paint);
        canvas.DrawCircle(0, 0, radius * 0.82f, paint);
        for (var i = 0; i < Runes.Count; i++)
        {
            canvas.Save();
            canvas.Translate(0, -radius * 0.91f);
            canvas.Scale(radius * 0.1f);
            paint.StrokeWidth = 0.07f;
            canvas.DrawPath(Runes.Get(i), paint);
            canvas.Restore();
            canvas.RotateDegrees(360f / Runes.Count);
        }

        canvas.Restore();
    }
}
