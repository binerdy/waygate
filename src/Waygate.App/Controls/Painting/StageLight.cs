using Waygate.App.Controls.Shaping;

namespace Waygate.App.Controls.Painting;

internal sealed record StageLight(Vec Key, Tone KeyTone, Tone Ambient, Tone Rim, Tone Ground)
{
    public static StageLight Tavern { get; } = new(new Vec(-0.5, 0.42, 0.76).Unit, new Tone(1.0, 0.9, 0.74), new Tone(0.34, 0.27, 0.22), new Tone(1, 0.62, 0.28), new Tone(0.32, 0.18, 0.08));

    public static StageLight Pirate { get; } = new(new Vec(-0.42, 0.5, 0.76).Unit, new Tone(1.0, 0.95, 0.84), new Tone(0.28, 0.34, 0.38), new Tone(0.45, 0.85, 0.95), new Tone(0.14, 0.2, 0.2));

    public static StageLight Wizard { get; } = new(new Vec(-0.46, 0.45, 0.77).Unit, new Tone(0.95, 0.92, 1.0), new Tone(0.31, 0.28, 0.44), new Tone(0.75, 0.6, 1), new Tone(0.36, 0.26, 0.6));

    public static StageLight For(string themeId) => themeId switch
    {
        "pirate" => Pirate,
        "wizard" => Wizard,
        _ => Tavern,
    };
}
