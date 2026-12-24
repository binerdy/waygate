using SkiaSharp;
using Waygate.App.Controls.Painting;
using Waygate.App.Controls.Shaping;
using Waygate.App.Theming;

namespace Waygate.App.Controls.Scenery;

internal sealed class TavernLandscape(ThemePalette palette) : Landscape(palette)
{
    private const double HouseX = 0.465;
    private const double HouseY = 0.815;
    private const float HouseScale = 0.74f;
    private const int Stars = 70;
    private const int Fireflies = 26;

    private const string Dusk = """
        half4 main(float2 at) {
            float2 p = at / size;
            float aspect = size.x / size.y;
            float2 q = float2(p.x * aspect, p.y);
            half3 sky = mix(b.rgb, a.rgb, half(smoothstep(-0.05, 0.62, p.y)));
            float low = max(0.0, 0.7 - p.y);
            float side = abs(q.x - 0.465 * aspect);
            sky += c.rgb * half(0.62 * exp(-low * 6.5) * (0.35 + 0.65 * exp(-side * 1.3)));
            float n = fbm(q * float2(1.7, 6.5) + fbm(q * float2(2.5, 5.0), float2(1000.0)) * 1.3, float2(1000.0));
            float cloud = smoothstep(0.42, 0.74, n);
            float under = smoothstep(0.42, 0.74, fbm((q - float2(0.0, 0.022)) * float2(1.7, 6.5) + fbm(q * float2(2.5, 5.0), float2(1000.0)) * 1.3, float2(1000.0)));
            half3 lit = sky * 0.62 + c.rgb * half(0.5 * max(0.0, cloud - under) * exp(-low * 2.4) + 0.05 * exp(-low * 4.0));
            sky = mix(sky, lit, half(cloud * 0.85));
            return half4(sky * half(1.0 - 0.25 * smoothstep(0.4, 0.85, length(p - 0.5))), 1);
        }
        """;

    private static readonly Tone Afterglow = new(1, 0.5, 0.24);
    private static readonly Tone Flame = new(1, 0.62, 0.26);
    private static readonly Tone Night = new(0.032, 0.03, 0.042);

    protected override SKImage Picture => Textures.Get("dusk", Dusk, PictureWidth, PictureHeight, new Tone(0.29, 0.17, 0.25), Tone.Mix(this.Deep, new Tone(0.09, 0.08, 0.19), 0.7), Afterglow * 0.8);

    protected override void DrawLife(SKCanvas canvas, SKSize size, double time)
    {
        var sprites = new SpriteBatch();
        AddStars(sprites, size, time);
        sprites.Draw(canvas);
        DrawRidge(canvas, size, x => 0.6 - (0.05 * Math.Sin((x * 3.1) + 0.6)) - (0.026 * Math.Sin((x * 7.3) + 2)) - (0.012 * Math.Abs(Math.Sin(x * 15))), new Tone(0.36, 0.19, 0.2), new Tone(0.47, 0.25, 0.2));
        DrawRidge(canvas, size, FarForest, new Tone(0.19, 0.105, 0.13), new Tone(0.27, 0.15, 0.14));
        DrawTrees(canvas, size, FarForest, 41, 74, (0.03, 0.055), new Tone(0.19, 0.105, 0.13), 0);
        AddMist(sprites, size, time, 0.7, 3, 0.09);
        sprites.Draw(canvas);
        DrawRidge(canvas, size, x => Hill(x, size), new Tone(0.12, 0.085, 0.085), Night);
        DrawTrees(canvas, size, x => Hill(x, size) + 0.008, 12, 40, (0.09, 0.17), new Tone(0.085, 0.058, 0.07), 0.21);
        DrawPath(canvas, size, time);
        DrawTavern(canvas, size, time);
        DrawPosts(canvas, size, time);
        AddMist(sprites, size, time, 0.86, 8, 0.05);
        AddFireflies(sprites, size, time);
        sprites.Draw(canvas);
        DrawFrame(canvas, size, time);
    }

    private static double Hill(double x, SKSize size)
    {
        var aside = x - (HouseX * size.Width / size.Height);
        return HouseY + 0.075 - (0.078 * Math.Exp(-aside * aside / 0.16)) + (0.012 * Math.Sin((x * 4.3) + 1) * Math.Min(1, aside * aside * 9));
    }

    private static double FarForest(double x) => 0.695 - (0.028 * Math.Sin((x * 2.3) + 2.6)) - (0.01 * Math.Sin(x * 8.1));

    private static void AddStars(SpriteBatch sprites, SKSize size, double time)
    {
        var chance = new Chance(311);
        for (var i = 0; i < Stars; i++)
        {
            var height = chance.Next();
            var at = new SKPoint((float)(size.Width * chance.Next()), (float)(size.Height * 0.48 * height));
            var twinkle = 0.5 + (0.5 * Math.Sin((time * chance.Between(0.5, 1.6)) + (i * 1.9)));
            var isLarge = i % 12 == 0;
            sprites.Add(isLarge ? Sprite.Star : Sprite.Glow, at, size.Height * (isLarge ? 0.022 : chance.Between(0.004, 0.01)), 0, new Tone(1, 0.93, 0.84).ToColor((0.25 + (0.5 * twinkle)) * (1 - (height * 0.6))), true);
        }
    }

