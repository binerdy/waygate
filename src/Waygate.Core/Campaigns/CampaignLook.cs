namespace Waygate.Core.Campaigns;

// A look the Dungeon Master made for this campaign. Missing colors come from the theme it is based on.
public sealed record CampaignLook
{
    // Decides about dice, effects and sounds as well.
    public string BasedOn { get; init; } = "tavern";

    public string? PictureId { get; init; }

    // From 0, the picture as it is, to 1, black.
    public double Darkness { get; init; } = 0.35;

    public IReadOnlyList<string> Animations { get; init; } = [];

    public string? Background { get; init; }

    public string? Panel { get; init; }

    public string? Text { get; init; }

    public string? Accent { get; init; }

    public string? Danger { get; init; }

    public string? Success { get; init; }
}
