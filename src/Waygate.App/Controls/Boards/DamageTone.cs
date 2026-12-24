using Waygate.App.Controls.Painting;

namespace Waygate.App.Controls.Boards;

internal static class DamageTone
{
    private static readonly (string Name, Tone Tone)[] Known =
    [
        ("FIRE", new Tone(1, 0.55, 0.16)),
        ("COLD", new Tone(0.5, 0.86, 1)),
        ("LIGHTNING", new Tone(0.62, 0.78, 1)),
        ("THUNDER", new Tone(0.72, 0.72, 1)),
        ("ACID", new Tone(0.7, 0.95, 0.22)),
        ("POISON", new Tone(0.45, 0.85, 0.3)),
        ("NECROTIC", new Tone(0.62, 0.42, 0.85)),
        ("RADIANT", new Tone(1, 0.9, 0.5)),
        ("PSYCHIC", new Tone(1, 0.5, 0.85)),
        ("FORCE", new Tone(0.78, 0.55, 1)),
    ];

    public static Tone Heal { get; } = new(0.42, 0.95, 0.55);

    public static Tone Of(string text)
    {
        var kind = text.ToUpperInvariant();
        return Known.FirstOrDefault(k => kind.Contains(k.Name, StringComparison.Ordinal)) is { Name: not null } known ? known.Tone : new Tone(1, 0.42, 0.34);
    }
}
