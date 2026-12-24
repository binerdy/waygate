using Waygate.Core.Campaigns;

namespace Waygate.Core.Table;

public sealed record DocumentChange(string DocumentId, Document? Before, Document? After);
