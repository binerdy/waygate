namespace Waygate.Core.Campaigns;

public static class LookAnimation
{
    public const string Snow = "Snow";
    public const string Rain = "Rain";
    public const string Embers = "Embers";
    public const string Fireflies = "Fireflies";
    public const string Stars = "Stars";
    public const string Mist = "Mist";
    public const string Leaves = "Leaves";
    public const string Bubbles = "Bubbles";

    public static IReadOnlyList<string> All { get; } = [Snow, Rain, Embers, Fireflies, Stars, Mist, Leaves, Bubbles];
}
