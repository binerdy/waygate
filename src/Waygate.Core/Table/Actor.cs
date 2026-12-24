namespace Waygate.Core.Table;

public sealed record Actor(string? MemberId, bool IsDungeonMaster)
{
    public static Actor DungeonMaster { get; } = new(null, true);

    public static Actor Player(string memberId) => new(memberId, false);
}
