using System.Globalization;
using Waygate.Core.Catalog;

namespace Waygate.Core.Battles;

public static class EncounterBuilder
{
    // Several of the same kind get numbers, so everybody can say whom they attack.
    public static IReadOnlyList<Combatant> Number(IEnumerable<Combatant> combatants) =>
        [.. combatants.GroupBy(c => c.Name).SelectMany(Number)];

    public static Battle Arrange(Battle battle, GameMap? map)
    {
        ArgumentNullException.ThrowIfNull(battle);
        var field = map ?? new GameMap();
        foreach (var foe in battle.Combatants.Where(c => c.Cell is null).ToList())
        {
            var board = new Board(battle, field);
            var free = Enumerable.Range(0, field.Grid.Columns * field.Grid.Rows)
                .Select(i => new Cell(field.Grid.Columns - 2 - (i / field.Grid.Rows), (2 + (2 * i)) % field.Grid.Rows))
                .Where(c => field.Grid.Contains(c, foe.Size) && !field.Walls.Contains(c) && board.InArea(Covered(c, foe.Size)).Count == 0)
                .Select(c => (Cell?)c)
                .FirstOrDefault();
            battle = battle.With(foe with { Cell = free });
        }

        return battle;
    }

    private static IEnumerable<Combatant> Number(IGrouping<string, Combatant> alike) =>
        alike.Count() == 1 ? alike : alike.Select((c, i) => c with { Name = string.Create(CultureInfo.InvariantCulture, $"{c.Name} {i + 1}") });

    private static List<Cell> Covered(Cell cell, int size) => [.. Enumerable.Range(0, size * size).Select(i => new Cell(cell.X + (i % size), cell.Y + (i / size)))];
}
