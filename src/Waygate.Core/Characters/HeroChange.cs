using System.Text.Json.Serialization;
using Waygate.Core.Campaigns;

namespace Waygate.Core.Characters;

// What a player would like to change about a hero in play. The hero itself stays as it is until the Dungeon Master agrees.
public sealed record HeroChange : Document
{
    public required string CharacterId { get; init; }

    public CharacterStatus Status { get; init; }

    // Counted by the hub, so nobody approves something other than what they looked at.
    public int Version { get; init; }

    // The hero the player started from; only what differs from it counts as changed.
    public required Character Base { get; init; }

    public required Character Edited { get; init; }

    [JsonIgnore]
    public bool IsWaiting => this.Status == CharacterStatus.Submitted;

    public static string IdOf(string characterId) => $"{characterId}-change";

    public static bool IsFor(Character hero) => hero.IsSettled || hero.Status == CharacterStatus.Approved;

    public static HeroChange Of(Character hero) => new() { Id = IdOf(hero.Id), CharacterId = hero.Id, Base = hero, Edited = hero with { Comments = [] } };

    public Character ApplyTo(Character hero) => HeroMerge.Apply(hero, this.Base, this.Edited);
}
