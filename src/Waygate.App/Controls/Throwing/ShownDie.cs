using Waygate.App.Controls.Painting;

namespace Waygate.App.Controls.Throwing;

internal sealed record ShownDie(DieLook Look, bool IsDropped, int ThrowIndex)
{
    public RiggedDie Rigged => new(this.Look.Solid, this.Look.Result);
}
