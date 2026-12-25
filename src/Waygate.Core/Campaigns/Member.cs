namespace Waygate.Core.Campaigns;

public sealed record Member : Document
{
    public string Name { get; init; } = string.Empty;

    public string PublicKey { get; init; } = string.Empty;

    // Of a player who has not connected since key pairs exist; the public key takes its place.
    public string SecretHash { get; init; } = string.Empty;

    public bool IsApproved { get; init; }

    public string DiceSkinId { get; init; } = Dice.DiceSkin.DefaultId;

    public string? PictureId { get; init; }
}
