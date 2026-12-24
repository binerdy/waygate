using System.Collections.Concurrent;
using SkiaSharp;

namespace Waygate.App.Controls.Painting;

internal static class Textures
{
    private const string Library = """
        uniform float2 size;
        uniform float seed;
        layout(color) uniform half4 a;
        layout(color) uniform half4 b;
        layout(color) uniform half4 c;
        float hash(float2 p) { p = fract(p * float2(0.1031, 0.1030) + seed * 0.0371); p += dot(p, p.yx + 33.33); return fract((p.x + p.y) * p.x * 91.7); }
        float wrapped(float2 p, float2 period) { return hash(mod(p, period)); }
        float noise(float2 p, float2 period) {
            float2 i = floor(p); float2 f = fract(p); f = f * f * (3.0 - 2.0 * f);
            return mix(mix(wrapped(i, period), wrapped(i + float2(1, 0), period), f.x), mix(wrapped(i + float2(0, 1), period), wrapped(i + float2(1, 1), period), f.x), f.y);
        }
        float fbm(float2 p, float2 period) {
            float sum = 0.0; float weight = 0.5;
            for (int i = 0; i < 5; i++) { sum += weight * noise(p, period); p *= 2.0; period *= 2.0; weight *= 0.5; }
            return sum;
        }
        """;

    private const int Kept = 160;

    private static readonly ConcurrentDictionary<string, Lazy<SKImage>> Known = new();
    private static readonly ConcurrentQueue<string> Order = new();

    public static SKImage Get(string name, string program, int width, int height, Tone a, Tone b, Tone c)
    {
        var key = $"{name}|{width}x{height}|{a.ToColor()}|{b.ToColor()}|{c.ToColor()}";
        return Known.GetOrAdd(key, added =>
        {
            // Trying out colors creates many pictures nobody needs again. One may still be on screen, so it is not disposed here.
            Order.Enqueue(added);
            while (Order.Count > Kept && Order.TryDequeue(out var oldest))
            {
                Known.TryRemove(oldest, out var _);
            }

            return new Lazy<SKImage>(() => Render(program, width, height, Shaping.Chance.SeedOf(name), [a, b, c]));
        }).Value;
    }

    private static SKImage Render(string program, int width, int height, long seed, Tone[] tones)
    {
        using var effect = SKRuntimeEffect.CreateShader(Library + program, out var errors);
        if (!string.IsNullOrEmpty(errors))
        {
            throw new InvalidOperationException(errors);
        }

        using var uniforms = new SKRuntimeEffectUniforms(effect);
        uniforms["size"] = new[] { (float)width, height };
        uniforms["seed"] = (seed & 1023) * 1f;
        uniforms["a"] = tones[0].ToColor();
        uniforms["b"] = tones[1].ToColor();
        uniforms["c"] = tones[2].ToColor();
        using var shader = effect.ToShader(uniforms);
        using var paint = new SKPaint { Shader = shader };
        using var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        surface.Canvas.DrawPaint(paint);
        return surface.Snapshot();
    }
}