    private static void DrawRidge(SKCanvas canvas, SKSize size, Func<double, double> top, Tone upper, Tone lower)
    {
        using var builder = new SKPathBuilder();
        builder.MoveTo(-9, size.Height + 9);
        for (var i = 0; i <= 90; i++)
        {
            var x = size.Width * i / 90;
            builder.LineTo(x, (float)(size.Height * top(x / size.Height)));
        }

        builder.LineTo(size.Width + 9, size.Height + 9);
        builder.Close();
        using var ridge = builder.Detach();
        var bounds = ridge.Bounds;
        using var shader = SKShader.CreateLinearGradient(new SKPoint(0, bounds.Top), new SKPoint(0, bounds.Top + (size.Height * 0.2f)), [upper.ToColor(), lower.ToColor()], SKShaderTileMode.Clamp);
        using var paint = new SKPaint { IsAntialias = true, Shader = shader };
        canvas.DrawPath(ridge, paint);
    }

    private static void DrawTrees(SKCanvas canvas, SKSize size, Func<double, double> ground, int seed, int count, (double Low, double High) heights, Tone tone, double clearing)
    {
        var chance = new Chance(seed);
        var wide = size.Width / size.Height;
        using var paint = new SKPaint { IsAntialias = true };
        for (var i = 0; i < count; i++)
        {
            var x = wide * ((i + chance.Next()) / count);
            var height = chance.Between(heights.Low, heights.High);
            var shade = chance.Between(0.85, 1.12);
            if (Math.Abs(x - (HouseX * wide)) < clearing)
            {
                continue;
            }

            paint.Color = (tone * shade).ToColor();
            Fir.Draw(canvas, paint, new SKPoint((float)(x * size.Height), (float)((ground(x) + (height * 0.07)) * size.Height)), height * size.Height, i);
        }
    }

    private static SKPoint House(SKSize size) => new((float)(size.Width * HouseX), (float)(size.Height * HouseY));

    private static (SKPoint At, float Half) PathAt(SKSize size, double share)
    {
        var start = House(size);
        var sway = (0.085 * Math.Sin(share * 5.2) * Math.Sqrt(share)) - (0.5 * Math.Pow(share, 1.7));
        return (new SKPoint((float)(start.X + (size.Height * sway)), (float)(start.Y + (size.Height * 0.21 * share))), (float)(size.Height * (0.0085 + (0.08 * Math.Pow(share, 1.5)))));
    }

    private static void DrawPath(SKCanvas canvas, SKSize size, double time)
    {
        var points = Enumerable.Range(0, 31).Select(i => PathAt(size, i / 30.0)).ToList();
        using var builder = new SKPathBuilder();
        builder.MoveTo(points[0].At.X - points[0].Half, points[0].At.Y);
        foreach (var (at, half) in points)
        {
            builder.LineTo(at.X - half, at.Y);
        }

        foreach (var (at, half) in points.AsEnumerable().Reverse())
        {
            builder.LineTo(at.X + half, at.Y);
        }

        builder.Close();
        using var path = builder.Detach();
        var house = House(size);
        using var shader = SKShader.CreateRadialGradient(house, size.Height * 0.5f, [new SKColor(214, 136, 66), new SKColor(110, 70, 48), new SKColor(52, 38, 38)], [0, 0.22f, 1], SKShaderTileMode.Clamp);
        using var paint = new SKPaint { IsAntialias = true, Shader = shader };
        canvas.DrawPath(path, paint);
        canvas.Save();
        canvas.Translate(house.X, house.Y + (size.Height * 0.012f));
        canvas.Scale(1, 0.2f);
        DrawGlow(canvas, SKPoint.Empty, size.Height * 0.34, Flame, 0.4 * TavernHouse.Flicker(time, 1));
        canvas.Restore();
    }

    private static void DrawTavern(SKCanvas canvas, SKSize size, double time)
    {
        var house = House(size);
        var scale = size.Height * HouseScale / 900f;
        DrawGlow(canvas, new SKPoint(house.X, house.Y - (70 * scale)), size.Height * 0.36, Flame, 0.2 * TavernHouse.Flicker(time * 0.5, 4));
        var smoke = new SpriteBatch();
        for (var i = 0; i < 16; i++)
        {
            var share = Drift(i / 16.0, time, 0.045);
            var x = TavernHouse.ChimneyTop.X + (share * share * 120) + (Math.Sin((share * 7) + (time * 0.4) + i) * 9 * share);
            var y = TavernHouse.ChimneyTop.Y - (share * 190);
            var tone = Tone.Mix(new Tone(0.72, 0.46, 0.34), new Tone(0.42, 0.33, 0.42), share);
            smoke.Add(Sprite.Puff, new SKPoint((float)(house.X + (x * scale)), (float)(house.Y + (y * scale))), (18 + (share * 90)) * scale, i + (time * 0.1), tone.ToColor(0.34 * Math.Sin(Math.PI * Math.Sqrt(share))), false);
        }

        smoke.Draw(canvas);
        canvas.Save();
        canvas.Translate(house.X, house.Y);
        canvas.Scale(scale);
        TavernHouse.Draw(canvas, time);
        canvas.Restore();
    }

