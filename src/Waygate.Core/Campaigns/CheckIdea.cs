namespace Waygate.Core.Campaigns;

public sealed record CheckIdea
{
    public string Id { get; init; } = Ids.New();

    public required string CharacterId { get; init; }

    public string Text { get; init; } = string.Empty;

    public bool? IsAccepted { get; init; }
}
