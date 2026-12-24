using System.ComponentModel;

namespace Waygate.Infrastructure.Ai;

internal sealed record OpponentDraft(
    [property: Description("Name of a creature from the rules, or name or id of an entry that has fighting values. Use search_rules to find creatures.")] string Name,
    [property: Description("How many of them.")] int Count = 1);
