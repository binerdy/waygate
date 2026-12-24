using Waygate.Core.Campaigns;

namespace Waygate.Core.Table;

public sealed record SaveNote(Note Note) : Command;
