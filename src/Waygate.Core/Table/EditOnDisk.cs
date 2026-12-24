using Waygate.Core.Campaigns;

namespace Waygate.Core.Table;

// The Dungeon Master changed the campaign's files with another program.
public sealed record EditOnDisk(IReadOnlyList<Document> Changed, IReadOnlyList<string> Removed) : Command;
