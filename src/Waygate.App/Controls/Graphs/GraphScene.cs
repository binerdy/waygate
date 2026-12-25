using SkiaSharp;
using Waygate.App.Controls.Shaping;
using Waygate.Core.Catalog;

namespace Waygate.App.Controls.Graphs;

internal sealed class GraphScene
{
    private HashSet<string> near = [];

    public Viewport View { get; } = new(0.12, 3.2);

    public GraphLayout Layout { get; } = new();

    public string? SelectedId { get; set; }

    public IReadOnlySet<string> Fresh { get; set; } = new HashSet<string>();

    public string? HoveredId { get; private set; }

    public double Focus { get; private set; }

    public bool IsLive => this.Layout.IsMoving || this.View.IsMoving || (this.HoveredId is null ? this.Focus > 0 : this.Focus < 1);

    public void Show(CampaignGraph graph)
    {
        this.Layout.Show(graph);
        if (this.HoveredId is not null && this.Layout.Find(this.HoveredId) is null)
        {
            this.Hover(null);
        }
    }

    public void Fit(SKSize size) => this.View.Fit(this.Layout.Bounds(), size, 36);

    public void Advance(double seconds)
    {
        if (this.Layout.IsMoving)
        {
            this.Layout.Step();
        }

        this.View.Advance(seconds);
        this.Focus = Ease.Clamp(this.Focus + (seconds * (this.HoveredId is null ? -5 : 7)));
        if (this.HoveredId is null && this.Focus <= 0)
        {
            this.near = [];
        }
    }

    // Zoomed out, nodes shrink less than the distances between them, so their colours stay visible.
    public double RadiusOf(GraphBody body) => body.Radius * (this.View.Scale < 1 ? Math.Pow(this.View.Scale, 0.72) : this.View.Scale);

    public bool Hover(string? id)
    {
        if (id == this.HoveredId)
        {
            return false;
        }

        this.HoveredId = id;
        if (id is not null)
        {
            this.near = [id, .. this.Layout.Links.Where(l => l.Edge.FromId == id || l.Edge.ToId == id).SelectMany(l => new[] { l.Edge.FromId, l.Edge.ToId })];
        }

        return true;
    }

    public double VisibilityOf(string id) => this.near.Count == 0 || this.near.Contains(id) ? 1 : 1 - (0.82 * this.Focus);

    public bool IsNextToSelection(string id) => this.SelectedId is { } chosen && this.Layout.Links.Any(l => (l.Edge.FromId == chosen && l.Edge.ToId == id) || (l.Edge.ToId == chosen && l.Edge.FromId == id));

    public string? HitTest(SKPoint point)
    {
        var world = this.View.ToWorld(point);
        return this.Layout.Bodies
            .Select(b => (b.Node.Id, Gap: (Math.Sqrt(((b.X - world.X) * (b.X - world.X)) + ((b.Y - world.Y) * (b.Y - world.Y))) * this.View.Scale) - this.RadiusOf(b)))
            .Where(b => b.Gap < 5)
            .OrderBy(b => b.Gap)
            .Select(b => b.Id)
            .FirstOrDefault();
    }
}
