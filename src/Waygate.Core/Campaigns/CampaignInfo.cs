using System.Text.Json.Serialization;

namespace Waygate.Core.Campaigns;

public sealed record CampaignInfo : Document
{
    public const string FixedId = "campaign";
    public const string OwnTheme = "own";

    public CampaignInfo() => this.Id = FixedId;

    public string Name { get; init; } = string.Empty;

    public string Summary { get; init; } = string.Empty;

    public string PackId { get; init; } = "base";

    // One of the built-in themes, or "own" for the look below.
    public string Theme { get; init; } = "tavern";

    public CampaignLook? Look { get; init; }

    [JsonIgnore]
    public string BaseTheme => this.Theme == OwnTheme ? this.Look?.BasedOn ?? "tavern" : this.Theme;

    // The name of the person, shown below their role.
    public string DungeonMaster { get; init; } = string.Empty;

    public string? DungeonMasterPictureId { get; init; }

    public bool AllowsPhysicalDice { get; init; } = true;
}
