namespace Waygate.Core.Dice;

public sealed record DiceThrow
{
    public string Id { get; init; } = Ids.New();

    public string Thrower { get; init; } = string.Empty;

    public string? CharacterId { get; init; }

    public string Label { get; init; } = string.Empty;

    public string SkinId { get; init; } = DiceSkin.DefaultId;

    public int Seed { get; init; }

    public required DiceRoll Roll { get; init; }

    public string? Outcome { get; init; }

    public bool IsSecret { get; init; }
}
