using Waygate.Core.Campaigns;
using Waygate.Core.Table;

namespace Waygate.Infrastructure.Sessions;

// The command for the hub and what the player sees until then; without a document it is a removal.
internal sealed record OfflineEdit(Command Command, string Id, Document? Document);
