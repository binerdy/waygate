namespace Waygate.App.Controls.Shaping;

internal static class SolidShapes
{
    private const int CoinCorners = 30;

    private static readonly double Golden = (1 + Math.Sqrt(5)) / 2;

    public static IReadOnlyList<Vec> Tetrahedron(double radius) => Scale([new(1, 1, 1), new(1, -1, -1), new(-1, 1, -1), new(-1, -1, 1)], radius);

    public static IReadOnlyList<Vec> Cube(double radius) => Scale([.. Signs()], radius);

    public static IReadOnlyList<Vec> Octahedron(double radius) => Scale([new(1, 0, 0), new(-1, 0, 0), new(0, 1, 0), new(0, -1, 0), new(0, 0, 1), new(0, 0, -1)], radius);

    public static IReadOnlyList<Vec> Dodecahedron(double radius) => Scale([.. Signs(), .. Cyclic(1 / Golden, Golden)], radius);

    public static IReadOnlyList<Vec> Icosahedron(double radius) => Scale([.. Cyclic(1, Golden)], radius);

    // The ring height follows from the pole height: only then are the kite faces flat.
    public static IReadOnlyList<Vec> Trapezohedron(double radius)
    {
        const double pole = 1.0;
        var ring = pole * (1 - Math.Cos(Math.PI / 5)) / (1 + Math.Cos(Math.PI / 5));
        var points = Enumerable.Range(0, 10).Select(i => new Vec(Math.Cos(i * Math.PI / 5), Math.Sin(i * Math.PI / 5), i % 2 == 0 ? ring : -ring));
        return Scale([new(0, 0, pole), new(0, 0, -pole), .. points], radius);
    }

    public static IReadOnlyList<Vec> Coin(double radius, double halfHeight) =>
    [
        .. Enumerable.Range(0, CoinCorners).SelectMany(i =>
        {
            var angle = i * 2 * Math.PI / CoinCorners;
            return new Vec[] { new(radius * Math.Cos(angle), radius * Math.Sin(angle), halfHeight), new(radius * Math.Cos(angle), radius * Math.Sin(angle), -halfHeight) };
        }),
    ];

    public static List<SolidFace> Faces(IReadOnlyList<Vec> vertices)
    {
        var faces = new List<SolidFace>();
        for (var a = 0; a < vertices.Count; a++)
        {
            for (var b = a + 1; b < vertices.Count; b++)
            {
                for (var c = b + 1; c < vertices.Count; c++)
                {
                    if (FaceThrough(vertices, a, b, c) is { } face && !faces.Exists(f => f.Normal.Dot(face.Normal) > 0.9999))
                    {
                        faces.Add(face);
                    }
                }
            }
        }

        return faces;
    }

    // Counter-clockwise when looking against the axis.
    public static IReadOnlyList<Vec> Around(List<Vec> points, Vec axis)
    {
        var center = Vec.Average(points);
        var x = (points[0] - center).Without(axis).Unit;
        var y = axis.Cross(x);
        return [.. points.OrderBy(p => Math.Atan2((p - center).Dot(y), (p - center).Dot(x)))];
    }

    public static double InnerRadius(IReadOnlyList<Vec> points, Vec center) =>
        points.Select((p, i) =>
        {
            var along = (points[(i + 1) % points.Count] - p).Unit;
            return (center - p).Without(along).Length;
        }).Min();

    private static SolidFace? FaceThrough(IReadOnlyList<Vec> vertices, int a, int b, int c)
    {
        var cross = (vertices[b] - vertices[a]).Cross(vertices[c] - vertices[a]);
        if (cross.LengthSquared < 1e-9)
        {
            return null;
        }

        var normal = cross.Unit;
        normal = normal.Dot(vertices[a]) < 0 ? -normal : normal;
        var distance = normal.Dot(vertices[a]);
        var corners = new List<int>();
        for (var i = 0; i < vertices.Count; i++)
        {
            var height = normal.Dot(vertices[i]) - distance;
            if (height > 1e-6)
            {
                return null;
            }

            if (height > -1e-6)
            {
                corners.Add(i);
            }
        }

        var points = Around([.. corners.Select(i => vertices[i])], normal);
        var ordered = points.Select(p => corners.First(i => vertices[i] == p)).ToList();
        var center = Vec.Average(points);
        var up = (points[0] - center).Unit;
        return new SolidFace(ordered, center, normal, up, InnerRadius(points, center), 0);
    }

    private static IReadOnlyList<Vec> Scale(IReadOnlyList<Vec> points, double radius)
    {
        var factor = radius / points.Max(p => p.Length);
        return [.. points.Select(p => p * factor)];
    }

    private static IEnumerable<Vec> Signs()
    {
        for (var i = 0; i < 8; i++)
        {
            yield return new Vec((i & 1) == 0 ? 1 : -1, (i & 2) == 0 ? 1 : -1, (i & 4) == 0 ? 1 : -1);
        }
    }

    private static IEnumerable<Vec> Cyclic(double small, double large)
    {
        foreach (var (a, b) in new[] { (small, large), (small, -large), (-small, large), (-small, -large) })
        {
            yield return new Vec(0, a, b);
            yield return new Vec(a, b, 0);
            yield return new Vec(b, 0, a);
        }
    }
}
