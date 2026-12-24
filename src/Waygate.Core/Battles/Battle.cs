using System.Text.Json.Serialization;
using Waygate.Core.Campaigns;

namespace Waygate.Core.Battles;

public sealed record Battle : Document
{
    public string Name { get; init; } = string.Empty;

    public string Notes { get; init; } = string.Empty;

    public BattleStatus Status { get; init; }

    public string? MapId { get; init; }

    public IReadOnlyList<Combatant> Combatants { get; init; } = [];

    public int Round { get; init; }

    public string? CurrentId { get; init; }

    public IReadOnlyList<PendingReaction> Pending { get; init; } = [];

    public SuspendedMove? Suspended { get; init; }

    public bool HidesFoeRolls { get; init; }

    [JsonIgnore]
    public IEnumerable<Combatant> InOrder => this.Combatants
        .Where(c => c.Initiative is not null)
        .OrderByDescending(c => c.Initiative)
        .ThenByDescending(c => c.InitiativeBonus)
        .ThenBy(c => c.Id, StringComparer.Ordinal);

    public Combatant? Find(string? id) => this.Combatants.FirstOrDefault(c => c.Id == id);

    public Battle With(Combatant changed)
    {
        ArgumentNullException.ThrowIfNull(changed);
        return this with { Combatants = [.. this.Combatants.Select(c => c.Id == changed.Id ? changed : c)] };
    }
}
