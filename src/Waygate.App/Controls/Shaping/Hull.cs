using SkiaSharp;

namespace Waygate.App.Controls.Shaping;

internal static class Hull
{
    public static List<SKPoint> Around(IReadOnlyList<SKPoint> points)
    {
        var sorted = points.OrderBy(p => p.X).ThenBy(p => p.Y).ToList();
        if (sorted.Count < 3)
        {
            return sorted;
        }

        var hull = new List<SKPoint>();
        Walk(hull, sorted, 1);
        sorted.Reverse();
        Walk(hull, sorted, hull.Count + 1);
        hull.RemoveAt(hull.Count - 1);
        return hull;
    }

    private static void Walk(List<SKPoint> hull, List<SKPoint> points, int keep)
    {
        foreach (var point in points)
        {
            while (hull.Count > keep && Cross(hull[^2], hull[^1], point) <= 0)
            {
                hull.RemoveAt(hull.Count - 1);
            }

            hull.Add(point);
        }
    }

    private static float Cross(SKPoint a, SKPoint b, SKPoint c) => ((b.X - a.X) * (c.Y - a.Y)) - ((b.Y - a.Y) * (c.X - a.X));
}
