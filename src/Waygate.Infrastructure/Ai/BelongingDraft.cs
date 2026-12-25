using System.ComponentModel;

namespace Waygate.Infrastructure.Ai;

internal sealed record BelongingDraft(
    [property: Description("Name of an item from the rules (see list_hero_options with Items), of something the hero already carries, or of something of their own.")] string Name,
    [property: Description("How many the hero has afterwards. 0 removes it.")] int Quantity = 1,
    [property: Description("Whether it is worn or held.")] bool? IsEquipped = null,
    [property: Description("A short note about it.")] string? Notes = null);
