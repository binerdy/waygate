namespace Waygate.Core.Dice;

public sealed record DiceSkin(string Id, string Name, string Theme, string Body, string BodyDark, string Edge, string Ink, DiceEffect Effect)
{
    public const string DefaultId = "ember";

    public static IReadOnlyList<DiceSkin> All { get; } =
    [
        new("ember", "Hearth Ember", "tavern", "#B4412A", "#4A1410", "#F2B25C", "#FFF1D6", DiceEffect.Sparks),
        new("ivory", "Old Ivory", "tavern", "#EFE3C8", "#A08D66", "#6E5A35", "#2E2413", DiceEffect.Dust),
        new("emerald", "Forest Glass", "tavern", "#2F8F62", "#0E3B2A", "#A8F0C6", "#F2FFF6", DiceEffect.Sparks),
        new("doubloon", "Gold Doubloon", "pirate", "#E0A92E", "#7A4C0B", "#FFF0A8", "#3D2205", DiceEffect.Coins),
        new("deepsea", "Deep Sea", "pirate", "#1C6F8C", "#06283B", "#7FE3F2", "#EAFDFF", DiceEffect.Splash),
        new("cannon", "Cannon Iron", "pirate", "#4B4F57", "#15171B", "#E2563B", "#F6E9D8", DiceEffect.Smoke),
        new("arcane", "Arcane Violet", "wizard", "#6C46C9", "#1F0F4D", "#E4C9FF", "#FFF8E1", DiceEffect.Stars),
        new("moonstone", "Moonstone", "wizard", "#BFD4EE", "#5D7396", "#FFFFFF", "#1B2A44", DiceEffect.Stars),
        new("phoenix", "Phoenix Feather", "wizard", "#D9461E", "#5A0F12", "#FFD36B", "#FFF6DA", DiceEffect.Flames),
    ];

    public static DiceSkin Find(string? id) => All.FirstOrDefault(s => s.Id == id) ?? All[0];
}
