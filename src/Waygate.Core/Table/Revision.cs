namespace Waygate.Core.Table;

public sealed record Revision(long Number, DateTimeOffset At, string? MemberId, string Label, IReadOnlyList<DocumentChange> Changes, long? Undoes = null, bool IsUndoable = true);
