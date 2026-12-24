using SkiaSharp;
using Waygate.App.Controls.Painting;
using Waygate.App.Controls.Shaping;

namespace Waygate.App.Controls.Throwing;

internal sealed class TavernSet(Arena arena, int seed) : StageSet(arena)
{
    private const string Table = """
        half4 main(float2 at) {
            float2 p = at / size;
            float row = floor(p.y * 7.0);
            float across = fract(p.y * 7.0);
            float shift = hash(float2(row, 3.0));
            float2 g = float2(p.x * 3.0 + shift * 9.0, p.y * 7.0 * 5.0);
            float warp = fbm(g * float2(0.8, 0.5), float2(1000.0));
            float rings = fbm(float2(g.x * 0.7, g.y * 1.6 + warp * 5.0), float2(1000.0));
            float fiber = noise(float2(p.x * 26.0 + shift * 50.0, p.y * 520.0), float2(4000.0));
            float2 k = float2(p.x * 2.4 + shift * 7.0, across);
            float2 kc = float2(floor(k.x) + 0.3 + 0.4 * hash(float2(floor(k.x), row)), 0.3 + 0.4 * hash(float2(row, floor(k.x) + 5.0)));
            float knot = length((k - kc) * float2(2.4, 1.0)) + (1.0 - step(0.72, hash(float2(row + 11.0, floor(k.x))))) * 9.0;
            float eye = smoothstep(0.16, 0.02, knot);
            float swirl = smoothstep(0.4, 0.1, knot) * (0.5 + 0.5 * sin(knot * 90.0));
            half3 wood = mix(b.rgb, a.rgb, smoothstep(0.25, 0.7, rings) * 0.75 + fiber * 0.25);
            wood = mix(wood, c.rgb, half(smoothstep(0.62, 0.8, rings) * 0.3));
            wood *= half(0.8 + 0.34 * hash(float2(row, 8.0)));
            wood *= half(1.0 - 0.6 * eye - 0.22 * swirl);
            float gap = smoothstep(0.0, 0.035, across) * smoothstep(1.0, 0.965, across);
            wood *= half(0.22 + 0.78 * gap);
            wood += half3(0.05, 0.035, 0.02) * half(smoothstep(0.09, 0.05, abs(across - 0.07)));
            float stain = abs(length((p - float2(0.29, 0.66)) * size.x / 1024.0) - 0.062);
            float stain2 = abs(length((p - float2(0.74, 0.31)) * size.x / 1024.0) - 0.055);
            float wear = 0.5 + 0.5 * noise(p * 30.0, float2(1000.0));
            wood *= half(1.0 - 0.32 * wear * (smoothstep(0.006, 0.001, stain) + smoothstep(0.005, 0.001, stain2)));
            return half4(wood, 1);
        }
        """;

    private static readonly Tone Candle = new(1, 0.62, 0.24);

    public override StageLight Light => StageLight.Tavern;

    public override Entrance Entrance => Entrance.Toss;

    protected override SKImage Floor => Textures.Get("table", Table, 1280, 1280, new Tone(0.56, 0.34, 0.18), new Tone(0.25, 0.13, 0.065), new Tone(0.78, 0.52, 0.28));

    public override void DrawFloor(StageMoment moment, IReadOnlyList<Impact> impacts)
    {
        this.DrawDisc(moment);
        var glow = Flicker(moment.Time) * moment.Opacity;
        DrawPool(moment, new Vec(-this.Reach * 0.32, this.Reach * 0.26, 0), this.Reach * 0.95, Candle, 0.4 * glow);
        DrawPool(moment, new Vec(this.Reach * 0.42, -this.Reach * 0.3, 0), this.Reach * 0.6, Candle, 0.12 * glow);
    }

    public override void DrawAir(StageMoment moment)
    {
        var sprites = new SpriteBatch();
        var chance = new Chance(seed);
        for (var i = 0; i < 22; i++)
        {
            var phase = chance.Next();
            var pace = chance.Between(0.12, 0.3);
            var x = chance.Between(0.02, 0.98);
            var share = (phase + (moment.Time * pace)) % 1;
            var at = new SKPoint(
                (float)(moment.Size.Width * (x + (0.02 * Math.Sin((moment.Time * 1.7) + (phase * 20))))),
                (float)(moment.Size.Height * (1.05 - (share * 1.1))));
            var fade = Math.Sin(share * Math.PI) * moment.Opacity * (0.6 + (0.4 * Math.Sin((moment.Time * 8) + (i * 2))));
            var size = moment.Size.Height * chance.Between(0.012, 0.026);
            sprites.Add(Sprite.Glow, at, size, 0, Candle.ToColor(fade), true);
            sprites.Add(Sprite.Glow, at, size * 0.35, 0, Tone.White.ToColor(fade), true);
        }

        sprites.Draw(moment.Canvas);
    }
}
