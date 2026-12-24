using System.Collections.Concurrent;
using SkiaSharp;
using Waygate.Core.Dice;

namespace Waygate.App.Controls.Painting;

internal sealed class DieMaterial
{
    private const string Swirl = """
        half4 main(float2 at) {
            float2 p = at / size * 4.0;
            float2 q = float2(fbm(p, float2(4.0)), fbm(p + 2.3, float2(4.0)));
            float n = fbm(p + q * 3.0, float2(4.0));
            float vein = smoothstep(0.03, 0.0, abs(n - 0.47)) * 0.6;
            half3 tint = mix(b.rgb, a.rgb, smoothstep(0.2, 0.56, n));
            return half4(mix(tint, c.rgb, half(vein)), 1);
        }
        """;

    private const string Bone = """
        half4 main(float2 at) {
            float2 p = at / size * 4.0;
            float n = fbm(p * float2(1, 3) + fbm(p, float2(4.0)), float2(4, 12));
            float pores = smoothstep(0.72, 0.8, noise(p * 14.0, float2(56.0)));
            half3 tint = mix(b.rgb, a.rgb, smoothstep(0.02, 0.42, n));
            return half4(mix(tint, b.rgb, half(pores * 0.35)), 1);
        }
        """;

    private const string Hammered = """
        half4 main(float2 at) {
            float2 p = at / size * 4.0;
            float dents = noise(p * 5.0, float2(20.0)) * 0.6 + noise(p * 9.0, float2(36.0)) * 0.4;
            float scratch = smoothstep(0.78, 0.95, noise(p * float2(2, 24) + noise(p * 2.0, float2(8.0)) * 2.0, float2(8, 96)));
            half3 tint = mix(b.rgb, a.rgb, 0.52 + dents * 0.5);
            return half4(mix(tint, c.rgb, half(scratch * 0.45)), 1);
        }
        """;

    private const string Deep = """
        half4 main(float2 at) {
            float2 p = at / size * 4.0;
            float n = fbm(p + float2(fbm(p + 1.7, float2(4.0)), fbm(p + 5.1, float2(4.0))) * 1.6, float2(4.0));
            float ripple = pow(1.0 - abs(sin(n * 11.0)), 7.0);
            half3 tint = mix(b.rgb, a.rgb, smoothstep(0.12, 0.6, n));
            return half4(mix(tint, c.rgb, half(ripple * 0.4)), 1);
        }
        """;

    private const string Nebula = """
        half4 main(float2 at) {
            float2 p = at / size * 4.0;
            float n = fbm(p + float2(fbm(p, float2(4.0)), fbm(p + 3.1, float2(4.0))) * 2.4, float2(4.0));
            float2 cell = floor(p * 9.0);
            float2 inside = fract(p * 9.0) - 0.5;
            float star = step(0.86, wrapped(cell, float2(36.0))) * smoothstep(0.22, 0.0, length(inside + (hash(cell) - 0.5) * 0.4));
            half3 tint = mix(b.rgb, a.rgb, smoothstep(0.24, 0.58, n));
            tint = mix(tint, c.rgb, half(smoothstep(0.58, 0.82, n) * 0.6));
            return half4(mix(tint, half3(1), half(star * 0.85)), 1);
        }
        """;

    private const string Blaze = """
        half4 main(float2 at) {
            float2 p = at / size * 4.0;
            float n = fbm(p * float2(2, 1) + float2(fbm(p + 1.0, float2(4.0)) * 2.4, 0), float2(8, 4));
            half3 tint = mix(b.rgb, a.rgb, smoothstep(0.18, 0.5, n));
            return half4(mix(tint, c.rgb, half(smoothstep(0.5, 0.72, n) * 0.85)), 1);
        }
        """;

    private static readonly ConcurrentDictionary<DiceSkin, DieMaterial> Known = new();

    private DieMaterial(DiceSkin skin)
    {
        this.Skin = skin;
        this.Body = Tone.Of(skin.Body);
        this.Dark = Tone.Of(skin.BodyDark);
        this.Edge = Tone.Of(skin.Edge);
        this.Ink = Tone.Of(skin.Ink);
        this.IsMetal = skin.Effect is DiceEffect.Coins or DiceEffect.Smoke;
        this.IsClear = !this.IsMetal && skin.Effect != DiceEffect.Dust;
        this.Gloss = skin.Effect == DiceEffect.Dust ? 0.35 : 0.85;
        this.Texture = Textures.Get("die-" + skin.Effect, ProgramFor(skin.Effect), 256, 256, this.Body, Tone.Mix(this.Dark, this.Body, 0.22), this.Edge);
    }

    public DiceSkin Skin { get; }

    public Tone Body { get; }

    public Tone Dark { get; }

    public Tone Edge { get; }

    public Tone Ink { get; }

    public bool IsMetal { get; }

    public bool IsClear { get; }

    public double Gloss { get; }

    public SKImage Texture { get; }

    public static DieMaterial Of(DiceSkin skin) => Known.GetOrAdd(skin, s => new DieMaterial(s));

    private static string ProgramFor(DiceEffect effect) => effect switch
    {
        DiceEffect.Dust => Bone,
        DiceEffect.Coins or DiceEffect.Smoke => Hammered,
        DiceEffect.Splash => Deep,
        DiceEffect.Stars => Nebula,
        DiceEffect.Flames => Blaze,
        _ => Swirl,
    };
}
