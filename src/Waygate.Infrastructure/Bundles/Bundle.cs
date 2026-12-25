using Waygate.Core.Bundles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Infrastructure.Storage;
using Waygate.Infrastructure.Storage.Disk;

namespace Waygate.Infrastructure.Bundles;

// Building blocks for other campaigns. On the disk it is a campaign like every other, so everybody can make one.
public sealed class Bundle
{
    private readonly DocumentFiles files;

    internal Bundle(string folder)
    {
        this.files = new DocumentFiles(new DiskFolder(folder), $"{CampaignStore.PlaythroughFolder}/none", "system/removed");
        this.files.Scan();
        this.Name = this.files.Documents.Values.OfType<CampaignInfo>().First().Name;
        this.Documents = [.. BundleChoice.Offered(this.files.Documents.Values)];
    }

    public string Name { get; }

    public IReadOnlyList<Document> Documents { get; }

    public IEnumerable<Picture> Pictures => this.Documents.OfType<Picture>();

    public byte[]? PictureBytes(string id)
    {
        lock (this.files)
        {
            return this.files.GetPicture(id)?.Bytes;
        }
    }
}
