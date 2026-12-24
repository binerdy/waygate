namespace Waygate.Core.Campaigns;

public sealed record CampaignInfo : Document
{
    public const string FixedId = "campaign";

    public CampaignInfo() => this.Id = FixedId;

    public string Name { get; init; } = string.Empty;

    public string Summary { get; init; } = string.Empty;

    public string PackId { get; init; } = "base";

    public string Theme { get; init; } = "tavern";

    public bool AllowsPhysicalDice { get; init; } = true;
}