    private static void DrawPosts(SKCanvas canvas, SKSize size, double time)
    {
        ReadOnlySpan<(double Share, int Side)> posts = [(0.26, 1), (0.47, -1), (0.76, 1)];
        using var paint = new SKPaint { IsAntialias = true };
        foreach (var (share, side) in posts)
        {
            var (at, half) = PathAt(size, share);
            var unit = size.Height * (float)(0.042 + (share * 0.095)) / 100;
            var power = TavernHouse.Flicker(time, share * 30);
            canvas.Save();
            canvas.Translate(at.X + (side * ((half * 1.3f) + (size.Height * 0.022f))), at.Y);
            canvas.Scale(unit * -side, unit);
            DrawGlow(canvas, new SKPoint(17, -80), 150, Flame, 0.2 * power);
            paint.Color = (Night * 0.8).ToColor();
            canvas.DrawRect(SKRect.Create(-2.5f, -102, 5, 106), paint);
            canvas.DrawRect(SKRect.Create(-2.5f, -99, 22, 3.6f), paint);
            canvas.Translate(17, -96);
            canvas.RotateDegrees((float)(Math.Sin((time * 0.9) + (share * 9)) * 4));
            canvas.DrawRect(SKRect.Create(-0.7f, 0, 1.4f, 7), paint);
            canvas.DrawRoundRect(-7, 6, 14, 4, 2, 2, paint);
            canvas.DrawRoundRect(-6, 9, 12, 17, 2, 2, paint);
            paint.Color = Tone.Mix(Flame, Tone.White, 0.35).ToColor(power);
            canvas.DrawRoundRect(-4, 11, 8, 13, 2, 2, paint);
            DrawGlow(canvas, new SKPoint(0, 17), 34, Flame, 0.75 * power);
            canvas.Restore();
        }
    }

    private static void AddMist(SpriteBatch sprites, SKSize size, double time, double line, int seed, double strength)
    {
        var chance = new Chance(seed);
        for (var i = 0; i < 11; i++)
        {
            var x = (Drift(chance.Next(), time, chance.Between(0.002, 0.007)) * 1.6) - 0.3;
            var y = line + chance.Between(-0.03, 0.08);
            sprites.Add(Sprite.Puff, new SKPoint((float)(size.Width * x), (float)(size.Height * y)), size.Height * chance.Between(0.3, 0.6), i, new Tone(0.66, 0.42, 0.36).ToColor(strength), false);
        }
    }

    private static void AddFireflies(SpriteBatch sprites, SKSize size, double time)
    {
        var chance = new Chance(1204);
        for (var i = 0; i < Fireflies; i++)
        {
            var x = chance.Next() + (0.02 * Math.Sin((time * chance.Between(0.15, 0.4)) + (i * 3))) + (0.008 * Math.Sin((time * 0.9) + i));
            var y = chance.Between(0.74, 0.98) + (0.022 * Math.Sin((time * chance.Between(0.2, 0.5)) + (i * 5)));
            var shine = Math.Pow(Math.Max(0, Math.Sin((time * chance.Between(0.5, 1.1)) + (i * 2.7))), 2);
            var at = new SKPoint((float)(size.Width * x), (float)(size.Height * y));
            var reach = size.Height * chance.Between(0.012, 0.024);
            sprites.Add(Sprite.Glow, at, reach, 0, new Tone(1, 0.82, 0.36).ToColor(0.75 * shine), true);
            sprites.Add(Sprite.Glow, at, reach * 0.35, 0, Tone.White.ToColor(0.8 * shine), true);
        }
    }

    private static void DrawFrame(SKCanvas canvas, SKSize size, double time)
    {
        using var paint = new SKPaint { IsAntialias = true, Color = (Night * 0.62).ToColor() };
        ReadOnlySpan<(double X, double Height)> near = [(-0.005, 0.74), (0.055, 0.5), (0.105, 0.31), (0.93, 0.3), (0.965, 0.46), (1.01, 0.66)];
        for (var i = 0; i < near.Length; i++)
        {
            var (x, height) = near[i];
            Fir.DrawClose(canvas, paint, new SKPoint((float)(size.Width * x), size.Height * 1.07f), size.Height * (height + 0.04), Math.Sin((time * 0.45) + (x * 7)) * 0.5, i);
        }
    }
}
