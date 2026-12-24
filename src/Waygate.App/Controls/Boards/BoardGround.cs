using SkiaSharp;
using Waygate.App.Controls.Painting;
using Waygate.App.Theming;

namespace Waygate.App.Controls.Boards;

internal sealed record BoardGround(string Name, string Program, Tone Light, Tone Dark, Tone Ink)
{
    public const int CellsPerTile = 8;

    private const int Side = 1024;

    private const string Parchment = """
        half4 main(float2 at) {
            float2 p = at / size;
            float stain = fbm(p * 4.0, float2(4.0));
            float fine = fbm(p * 32.0, float2(32.0));
            float fibre = noise(p * float2(200.0, 14.0), float2(200.0, 14.0)) * noise(p * float2(12.0, 90.0), float2(12.0, 90.0));
            float speck = smoothstep(0.93, 1.0, noise(p * 128.0, float2(128.0)));
            half3 tint = mix(a.rgb, b.rgb, half(smoothstep(0.25, 0.85, stain) * 0.26 + (fine - 0.5) * 0.36 + fibre * 0.2 + speck * 0.22));
            float2 edge = min(p, 1.0 - p);
            float fold = min(edge.x, edge.y);
            tint *= half(1.0 - 0.13 * exp(-fold * 90.0) - 0.05 * exp(-fold * 14.0));
            return half4(tint, 1);
        }
        """;

    private const string Sea = """
        float ridge(float2 p, float2 period) { return 1.0 - abs(2.0 * noise(p, period) - 1.0); }
        half4 main(float2 at) {
            float2 p = at / size;
            float2 drift = float2(fbm(p * 4.0, float2(4.0)), fbm(p * 4.0 + 7.0, float2(4.0)));
            float2 q = p + drift * 0.09;
            float web = pow(ridge(q * float2(12.0, 16.0), float2(12.0, 16.0)), 5.0) * 0.55 + pow(ridge(q * float2(24.0, 32.0), float2(24.0, 32.0)), 6.0) * 0.35;
            float deep = fbm(p * 3.0, float2(3.0));
            half3 tint = mix(b.rgb, a.rgb, half(smoothstep(0.25, 0.75, deep)));
            return half4(tint + c.rgb * half(web * 0.17), 1);
        }
        """;

    private const string Stone = """
        half4 main(float2 at) {
            float2 p = at / size * 8.0;
            float2 wobble = float2(fbm(at / size * 32.0, float2(32.0)), fbm(at / size * 32.0 + 9.0, float2(32.0))) - 0.5;
            float2 cell = floor(p);
            float2 q = abs(fract(p) - 0.5) + wobble * 0.05;
            float edge = max(q.x, q.y);
            float grain = fbm(at / size * 48.0, float2(48.0));
            float shade = hash(cell) * 0.55 + grain * 0.55;
            float crack = smoothstep(0.035, 0.0, abs(fbm(at / size * 12.0, float2(12.0)) - 0.5)) * step(0.72, hash(cell + 3.0)) * 0.5;
            half3 tint = mix(b.rgb, a.rgb, half(clamp(shade, 0.0, 1.0)));
            tint *= half(1.0 - 0.45 * smoothstep(0.45, 0.5, edge) - crack * 0.5);
            tint += c.rgb * half(0.07 * smoothstep(0.42, 0.45, edge) * (1.0 - smoothstep(0.45, 0.47, edge)));
            return half4(tint, 1);
        }
        """;

    public SKImage Picture => Textures.Get($"board-{this.Name}", this.Program, Side, Side, this.Light, this.Dark, Tone.White);

    public static BoardGround Of(ThemePalette palette) => palette.Id switch
    {
        "pirate" => new("sea", Sea, new Tone(0.13, 0.44, 0.5), new Tone(0.05, 0.25, 0.34), new Tone(0.8, 0.95, 0.95)),
        "wizard" => new("stone", Stone, new Tone(0.36, 0.33, 0.52), new Tone(0.19, 0.17, 0.32), new Tone(0.82, 0.78, 1)),
        _ => new("parchment", Parchment, new Tone(0.86, 0.75, 0.57), new Tone(0.55, 0.41, 0.26), new Tone(0.22, 0.13, 0.07)),
    };
}
