using Waygate.Core.Catalog;
using Waygate.Infrastructure.Storage;

namespace Waygate.Infrastructure.Hosting;

// The size in pixels must stay, because the grid is measured in them.
public interface IFogPainter
{
    PictureContent? Cover(PictureContent picture, MapGrid grid, IReadOnlyList<Cell> uncovered);
}
