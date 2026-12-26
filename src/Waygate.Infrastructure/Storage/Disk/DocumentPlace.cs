using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;

namespace Waygate.Infrastructure.Storage.Disk;

// Where a document lives: what was prepared belongs to the campaign, what happened to one playthrough.
internal sealed record DocumentPlace(string Folder, string Name)
{
    public const string Extension = ".yaml";
    public const string Pictures = "pictures";
    public const string Story = "story";

    private static readonly (string Folder, Type Type)[] Campaign =
    [
        (Story, typeof(CatalogEntry)), ("maps", typeof(GameMap)), ("notes", typeof(Note)), ("battles", typeof(Battle)), (Pictures, typeof(Picture)),
        ("suggestions/entries", typeof(Proposal)), ("suggestions/battles", typeof(BattleProposal)),
    ];

    private static readonly (string Folder, Type Type)[] Playthrough =
    [
        ("players", typeof(Member)), ("characters", typeof(Character)), ("changes", typeof(HeroChange)), ("reviews", typeof(SeenHero)), ("notes", typeof(Note)), ("checks", typeof(Check)), ("records", typeof(SessionRecord)), ("battles", typeof(Battle)),
    ];

    public static IEnumerable<(string Folder, Type Type)> Folders(string playthrough) =>
        Campaign.Concat(Playthrough.Select(p => ($"{playthrough}/{p.Folder}", p.Type)));

    public static IEnumerable<(string File, Type Type)> SingleFiles(string playthrough) =>
        [($"campaign{Extension}", typeof(CampaignInfo)), ($"{playthrough}/scene{Extension}", typeof(Scene))];

    public static DocumentPlace Of(Document document, string playthrough) => document switch
    {
        CampaignInfo => new(string.Empty, "campaign"),
        Scene => new(playthrough, "scene"),
        CatalogEntry entry => new($"{Story}/{FileNames.From(entry.Kind, "Other")}", FileNames.From(entry.Name, entry.Kind)),
        GameMap map => new("maps", FileNames.From(map.Name, "Map")),
        Picture picture => new(Pictures, FileNames.From(picture.Name, "Picture")),
        Proposal proposal => new("suggestions/entries", FileNames.From(proposal.Entry.Name, "Suggestion")),
        BattleProposal proposal => new("suggestions/battles", FileNames.From(proposal.Battle.Name, "Suggestion")),
        Battle { Status: BattleStatus.Prepared } battle => new("battles", FileNames.From(battle.Name, "Battle")),
        Battle battle => new($"{playthrough}/battles", FileNames.From(battle.Name, "Battle")),
        Member member => new($"{playthrough}/players", FileNames.From(member.Name, "Player")),
        Character character => new($"{playthrough}/characters", FileNames.From(character.Name, "Character")),
        HeroChange change => new($"{playthrough}/changes", FileNames.From(change.Base.Name, "Character")),
        SeenHero seen => new($"{playthrough}/reviews", FileNames.From(seen.Hero.Name, "Character")),
        Note { CharacterId: null, IsOnlyThisPlaythrough: false } note => new("notes", FileNames.From(note.Title, "Note")),
        Note note => new($"{playthrough}/notes", FileNames.From(note.Title, "Note")),
        Check check => new($"{playthrough}/checks", FileNames.From(check.Title, "Check")),
        SessionRecord record => new($"{playthrough}/records", FileNames.From($"{record.Day:yyyy-MM-dd} {record.Title}".Trim(), "Record")),
        _ => throw new NotSupportedException($"{document.GetType().Name} has no file."),
    };

    public static string? NameOf(Document? document) => document switch
    {
        CatalogEntry entry => entry.Name,
        GameMap map => map.Name,
        Picture picture => picture.Name,
        Battle battle => battle.Name,
        Member member => member.Name,
        Character character => character.Name,
        _ => null,
    };
}
