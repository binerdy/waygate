using Waygate.Core.Catalog;
using Waygate.Infrastructure.Hosting;
using Waygate.Infrastructure.Storage;

namespace Waygate.ApiTests.Support;

internal sealed class PaleFog : IFogPainter
{
    public int Painted { get; private set; }

    public PictureContent? Cover(PictureContent picture, MapGrid grid, IReadOnlyList<Cell> uncovered)
    {
        this.Painted++;
        return new PictureContent("image/jpeg", [(byte)uncovered.Count]);
    }
}
