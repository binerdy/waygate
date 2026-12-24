namespace Waygate.Core.Table;

public sealed record CommandOutcome(Revision? Revision, IReadOnlyList<TableSignal> Signals, string? Error, string? CreatedId = null)
{
    public bool IsAccepted => this.Error is null;

    public static CommandOutcome Rejected(string error) => new(null, [], error);
}
