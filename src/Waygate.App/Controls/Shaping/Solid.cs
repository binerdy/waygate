using System.Collections.Concurrent;

namespace Waygate.App.Controls.Shaping;

internal sealed class Solid
{
    public const int CoinSides = 2;

    private static readonly ConcurrentDictionary<int, Solid> Known = new();

    private Solid(int sides, IReadOnlyList<Vec> vertices, IReadOnlyList<SolidFace> faces, double inertia, double lean)
    {
        this.Sides = sides;
        this.Vertices = vertices;
        this.Faces = faces;
        this.Inertia = inertia * vertices.Max(v => v.LengthSquared);
        this.Lean = lean;
        this.Radius = vertices.Max(v => v.Length);
        this.Readings = [.. this.BuildReadings()];
        this.Patches = [.. this.BuildPatches()];
    }

    public int Sides { get; }

    public IReadOnlyList<Vec> Vertices { get; }

    public IReadOnlyList<SolidFace> Faces { get; }

    public IReadOnlyList<SolidReading> Readings { get; }

    public IReadOnlyList<SolidPatch> Patches { get; }

    public double Radius { get; }

    public double Inertia { get; }

    // Final tilt, so that the result faces the viewer more than any neighbouring side.
    public double Lean { get; }

    public bool ReadsCorners => this.Sides == 4;

    public static Solid For(int sides) => Known.GetOrAdd(sides is 4 or 6 or 8 or 10 or 12 or 20 ? sides : CoinSides, Build);

    public double Height(Turn turn) => -this.Vertices.Min(v => turn.Apply(v).Z);

    private static Solid Build(int sides) => sides switch
    {
        4 => FromHull(4, SolidShapes.Tetrahedron(1.42), 0.2, -0.64),
        6 => FromHull(6, SolidShapes.Cube(1.2), 0.24, 0.06),
        8 => FromHull(8, SolidShapes.Octahedron(1.24), 0.2, 0.05),
        10 => FromHull(10, SolidShapes.Trapezohedron(1.2), 0.26, 0.03),
        12 => FromHull(12, SolidShapes.Dodecahedron(1.15), 0.32, 0.08),
        20 => FromHull(20, SolidShapes.Icosahedron(1.22), 0.34, 0.2),
        _ => FromHull(CoinSides, SolidShapes.Coin(1.05, 0.13), 0.3, 0.02),
    };

    private static Solid FromHull(int sides, IReadOnlyList<Vec> vertices, double inertia, double lean)
    {
        var faces = SolidShapes.Faces(vertices);
        return new Solid(sides, vertices, SolidNumbering.Apply(sides, vertices, faces), inertia, lean);
    }

    private IEnumerable<SolidReading> BuildReadings()
    {
        if (this.ReadsCorners)
        {
            for (var i = 0; i < this.Vertices.Count; i++)
            {
                var axis = this.Vertices[i].Unit;
                var sides = this.Faces.Where(f => f.Corners.Contains(i)).Select(f => (-f.Normal).Without(axis).Unit).ToList();
                yield return new SolidReading(i + 1, axis, sides[0], sides);
            }

            yield break;
        }

        foreach (var face in this.Faces.Where(f => f.Value > 0))
        {
            yield return new SolidReading(face.Value, face.Normal, face.Up, [.. face.Corners.Select(c => (this.Vertices[c] - face.Center).Without(face.Normal).Unit)]);
        }
    }

    private IEnumerable<SolidPatch> BuildPatches()
    {
        var bevel = this.Sides == CoinSides ? 0.05 : 0.075;
        var inset = this.Faces.Select(f => f.Corners.Select(c => this.Inset(f, c, bevel)).ToList()).ToList();
        for (var i = 0; i < this.Faces.Count; i++)
        {
            yield return new SolidPatch(SolidPatchKind.Face, inset[i], Vec.Average(inset[i]), this.Faces[i].Normal, i);
        }

        foreach (var edge in this.EdgePatches(inset))
        {
            yield return edge;
        }

        for (var vertex = 0; vertex < this.Vertices.Count; vertex++)
        {
            var axis = this.Vertices[vertex].Unit;
            var points = this.Faces.Select((f, i) => (Face: i, At: f.Corners.ToList().IndexOf(vertex))).Where(p => p.At >= 0).Select(p => inset[p.Face][p.At]).ToList();
            yield return new SolidPatch(SolidPatchKind.Corner, SolidShapes.Around(points, axis), Vec.Average(points), axis, -1);
        }
    }

    private Vec Inset(SolidFace face, int corner, double bevel)
    {
        var middle = Vec.Average([.. face.Corners.Select(c => this.Vertices[c])]);
        return Vec.Lerp(this.Vertices[corner], middle, Math.Min(0.45, bevel / face.InnerRadius));
    }

    private IEnumerable<SolidPatch> EdgePatches(List<List<Vec>> inset)
    {
        for (var a = 0; a < this.Faces.Count; a++)
        {
            var corners = this.Faces[a].Corners;
            for (var i = 0; i < corners.Count; i++)
            {
                var next = (i + 1) % corners.Count;
                var b = this.Neighbour(a, corners[i], corners[next]);
                if (b < a)
                {
                    continue;
                }

                var other = this.Faces[b].Corners.ToList();
                Vec[] points = [inset[a][next], inset[a][i], inset[b][other.IndexOf(corners[i])], inset[b][other.IndexOf(corners[next])]];
                var normal = (this.Faces[a].Normal + this.Faces[b].Normal).Unit;
                yield return new SolidPatch(SolidPatchKind.Edge, points, Vec.Average(points), normal, -1);
            }
        }
    }

    private int Neighbour(int face, int from, int to)
    {
        for (var i = 0; i < this.Faces.Count; i++)
        {
            if (i != face && this.Faces[i].Corners.Contains(from) && this.Faces[i].Corners.Contains(to))
            {
                return i;
            }
        }

        throw new InvalidOperationException("The solid is not closed.");
    }
}
