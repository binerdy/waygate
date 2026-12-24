using Waygate.Core.Campaigns;

namespace Waygate.Core.Catalog;

public sealed record Picture : Document
{
    public string Name { get; init; } = string.Empty;

    public string MediaType { get; init; } = "image/png";

    public int Width { get; init; }

    public int Height { get; init; }

    public IReadOnlyList<string> Tags { get; init; } = [];

    public string? MemberId { get; init; }

    // Players who uploaded a picture that was already part of the campaign.
    public IReadOnlyList<string> OtherMemberIds { get; init; } = [];

    public bool IsFrom(string memberId) => this.MemberId == memberId || this.OtherMemberIds.Contains(memberId);
}
