using SkiaSharp;
using Waygate.Core.Catalog;

namespace Waygate.App.Controls.Boards;

internal static class CellOutline
{
    // In cell coordinates.
    public static SKPath Trace(IEnumerable<Cell> cells)
    {
        var filled = cells.ToHashSet();
        var next = new Dictionary<(int X, int Y), List<(int X, int Y)>>();
        foreach (var (x, y) in filled)
        {
            Border(!filled.Contains(new Cell(x, y - 1)), (x, y), (x + 1, y));
            Border(!filled.Contains(new Cell(x + 1, y)), (x + 1, y), (x + 1, y + 1));
            Border(!filled.Contains(new Cell(x, y + 1)), (x + 1, y + 1), (x, y + 1));
            Border(!filled.Contains(new Cell(x - 1, y)), (x, y + 1), (x, y));
        }

        using var builder = new SKPathBuilder();
        while (next.Count > 0)
        {
            var start = next.Keys.First();
            var points = new List<(int X, int Y)> { start };
            var at = Follow(next, start, null);
            while (at != start)
            {
                var before = points[^1];
                points.Add(at);
                at = Follow(next, at, before);
            }

            builder.AddPoly([.. Corners(points).Select(p => new SKPoint(p.X, p.Y))]);
        }

        return builder.Detach();

        void Border(bool isOpen, (int X, int Y) from, (int X, int Y) to)
        {
            if (!isOpen)
            {
                return;
            }

            if (!next.TryGetValue(from, out var ends))
            {
                next[from] = ends = [];
            }

            ends.Add(to);
        }
    }

    // Where two cells touch only at a corner, turning right keeps the shapes apart.
    private static (int X, int Y) Follow(Dictionary<(int X, int Y), List<(int X, int Y)>> next, (int X, int Y) at, (int X, int Y)? before)
    {
        var ends = next[at];
        var end = ends[0];
        if (ends.Count > 1 && before is { } from)
        {
            end = ends.MaxBy(e => ((at.X - from.X) * (e.Y - at.Y)) - ((at.Y - from.Y) * (e.X - at.X)));
        }

        ends.Remove(end);
        if (ends.Count == 0)
        {
            next.Remove(at);
        }

        return end;
    }

    private static IEnumerable<(int X, int Y)> Corners(List<(int X, int Y)> points) =>
        points.Where((p, i) =>
        {
            var (beforeX, beforeY) = points[(i + points.Count - 1) % points.Count];
            var (afterX, afterY) = points[(i + 1) % points.Count];
            return p.X - beforeX != afterX - p.X || p.Y - beforeY != afterY - p.Y;
        });
}
