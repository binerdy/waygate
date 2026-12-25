using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Waygate.Core.Catalog;

namespace Waygate.Core.Battles;

public sealed class Fog(GameMap? map)
{
    private const string Mark = "fog-";

    private readonly HashSet<Cell>? uncovered = map is { HasFog: true } ? [.. map.Uncovered] : null;

    public bool IsThere => this.uncovered is not null;

    // Every state of the fog is a picture of its own, so a picture that was sent before never shows more than it may.
    public static string? PictureIdOf(GameMap map)
    {
        ArgumentNullException.ThrowIfNull(map);
        if (map is not { HasFog: true, PictureId: { } original })
        {
            return map.PictureId;
        }

        var text = new StringBuilder(original).Append(CultureInfo.InvariantCulture, $"|{map.Grid.CellSize}|{map.Grid.OffsetX}|{map.Grid.OffsetY}|{map.Grid.Columns}|{map.Grid.Rows}");
        foreach (var cell in map.Uncovered.Distinct().OrderBy(c => c.Y).ThenBy(c => c.X))
        {
            text.Append(CultureInfo.InvariantCulture, $"|{cell.X},{cell.Y}");
        }

        return $"{SeriesOf(map.Id)}{Hash(text.ToString())}";
    }

    public static bool IsPicture(string pictureId)
    {
        ArgumentNullException.ThrowIfNull(pictureId);
        return pictureId.StartsWith(Mark, StringComparison.Ordinal);
    }

    public static bool AreSameMap(string pictureId, string otherId)
    {
        ArgumentNullException.ThrowIfNull(pictureId);
        ArgumentNullException.ThrowIfNull(otherId);
        return IsPicture(pictureId) && IsPicture(otherId) && pictureId[..pictureId.LastIndexOf('-', StringComparison.Ordinal)] == otherId[..otherId.LastIndexOf('-', StringComparison.Ordinal)];
    }

    public bool Covers(Cell cell, int size = 1)
    {
        if (this.uncovered is null)
        {
            return false;
        }

        for (var i = 0; i < size * size; i++)
        {
            if (this.uncovered.Contains(new Cell(cell.X + (i % size), cell.Y + (i / size))))
            {
                return false;
            }
        }

        return true;
    }

    public bool Hides(Combatant combatant)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        return combatant is { CharacterId: null, Cell: { } cell } && this.Covers(cell, combatant.Size);
    }

    public bool Hides(MapMarker marker)
    {
        ArgumentNullException.ThrowIfNull(marker);
        return this.Covers(marker.Cell, marker.Size);
    }

    public Battle Shroud(Battle battle)
    {
        ArgumentNullException.ThrowIfNull(battle);
        return this.IsThere ? battle with { Combatants = [.. battle.Combatants.Select(this.Shroud)] } : battle;
    }

    public Combatant Shroud(Combatant combatant) => this.Hides(combatant) ? combatant with { IsHidden = true } : combatant;

    private static string SeriesOf(string mapId) => $"{Mark}{Hash(mapId)}-";

    private static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..24];
}
