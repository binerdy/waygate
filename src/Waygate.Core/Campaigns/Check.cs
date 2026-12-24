using Waygate.Core.Dice;
using Waygate.Core.Rules;

namespace Waygate.Core.Campaigns;

public sealed record Check : Document
{
    public string Title { get; init; } = string.Empty;

    public CheckKind Kind { get; init; }

    public Ability Ability { get; init; }

    public string? SkillId { get; init; }

    public int? TargetNumber { get; init; }

    public bool ShowsTargetNumber { get; init; }

    public RollMode Mode { get; init; }

    public IReadOnlyList<string> CharacterIds { get; init; } = [];

    public IReadOnlyList<CheckResult> Results { get; init; } = [];

    public bool IsOpen { get; init; } = true;

    public DateTimeOffset At { get; init; }

    public CheckResult? ResultOf(string characterId) => this.Results.FirstOrDefault(r => r.CharacterId == characterId);
}
