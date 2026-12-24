namespace Waygate.Core.Table;

public sealed record ApproveMember(string MemberId, bool IsApproved) : Command;
