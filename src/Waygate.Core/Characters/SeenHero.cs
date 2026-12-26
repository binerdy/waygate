using Waygate.Core.Campaigns;

namespace Waygate.Core.Characters;

// The hero as the Dungeon Master last looked at it, so the next review can show what is new.
public sealed record SeenHero : Document
{
    public required string CharacterId { get; init; }

    public required Character Hero { get; init; }

    public static string IdOf(string characterId) => $"{characterId}-seen";

    public static SeenHero Of(Character hero) => new() { Id = IdOf(hero.Id), CharacterId = hero.Id, Hero = hero with { Comments = [] } };
}
