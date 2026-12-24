using Waygate.Core.Catalog;

namespace Waygate.App.Controls.Graphs;

internal sealed class GraphBody(GraphNode node, double x, double y)
{
    public GraphNode Node { get; set; } = node;

    public double X { get; set; } = x;

    public double Y { get; set; } = y;

    public double SpeedX { get; set; }

    public double SpeedY { get; set; }

    public int Links { get; set; }

    public bool IsHeld { get; set; }

    public double Radius => (this.Node.Kind == EntryKind.Hero ? 21 : 16) + Math.Min(13, Math.Sqrt(this.Links) * 3.4);
}
