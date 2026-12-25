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

    // Besides the one the check asks for.
    public IReadOnlyList<CheckWay> OtherWays { get; init; } = [];

    // Players may come up with something else.
    public bool AllowsIdeas { get; init; }

    public IReadOnlyList<CheckIdea> Ideas { get; init; } = [];

    public IReadOnlyList<string> CharacterIds { get; init; } = [];

    public IReadOnlyList<CheckResult> Results { get; init; } = [];

    public bool IsOpen { get; init; } = true;

    public DateTimeOffset At { get; init; }

    public IReadOnlyList<CheckWay> WaysFor(string characterId) =>
        [new CheckWay(this.Ability, this.Kind == CheckKind.Skill ? this.SkillId : null) { TargetNumber = this.TargetNumber }, .. this.OtherWays.Where(w => w.CharacterId is null || w.CharacterId == characterId).Select(w => w with { TargetNumber = w.TargetNumber ?? this.TargetNumber })];

    public CheckResult? ResultOf(string characterId) => this.Results.FirstOrDefault(r => r.CharacterId == characterId);
}
