using System.Text.RegularExpressions;

namespace Waygate.PackImport.Pirate;

internal static partial class StatBlocks
{
    public static List<StatBlock> In(IEnumerable<string> lines)
    {
        var blocks = new List<StatBlock>();
        var open = new List<string>();
        foreach (var line in lines.Append("#"))
        {
            if (Title().IsMatch(line) || (line.Length > 0 && !line.TrimStart().StartsWith('>', StringComparison.Ordinal)))
            {
                Close(open, blocks);
            }

            if (line.TrimStart().StartsWith('>', StringComparison.Ordinal))
            {
                open.Add(line);
            }
        }

        return blocks;
    }

    public static IEnumerable<string> Without(IEnumerable<string> lines)
    {
        var quote = new List<string>();
        foreach (var line in lines.Append("#"))
        {
            if (line.TrimStart().StartsWith('>', StringComparison.Ordinal))
            {
                quote.Add(line);
                continue;
            }

            foreach (var kept in quote.Any(l => Title().IsMatch(l)) ? [] : quote)
            {
                yield return kept;
            }

            quote.Clear();
            if (line != "#")
            {
                yield return line;
            }
        }
    }

    private static void Close(List<string> open, List<StatBlock> blocks)
    {
        if (open.Any(l => Title().IsMatch(l)))
        {
            blocks.Add(StatBlock.Parse(open));
        }

        open.Clear();
    }

    [GeneratedRegex(@"^\s*>\s*##\s*[^#\s]")]
    private static partial Regex Title();
}
