using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Table;

namespace Waygate.Core.Bundles;

public static class BundleChoice
{
    public static IEnumerable<Document> Offered(IEnumerable<Document> documents) => documents.Where(d => d is CatalogEntry or GameMap or Picture);

    // What was chosen with the pictures it needs, cut loose from everything the campaign does not have.
    public static IReadOnlyList<Document> Take(CampaignState campaign, IReadOnlyCollection<Document> bundle, IReadOnlySet<string> chosenIds)
    {
        ArgumentNullException.ThrowIfNull(campaign);
        var chosen = Offered(bundle).Where(d => chosenIds.Contains(d.Id)).ToList();
        var pictureIds = chosen.SelectMany(PicturesOf).ToHashSet();
        var pictures = bundle.OfType<Picture>().Where(p => pictureIds.Contains(p.Id));
        var taken = chosen.Concat(pictures).DistinctBy(d => d.Id).Where(d => campaign.Get<Document>(d.Id) is null).ToList();
        var known = taken.Select(d => d.Id).Concat(campaign.Documents.Keys).ToHashSet();
        return [.. taken.Select(d => Loosen(d, known))];
    }

    public static IEnumerable<string> PicturesOf(Document document) => document switch
    {
        CatalogEntry entry => entry.PictureIds,
        GameMap { PictureId: { } id } => [id],
        _ => [],
    };

    private static Document Loosen(Document document, HashSet<string> known) => document switch
    {
        CatalogEntry entry => entry with
        {
            ParentId = Known(entry.ParentId, known),
            PictureIds = [.. entry.PictureIds.Where(known.Contains)],
            Relations = [.. entry.Relations.Where(r => known.Contains(r.TargetId))],
            Snippets = [.. entry.Snippets.Select(s => s with { Text = ReferenceText.Replace(s.Text, (id, shown) => known.Contains(id) ? ReferenceText.Write(shown, id) : shown) })],
            Unlocks = [],
        },
        GameMap map => map with { PictureId = Known(map.PictureId, known), Markers = [.. map.Markers.Select(m => m with { TargetId = Known(m.TargetId, known) })], Uncovered = [] },
        Picture picture => picture with { MemberId = null, OtherMemberIds = [] },
        _ => document,
    };

    private static string? Known(string? id, HashSet<string> known) => id is not null && known.Contains(id) ? id : null;
}
