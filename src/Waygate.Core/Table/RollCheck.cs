namespace Waygate.Core.Table;

public sealed record RollCheck(string CheckId, string CharacterId, int? PhysicalRoll = null) : Command
{
    public int Way { get; init; }

    // Ids of what the player adds before rolling.
    public IReadOnlyList<string> HelpIds { get; init; } = [];
}
