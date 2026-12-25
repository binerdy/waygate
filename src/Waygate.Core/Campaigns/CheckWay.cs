using Waygate.Core.Rules;

namespace Waygate.Core.Campaigns;

// One way to master a challenge. Without a number of its own it is as hard as the challenge itself.
public sealed record CheckWay(Ability Ability, string? SkillId = null)
{
    public int? TargetNumber { get; init; }

    public string Text { get; init; } = string.Empty;

    // Somebody's own idea that nobody else can use.
    public string? CharacterId { get; init; }
}
