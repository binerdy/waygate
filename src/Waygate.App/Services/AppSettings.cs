using Waygate.Core.Dice;
using Waygate.Infrastructure.Ai;

namespace Waygate.App.Services;

public sealed record AppSettings
{
    public string Name { get; init; } = string.Empty;

    public string MemberId { get; init; } = string.Empty;

    public string Secret { get; init; } = string.Empty;

    public string DiceSkinId { get; init; } = DiceSkin.DefaultId;

    public string ThemeId { get; init; } = "tavern";

    public bool FollowsCampaignTheme { get; init; } = true;

    public bool HasSound { get; init; } = true;

    public string TriedUpdate { get; init; } = string.Empty;

    public AiSettings Ai { get; init; } = new();
}
