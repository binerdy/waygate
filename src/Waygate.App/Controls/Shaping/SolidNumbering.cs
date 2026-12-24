namespace Waygate.App.Controls.Shaping;

internal static class SolidNumbering
{
    private static readonly int[][] TwentyNeighbours =
    [
        [], [7, 13, 19], [12, 18, 20], [16, 17, 19], [11, 14, 18], [13, 15, 18], [9, 14, 16], [1, 15, 17], [10, 16, 20], [6, 11, 19], [8, 12, 17],
        [4, 9, 13], [2, 10, 15], [1, 5, 11], [4, 6, 20], [5, 7, 12], [3, 6, 8], [3, 7, 10], [2, 4, 5], [1, 3, 9], [2, 8, 14],
    ];

    public static IReadOnlyList<SolidFace> Apply(int sides, IReadOnlyList<Vec> vertices, IReadOnlyList<SolidFace> faces) => sides switch
    {
        4 => faces,
        6 => [.. faces.Select(f => f with { Value = CubeValue(f.Normal), Up = CubeUp(f.Normal) })],
        8 => [.. Ringed(faces, [8, 2, 6, 4], v => 9 - v)],
        10 => [.. Ringed(faces, [10, 4, 8, 2, 6], TenOpposite).Select(f => Kite(f, vertices))],
        12 => [.. Dodecahedron(faces)],
        20 => [.. Icosahedron(faces)],
        _ => [.. faces.Select(CoinFace)],
    };

    private static SolidFace CoinFace(SolidFace face)
    {
        var value = face.Normal.Z > 0 ? 1 : 2;
        return Math.Abs(face.Normal.Z) > 0.9 ? face with { Value = value, Up = Vec.AxisY } : face;
    }

    private static int CubeValue(Vec normal)
    {
        var value = Math.Abs(normal.Z) > 0.9 ? 1 : 2;
        value = Math.Abs(normal.Y) > 0.9 ? 3 : value;
        return normal.X + normal.Y + normal.Z > 0 ? value : 7 - value;
    }

    private static Vec CubeUp(Vec normal) => Math.Abs(normal.Y) > 0.9 ? Vec.AxisZ : Vec.AxisY;

    private static IEnumerable<SolidFace> Ringed(IReadOnlyList<SolidFace> faces, int[] ring, Func<int, int> opposite)
    {
        var top = faces.Where(f => f.Normal.Z > 0).OrderBy(f => Math.Atan2(f.Normal.Y, f.Normal.X)).ToList();
        return faces.Select(f =>
        {
            var index = top.IndexOf(f);
            return f with { Value = index >= 0 ? ring[index] : opposite(ring[top.FindIndex(t => t.Normal.Dot(f.Normal) < -0.999)]) };
        });
    }

    // A ten-sided die shows 0 to 9, so 10 counts as 0 and opposite sides add up to nine.
    private static int TenOpposite(int value) => 9 - (value % 10);

    private static SolidFace Kite(SolidFace face, IReadOnlyList<Vec> vertices)
    {
        var points = face.Corners.Select(c => vertices[c]).ToList();
        var pole = points.MaxBy(p => Math.Abs(p.Z));
        var up = (pole - face.Center).Without(face.Normal).Unit;
        var center = face.Center - (up * (0.06 * (pole - face.Center).Length));
        return face with { Up = up, Center = center, InnerRadius = SolidShapes.InnerRadius(points, center) };
    }

    private static IEnumerable<SolidFace> Dodecahedron(IReadOnlyList<SolidFace> faces)
    {
        var top = faces[0].Normal;
        var side = faces.First(f => f.Normal.Dot(top) is > 0.1 and < 0.9).Normal.Without(top).Unit;
        var other = top.Cross(side);
        var ring = faces.Where(f => f.Normal.Dot(top) is > 0.1 and < 0.9).OrderBy(f => Math.Atan2(f.Normal.Dot(other), f.Normal.Dot(side))).ToList();
        int[] values = [2, 10, 4, 8, 6];
        return faces.Select(f =>
        {
            if (Math.Abs(f.Normal.Dot(top)) > 0.9)
            {
                return f with { Value = f.Normal.Dot(top) > 0 ? 12 : 1 };
            }

            var index = ring.IndexOf(f);
            return f with { Value = index >= 0 ? values[index] : 13 - values[ring.FindIndex(r => r.Normal.Dot(f.Normal) < -0.999)] };
        });
    }

    private static IEnumerable<SolidFace> Icosahedron(IReadOnlyList<SolidFace> faces)
    {
        var values = new int[faces.Count];
        var neighbours = faces.Select(f => Enumerable.Range(0, faces.Count).Where(i => faces[i].Corners.Intersect(f.Corners).Count() == 2).ToArray()).ToArray();
        if (!Place(values, neighbours, 0, 20))
        {
            throw new InvalidOperationException("The numbers do not fit the die.");
        }

        return faces.Select((f, i) => f with { Value = values[i] });
    }

    private static bool Place(int[] values, int[][] neighbours, int face, int value)
    {
        values[face] = value;
        var open = Array.FindIndex(values, v => v == 0);
        if (open < 0)
        {
            return true;
        }

        var next = Enumerable.Range(0, values.Length).First(i => values[i] == 0 && neighbours[i].Any(n => values[n] > 0));
        foreach (var candidate in Enumerable.Range(1, values.Length).Where(v => !values.Contains(v)))
        {
            var fits = neighbours[next].Where(n => values[n] > 0).All(n => TwentyNeighbours[candidate].Contains(values[n]));
            if (fits && Place(values, neighbours, next, candidate))
            {
                return true;
            }

            values[next] = 0;
        }

        return false;
    }
}
