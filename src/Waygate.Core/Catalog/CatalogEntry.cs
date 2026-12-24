using Waygate.Core.Campaigns;
using Waygate.Core.Rules;

namespace Waygate.Core.Catalog;

public sealed record CatalogEntry : Document
{
    public string Kind { get; init; } = EntryKind.Person;

    public string Name { get; init; } = string.Empty;

    public string Alias { get; init; } = string.Empty;

    public string? ParentId { get; init; }

    public IReadOnlyList<string> Tags { get; init; } = [];

    public IReadOnlyList<Snippet> Snippets { get; init; } = [];

    public IReadOnlyList<Relation> Relations { get; init; } = [];

    public IReadOnlyList<string> PictureIds { get; init; } = [];

    public IReadOnlyList<InventoryItem> Inventory { get; init; } = [];

    public Creature? Stats { get; init; }

    public IReadOnlyList<Unlock> Unlocks { get; init; } = [];

    public bool IsKnownTo(string characterId) => this.Unlocks.Any(u => u.CharacterId == characterId);

    public bool IsUnlocked(string partId, IEnumerable<string> characterIds) =>
        this.Unlocks.Any(u => u.PartId == partId && characterIds.Contains(u.CharacterId));
}
