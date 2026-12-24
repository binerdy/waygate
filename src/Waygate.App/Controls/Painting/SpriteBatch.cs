using SkiaSharp;

namespace Waygate.App.Controls.Painting;

internal sealed class SpriteBatch
{
    private const int Tile = 128;

    private const string Sheet = """
        half4 main(float2 at) {
            float tile = floor(at.x / 128.0);
            float2 p = (float2(mod(at.x, 128.0), at.y) - 64.0) / 62.0;
            float r = length(p);
            float v = 0.0;
            if (tile < 0.5) { v = pow(max(0.0, 1.0 - r), 2.2); }
            else if (tile < 1.5) {
                float cross1 = max(0.0, 1.0 - abs(p.x) * 9.0 / max(0.05, 1.0 - abs(p.y))) * step(abs(p.y), 1.0);
                float cross2 = max(0.0, 1.0 - abs(p.y) * 9.0 / max(0.05, 1.0 - abs(p.x))) * step(abs(p.x), 1.0);
                v = min(1.0, (cross1 * (1.0 - abs(p.y)) + cross2 * (1.0 - abs(p.x))) + pow(max(0.0, 1.0 - r * 2.2), 2.0));
            }
            else if (tile < 2.5) {
                float n = fbm(at / 128.0 * 6.0, float2(64.0));
                v = smoothstep(1.0, 0.1, r + (n - 0.45) * 0.9) * (0.55 + n * 0.6);
                v *= smoothstep(1.0, 0.8, r);
            }
            else { v = smoothstep(0.62, 0.5, r) * (0.55 + 0.45 * smoothstep(0.35, 0.05, length(p + float2(0.18, 0.2)))); }
            return half4(half(clamp(v, 0.0, 1.0)));
        }
        """;

    private readonly List<(SKRect Source, SKRotationScaleMatrix Place, SKColor Tint)> soft = [];
    private readonly List<(SKRect Source, SKRotationScaleMatrix Place, SKColor Tint)> bright = [];

    private static SKImage Image => Textures.Get("sprites", Sheet, Tile * 4, Tile, Tone.White, Tone.White, Tone.White);

    public static void Prepare() => _ = Image;

    public void Add(Sprite sprite, SKPoint at, double size, double angle, SKColor tint, bool isLight)
    {
        if (tint.Alpha == 0 || size < 0.2)
        {
            return;
        }

        var source = SKRect.Create((int)sprite * Tile, 0, Tile, Tile);
        var along = (float)(Math.Cos(angle) * size / Tile);
        var across = (float)(Math.Sin(angle) * size / Tile);
        var place = new SKRotationScaleMatrix(along, across, at.X - ((along - across) * Tile / 2), at.Y - ((along + across) * Tile / 2));
        (isLight ? this.bright : this.soft).Add((source, place, tint));
    }

    public void Draw(SKCanvas canvas)
    {
        Flush(canvas, this.soft, SKBlendMode.SrcOver);
        Flush(canvas, this.bright, SKBlendMode.Plus);
    }

    private static void Flush(SKCanvas canvas, List<(SKRect Source, SKRotationScaleMatrix Place, SKColor Tint)> items, SKBlendMode mode)
    {
        if (items.Count == 0)
        {
            return;
        }

        using var paint = new SKPaint { BlendMode = mode };
        canvas.DrawAtlas(Image, [.. items.Select(i => i.Source)], [.. items.Select(i => i.Place)], [.. items.Select(i => i.Tint)], SKBlendMode.Modulate, new SKSamplingOptions(SKFilterMode.Linear), paint);
        items.Clear();
    }
}
