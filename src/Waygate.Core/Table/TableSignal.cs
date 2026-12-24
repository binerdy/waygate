using Waygate.Core.Catalog;
using Waygate.Core.Dice;

namespace Waygate.Core.Table;

// Moments to animate. They are not stored: the documents already contain the result.
public sealed record TableSignal
{
    public SignalKind Kind { get; init; }

    public DiceThrow? Throw { get; init; }

    public string? BattleId { get; init; }

    public string? SourceId { get; init; }

    public string? TargetId { get; init; }

    public IReadOnlyList<Cell> Path { get; init; } = [];

    public int Amount { get; init; }

    public string Text { get; init; } = string.Empty;

    // What decides about the look: a type of damage or the id of a basic action.
    public string Style { get; init; } = string.Empty;

    public bool IsSpell { get; init; }

    public bool IsCritical { get; init; }

    public bool IsForDungeonMasterOnly { get; init; }

    // Null means everyone at the table.
    public IReadOnlyList<string>? CharacterIds { get; init; }

    // The outcome would tell the others something about a target number that is kept secret.
    public bool HidesOutcome { get; init; }

    public TableSignal WithTexts(Func<string, string> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        return this with { Text = change(this.Text), Throw = this.Throw is { } thrown ? thrown with { Thrower = change(thrown.Thrower), Label = change(thrown.Label) } : null };
    }
}
