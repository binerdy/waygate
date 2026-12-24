using Waygate.App.Controls.Painting;
using Waygate.App.Theming;

namespace Waygate.App.Controls.Boards;

// How a theme moves: embers in the tavern, spray at sea, runes among wizards.
internal sealed record EffectStyle(RingShape Ring, Sprite Spark, Sprite Ornament, double Weight, double Swirl, Tone Tint)
{
    private static readonly EffectStyle Tavern = new(RingShape.Rough, Sprite.Drop, Sprite.Flame, -0.25, 0, new Tone(1, 0.62, 0.24));
    private static readonly EffectStyle Pirate = new(RingShape.Wave, Sprite.Drop, Sprite.Bubble, 0.85, 0, new Tone(0.66, 0.92, 1));
    private static readonly EffectStyle Wizard = new(RingShape.Sigil, Sprite.Star, Sprite.Rune, 0, 0.9, new Tone(0.78, 0.62, 1));

    public static EffectStyle Of(ThemePalette palette) => palette.Id switch
    {
        "pirate" => Pirate,
        "wizard" => Wizard,
        _ => Tavern,
    };
}
