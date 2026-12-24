using Waygate.Core.Campaigns;

namespace Waygate.Core.Table;

public sealed record CallCheck(Check Check) : Command;
