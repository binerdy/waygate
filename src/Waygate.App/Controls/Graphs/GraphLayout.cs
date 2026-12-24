using SkiaSharp;
using Waygate.App.Controls.Shaping;
using Waygate.Core.Catalog;

namespace Waygate.App.Controls.Graphs;

internal sealed class GraphLayout
{
    private const double Cold = 0.012;
    private const double Cooling = 0.982;
    private const double Repulsion = 3400;
    private const double Reach = 700;
    private const int WarmUpSteps = 420;

    private readonly Dictionary<string, GraphBody> known = [];
    private readonly Dictionary<string, GraphBody> byId = [];
    private string shape = string.Empty;
    private double heat;

    public List<GraphBody> Bodies { get; private set; } = [];

    public List<(GraphBody From, GraphBody To, GraphEdge Edge)> Links { get; private set; } = [];

    public bool IsMoving => this.heat > Cold;

    public GraphBody? Find(string? id) => id is not null && this.byId.TryGetValue(id, out var body) ? body : null;

    public SKRect Bounds()
    {
        if (this.Bodies.Count == 0)
        {
            return new SKRect(-200, -200, 200, 200);
        }

        return new SKRect(
            (float)this.Bodies.Min(b => b.X - b.Radius - 40),
            (float)this.Bodies.Min(b => b.Y - b.Radius - 10),
            (float)this.Bodies.Max(b => b.X + b.Radius + 40),
            (float)this.Bodies.Max(b => b.Y + b.Radius + 30));
    }

    public void Show(CampaignGraph graph)
    {
        var isFirst = this.known.Count == 0;
        var neighbours = graph.Edges.SelectMany(e => new[] { (From: e.FromId, To: e.ToId), (From: e.ToId, To: e.FromId) }).ToLookup(e => e.From, e => e.To);
        var hasNew = false;
        this.byId.Clear();
        for (var i = 0; i < graph.Nodes.Count; i++)
        {
            var node = graph.Nodes[i];
            if (!this.known.TryGetValue(node.Id, out var body))
            {
                body = this.Place(node, i, neighbours[node.Id]);
                this.known[node.Id] = body;
                hasNew = true;
            }

            body.Node = node;
            this.byId[node.Id] = body;
        }

        this.Bodies = [.. graph.Nodes.Select(n => this.byId[n.Id])];
        this.Links = [.. graph.Edges.Where(e => this.byId.ContainsKey(e.FromId) && this.byId.ContainsKey(e.ToId)).Select(e => (this.byId[e.FromId], this.byId[e.ToId], e))];
        foreach (var body in this.Bodies)
        {
            body.Links = neighbours[body.Node.Id].Distinct().Count();
        }

        this.Warm(isFirst, hasNew);
    }

    public void Stir(double warmth) => this.heat = Math.Max(this.heat, warmth);

    public void Step()
    {
        this.heat *= Cooling;
        this.Settle();
    }

    private void Settle()
    {
        this.Repel();
        this.Pull();
        foreach (var body in this.Bodies)
        {
            if (body.IsHeld)
            {
                body.SpeedX = 0;
                body.SpeedY = 0;
                continue;
            }

            body.SpeedX = (body.SpeedX - (body.X * 0.02 * this.heat)) * 0.62;
            body.SpeedY = (body.SpeedY - (body.Y * 0.029 * this.heat)) * 0.62;
            body.X += Math.Clamp(body.SpeedX, -40, 40);
            body.Y += Math.Clamp(body.SpeedY, -40, 40);
        }
    }

    private void Warm(bool isFirst, bool hasNew)
    {
        var shapeNow = string.Join('|', this.Links.Select(l => $"{l.Edge.FromId}>{l.Edge.ToId}")) + this.Bodies.Count;
        if (isFirst)
        {
            for (var i = 0; i < WarmUpSteps; i++)
            {
                this.heat = 1 - (0.8 * i / WarmUpSteps);
                this.Settle();
            }
        }
        else if (shapeNow != this.shape)
        {
            this.Stir(hasNew ? 0.22 : 0.1);
        }

        this.shape = shapeNow;
    }

    private GraphBody Place(GraphNode node, int index, IEnumerable<string> neighbours)
    {
        var chance = new Chance(Chance.SeedOf(node.Id));
        var near = neighbours.Where(this.known.ContainsKey).Select(n => this.known[n]).ToList();
        if (near.Count > 0 && this.Bodies.Count > 0)
        {
            return new GraphBody(node, near.Average(b => b.X) + chance.Between(-70, 70), near.Average(b => b.Y) + chance.Between(-70, 70));
        }

        var angle = index * 2.399963;
        var radius = 46 * Math.Sqrt(index + 0.5);
        return new GraphBody(node, (Math.Cos(angle) * radius) + chance.Between(-8, 8), (Math.Sin(angle) * radius) + chance.Between(-8, 8));
    }

    private void Repel()
    {
        for (var a = 0; a < this.Bodies.Count; a++)
        {
            var one = this.Bodies[a];
            for (var b = a + 1; b < this.Bodies.Count; b++)
            {
                var other = this.Bodies[b];
                var x = other.X - one.X;
                var y = other.Y - one.Y;
                var squared = (x * x) + (y * y) + 1;
                if (squared > Reach * Reach)
                {
                    continue;
                }

                var push = Repulsion * this.heat / squared;
                var room = one.Radius + other.Radius + 26;
                if (squared < room * room)
                {
                    push += (room - Math.Sqrt(squared)) * 0.35 / Math.Sqrt(squared);
                }

                push = Math.Min(push, 3);
                one.SpeedX -= x * push;
                one.SpeedY -= y * push;
                other.SpeedX += x * push;
                other.SpeedY += y * push;
            }
        }
    }

    private void Pull()
    {
        foreach (var (from, to, edge) in this.Links)
        {
            var x = to.X - from.X;
            var y = to.Y - from.Y;
            var distance = Math.Sqrt((x * x) + (y * y)) + 0.01;
            var length = (edge.IsMention ? 150 : 105) + from.Radius + to.Radius;
            var strength = (edge.IsMention ? 0.28 : 0.6) / Math.Max(1, Math.Min(from.Links, to.Links));
            var pull = (distance - length) / distance * strength * this.heat;
            var share = from.Links / (double)Math.Max(1, from.Links + to.Links);
            to.SpeedX -= x * pull * share;
            to.SpeedY -= y * pull * share;
            from.SpeedX += x * pull * (1 - share);
            from.SpeedY += y * pull * (1 - share);
        }
    }
}
