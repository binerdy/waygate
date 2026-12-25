namespace Waygate.Core.Campaigns;

public sealed record Member : Document
{
    public string Name { get; init; } = string.Empty;

    // Only on the hub's machine; projections for players never contain it.
    public string SecretHash { get; init; } = string.Empty;

    public bool IsApproved { get; init; }

    public string DiceSkinId { get; init; } = Dice.DiceSkin.DefaultId;

    public string? PictureId { get; init; }
}
