using Waygate.Core.Catalog;
using Waygate.Core.Rules;

namespace Waygate.Core.Battles;

public sealed class Board(Battle battle, GameMap? map, bool ignoresHidden = false)
{
    private static readonly string[] Immobile = ["grappled", "restrained", "paralyzed", "petrified", "stunned", "unconscious"];

    private readonly HashSet<Cell> walls = [.. map?.Walls ?? []];
    private readonly HashSet<Cell> difficult = [.. map?.DifficultTerrain ?? []];

    // A refused move would tell a player where somebody hides.
    private readonly IReadOnlyList<Combatant> obstacles = [.. battle.Combatants.Where(c => c is { IsDead: false, Cell: not null } && !(ignoresHidden && c.IsHidden))];

    public MapGrid Grid { get; } = map?.Grid ?? new MapGrid();

    public static bool AreHostile(Combatant a, Combatant b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        return (a.Side, b.Side) is (Side.Heroes, Side.Foes) or (Side.Foes, Side.Heroes);
    }

    public static bool CanMove(Combatant combatant)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        return !combatant.IsDown && !Immobile.Any(combatant.Has);
    }

    // Combatants that are not on the map are treated as standing next to everyone.
    public int DistanceFeet(Combatant a, Combatant b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        return a.Cell is { } from && b.Cell is { } to ? this.DistanceFeet(from, a.Size, to, b.Size) : this.Grid.FeetPerCell;
    }

    public int DistanceFeet(Cell from, int fromSize, Cell to, int toSize)
    {
        var x = Gap(from.X, fromSize, to.X, toSize);
        var y = Gap(from.Y, fromSize, to.Y, toSize);
        return Math.Max(x, y) * this.Grid.FeetPerCell;
    }

    public IReadOnlyDictionary<Cell, int> Reachable(Combatant combatant, int feet) => this.Explore(combatant, feet).Where(p => !this.IsTaken(combatant, p.Key)).ToDictionary(p => p.Key, p => p.Value.Cost);

    public IReadOnlyList<Cell>? PathTo(Combatant combatant, Cell destination, int feet)
    {
        var found = this.Explore(combatant, feet);
        if (combatant.Cell is not { } start || !found.ContainsKey(destination) || this.IsTaken(combatant, destination))
        {
            return null;
        }

        var path = new List<Cell>();
        for (var cell = destination; cell != start; cell = found[cell].From)
        {
            path.Add(cell);
        }

        path.Reverse();
        return path;
    }

    public int StepFeet(Combatant combatant, Cell to)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        var factor = 1 + (Covered(to, combatant.Size).Any(this.difficult.Contains) ? 1 : 0) + (combatant.Has("prone") ? 1 : 0);
        return factor * this.Grid.FeetPerCell;
    }

    public IReadOnlyList<Cell> AreaCells(ActionArea area, Combatant source, Cell target)
    {
        ArgumentNullException.ThrowIfNull(area);
        ArgumentNullException.ThrowIfNull(source);
        var reach = Math.Max(1, area.Feet / this.Grid.FeetPerCell);
        var origin = source.Cell ?? target;
        var middle = (source.Size - 1) / 2.0;
        var (dx, dy) = (target.X - (origin.X + middle), target.Y - (origin.Y + middle));
        var length = Math.Max(0.001, Math.Sqrt((dx * dx) + (dy * dy)));
        return [.. Covered(new Cell(0, 0), Math.Max(this.Grid.Columns, this.Grid.Rows)).Where(c => this.Grid.Contains(c)).Where(IsInside)];

        bool IsInside(Cell cell)
        {
            var (cx, cy) = (cell.X - (origin.X + middle), cell.Y - (origin.Y + middle));
            var along = ((cx * dx) + (cy * dy)) / length;
            var across = Math.Abs((cx * dy) - (cy * dx)) / length;
            return area.Shape switch
            {
                AreaShape.Sphere => Math.Sqrt(Math.Pow(cell.X - target.X, 2) + Math.Pow(cell.Y - target.Y, 2)) <= reach + 0.25,
                AreaShape.Cube => cell.X >= target.X - ((reach - 1) / 2) && cell.X <= target.X + (reach / 2) && cell.Y >= target.Y - ((reach - 1) / 2) && cell.Y <= target.Y + (reach / 2),
                AreaShape.Cone => along > 0.1 && along <= reach + middle + 0.25 && across <= (along / 2) + 0.25,
                _ => along > 0.1 && along <= reach + middle + 0.25 && across <= 0.6,
            };
        }
    }

    public IReadOnlyList<Combatant> InArea(IReadOnlyCollection<Cell> cells) =>
        [.. battle.Combatants.Where(c => !c.IsDead && c.Cell is { } at && Covered(at, c.Size).Any(cells.Contains))];

    public bool IsFree(Combatant combatant, Cell cell)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        return this.CanStand(cell, combatant.Size, []) && !this.IsTaken(combatant, cell);
    }

    private static int Gap(int from, int fromSize, int to, int toSize)
    {
        if (to >= from + fromSize)
        {
            return to - (from + fromSize) + 1;
        }

        return from >= to + toSize ? from - (to + toSize) + 1 : 0;
    }

    private static IEnumerable<Cell> Covered(Cell cell, int size)
    {
        for (var x = 0; x < size; x++)
        {
            for (var y = 0; y < size; y++)
            {
                yield return new Cell(cell.X + x, cell.Y + y);
            }
        }
    }

    private static IEnumerable<Cell> Neighbours(Cell cell)
    {
        for (var x = -1; x <= 1; x++)
        {
            for (var y = -1; y <= 1; y++)
            {
                if (x != 0 || y != 0)
                {
                    yield return new Cell(cell.X + x, cell.Y + y);
                }
            }
        }
    }

    private Dictionary<Cell, (int Cost, int Diagonals, Cell From)> Explore(Combatant combatant, int feet)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        var best = new Dictionary<Cell, (int Cost, int Diagonals, Cell From)>();
        if (combatant.Cell is not { } start)
        {
            return best;
        }

        var blocked = this.obstacles.Where(c => c.Id != combatant.Id && AreHostile(c, combatant) && !c.IsDown).SelectMany(c => Covered(c.Cell!.Value, c.Size)).ToHashSet();
        var open = new PriorityQueue<Cell, (int Cost, int Diagonals)>();
        best[start] = (0, 0, start);
        open.Enqueue(start, (0, 0));
        while (open.TryDequeue(out var cell, out var cost))
        {
            if (cost.CompareTo((best[cell].Cost, best[cell].Diagonals)) > 0)
            {
                continue;
            }

            foreach (var next in Neighbours(cell).Where(n => this.CanStand(n, combatant.Size, blocked) && !this.CutsCorner(cell, n)))
            {
                // Diagonals cost the same, so among equal routes the straightest looks most natural.
                var total = (Cost: cost.Cost + this.StepFeet(combatant, next), Diagonals: cost.Diagonals + (next.X != cell.X && next.Y != cell.Y ? 1 : 0));
                if (total.Cost <= feet && (!best.TryGetValue(next, out var known) || total.CompareTo((known.Cost, known.Diagonals)) < 0))
                {
                    best[next] = (total.Cost, total.Diagonals, cell);
                    open.Enqueue(next, total);
                }
            }
        }

        return best;
    }

    private bool CanStand(Cell cell, int size, HashSet<Cell> blocked) =>
        this.Grid.Contains(cell, size) && Covered(cell, size).All(c => !this.walls.Contains(c) && !blocked.Contains(c));

    // Friends can be passed, but two combatants never end up in the same place.
    private bool IsTaken(Combatant combatant, Cell cell)
    {
        var needed = Covered(cell, combatant.Size).ToHashSet();
        return this.obstacles.Any(c => c.Id != combatant.Id && c.Cell is { } at && Covered(at, c.Size).Any(needed.Contains));
    }

    private bool CutsCorner(Cell from, Cell to) =>
        from.X != to.X && from.Y != to.Y && this.walls.Contains(new Cell(from.X, to.Y)) && this.walls.Contains(new Cell(to.X, from.Y));
}
