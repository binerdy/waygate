using System.Text.RegularExpressions;
using Waygate.PackImport.Markup;

namespace Waygate.PackImport.Reading;

internal static partial class SkillNames
{
    private static readonly HashSet<string> Known =
    [
        "acrobatics", "animal-handling", "arcana", "athletics", "deception", "history", "insight", "intimidation", "investigation", "medicine", "nature", "perception", "performance",
        "persuasion", "religion", "sleight-of-hand", "stealth", "survival", "herbology", "magical-theory", "muggle-studies", "magical-creatures", "potion-making",
    ];

    public static bool IsKnown(string id) => Known.Contains(id);

    public static IReadOnlyList<string> Ids(string text) => [.. Separator().Split(text).Select(Names.Slug).Where(Known.Contains).Distinct()];

    [GeneratedRegex(@"\s*,\s*(?:and\s+|or\s+)?|\s+and\s+|\s+or\s+|\bfrom\s+|\.|:|\*")]
    private static partial Regex Separator();
}
