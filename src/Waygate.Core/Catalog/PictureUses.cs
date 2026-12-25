using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Characters;
using Waygate.Core.Table;

namespace Waygate.Core.Catalog;

// Nobody sorts pictures by hand: what uses them says what they are.
public sealed class PictureUses
{
    private readonly ILookup<string, (PictureUse Use, string Name)> known;

    public PictureUses(CampaignState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        this.known = state.All<GameMap>().Where(m => m.PictureId is not null).Select(m => (Id: m.PictureId!, Use: PictureUse.Map, m.Name))
            .Concat(state.All<CatalogEntry>().SelectMany(e => e.PictureIds.Select(p => (Id: p, Use: UseOf(e.Kind), e.Name))))
            .Concat(state.All<Character>().Where(c => c.PortraitId is not null).Select(c => (Id: c.PortraitId!, Use: PictureUse.Figure, c.Name)))
            .Concat(state.All<Battle>().SelectMany(b => b.Combatants).Where(c => c.PictureId is not null).Select(c => (Id: c.PictureId!, Use: PictureUse.Figure, c.Name)))
            .Concat(state.All<Member>().Where(m => m.PictureId is not null).Select(m => (Id: m.PictureId!, Use: PictureUse.Figure, m.Name)))
            .Concat(state.Info.DungeonMasterPictureId is { } face ? [(Id: face, Use: PictureUse.Figure, Name: state.Info.DungeonMaster)] : [])
            .Distinct()
            .ToLookup(u => u.Id, u => (u.Use, u.Name));
    }

    public bool IsUsedAs(string pictureId, PictureUse use) => use == PictureUse.Other ? !this.known.Contains(pictureId) || this.known[pictureId].Any(u => u.Use == use) : this.known[pictureId].Any(u => u.Use == use);

    public IEnumerable<string> NamesOf(string pictureId) => this.known[pictureId].Select(u => u.Name).Distinct();

    private static PictureUse UseOf(string kind) => kind switch
    {
        EntryKind.Person or EntryKind.Creature => PictureUse.Figure,
        EntryKind.Handout => PictureUse.Handout,
        _ => PictureUse.Other,
    };
}
