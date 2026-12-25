using Waygate.Core.Campaigns;

namespace Waygate.Core.Table;

public sealed record AddFromBundle(IReadOnlyList<Document> Documents, string BundleName) : Command;
