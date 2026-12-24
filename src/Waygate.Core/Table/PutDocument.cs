using Waygate.Core.Campaigns;

namespace Waygate.Core.Table;

// The Dungeon Master may replace anything at any time.
public sealed record PutDocument(Document Document, string Label = "Edit") : Command;
