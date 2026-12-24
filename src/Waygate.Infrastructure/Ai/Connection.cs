namespace Waygate.Infrastructure.Ai;

internal sealed record Connection(CampaignNode Source, CampaignNode Target, string Label, bool IsMention = false);
