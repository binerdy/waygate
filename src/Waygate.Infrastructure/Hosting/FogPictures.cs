using System.Collections.Concurrent;
using Waygate.Core.Battles;
using Waygate.Core.Catalog;
using Waygate.Infrastructure.Storage;

namespace Waygate.Infrastructure.Hosting;

internal sealed class FogPictures(CampaignStore store, IFogPainter? painter)
{
    private const int MostKept = 3;

    private readonly ConcurrentDictionary<string, Lazy<PictureContent?>> painted = new();
    private readonly ConcurrentQueue<string> order = new();

    public PictureContent? Get(GameMap map)
    {
        // Without a painter nothing is better than too much.
        if (painter is null || Fog.PictureIdOf(map) is not { } id)
        {
            return null;
        }

        var picture = this.painted.GetOrAdd(id, key =>
        {
            this.order.Enqueue(key);
            return new Lazy<PictureContent?>(() => store.GetPicture(map.PictureId!) is { } original ? painter.Cover(original, map.Grid, map.Uncovered) : null);
        }).Value;
        while (this.order.Count > MostKept && this.order.TryDequeue(out var oldest))
        {
            this.painted.TryRemove(oldest, out _);
        }

        return picture;
    }
}
