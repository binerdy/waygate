using System.Text.Json.Serialization;
using Waygate.Core.Battles;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;

namespace Waygate.Core.Campaigns;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
[JsonDerivedType(typeof(CampaignInfo), "campaign")]
[JsonDerivedType(typeof(Member), "member")]
[JsonDerivedType(typeof(Scene), "scene")]
[JsonDerivedType(typeof(LogEntry), "log")]
[JsonDerivedType(typeof(Note), "note")]
[JsonDerivedType(typeof(Check), "check")]
[JsonDerivedType(typeof(SessionRecord), "session-record")]
[JsonDerivedType(typeof(CatalogEntry), "entry")]
[JsonDerivedType(typeof(Picture), "picture")]
[JsonDerivedType(typeof(GameMap), "map")]
[JsonDerivedType(typeof(Proposal), "proposal")]
[JsonDerivedType(typeof(BattleProposal), "battle-proposal")]
[JsonDerivedType(typeof(Character), "character")]
[JsonDerivedType(typeof(HeroChange), "hero-change")]
[JsonDerivedType(typeof(SeenHero), "seen-hero")]
[JsonDerivedType(typeof(Battle), "battle")]
public abstract record Document
{
    public string Id { get; init; } = Ids.New();
}
