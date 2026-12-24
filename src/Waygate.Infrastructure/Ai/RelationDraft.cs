using System.ComponentModel;

namespace Waygate.Infrastructure.Ai;

internal sealed record RelationDraft(
    [property: Description("Name or id of an existing entry or hero.")] string Target,
    [property: Description("How the two are connected, for example: member of, hates, owes money to.")] string Label);
